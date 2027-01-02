using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MyApi.Services;

public record PostgresBackupTablePayload(
    string Schema,
    string Table,
    List<string> Columns,
    List<List<JsonElement>> Rows);

public record PostgresBackupPayload(
    string Format,
    string Database,
    string CreatedAtUtc,
    List<PostgresBackupTablePayload> Tables);

public record PostgresRestoreRequest(
    PostgresBackupPayload Backup,
    bool TruncateBeforeRestore,
    string? TargetDatabaseUrl);

public static class PostgresBackupEndpoints
{
    private static readonly string[] AllowedSchemas = { "public", "guest_reporting" };

    public static void MapPostgresBackupEndpoints(this WebApplication app, IConfiguration config, bool useSqlite)
    {
        // 1. List live PostgreSQL tables and row counts
        app.MapGet("/api/db-backup/tables", async (HttpContext ctx, PosDbContext db, CancellationToken ct) =>
        {
            var auth = Authorize(ctx, config);
            if (!auth.Ok) return Results.Json(new { success = false, error = auth.Error }, statusCode: auth.StatusCode);
            if (useSqlite) return Results.BadRequest(new { success = false, error = "PostgreSQL required for DB backup." });

            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);

            var tables = await GetUserTablesAsync(conn, ct);
            var stats = new List<object>();
            long totalRows = 0;

            foreach (var (schema, table) in tables)
            {
                await using var cntCmd = new NpgsqlCommand($"SELECT COUNT(*) FROM {QuoteIdent(schema)}.{QuoteIdent(table)};", conn);
                long cnt = Convert.ToInt64(await cntCmd.ExecuteScalarAsync(ct));
                totalRows += cnt;
                stats.Add(new { schema, table, rows = cnt });
            }

            return Results.Ok(new
            {
                success = true,
                database = conn.Database,
                tableCount = stats.Count,
                totalRows,
                tables = stats
            });
        });

        // 2. Download full PostgreSQL backup (format=json for lossless restore, format=sql for pgAdmin/MonsterASP/psql)
        app.MapGet("/api/db-backup/download", async (HttpContext ctx, string? format, PosDbContext db, CancellationToken ct) =>
        {
            var auth = Authorize(ctx, config);
            if (!auth.Ok) return Results.Json(new { success = false, error = auth.Error }, statusCode: auth.StatusCode);
            if (useSqlite) return Results.BadRequest(new { success = false, error = "PostgreSQL required for DB backup." });

            string fmt = (format ?? "json").Trim().ToLowerInvariant();
            if (fmt != "json" && fmt != "sql")
                return Results.BadRequest(new { success = false, error = "format must be 'json' or 'sql'." });

            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);

            var tables = await GetUserTablesAsync(conn, ct);
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");

            if (fmt == "sql")
            {
                var sb = new StringBuilder();
                sb.AppendLine($"-- Korbian Hotel + Restaurant PostgreSQL Backup");
                sb.AppendLine($"-- Database: {conn.Database}");
                sb.AppendLine($"-- CreatedAtUtc: {DateTime.UtcNow:o}");
                sb.AppendLine($"-- Note: MasterCredentialEscrow values remain AES-256-GCM encrypted.");
                sb.AppendLine("BEGIN;");
                sb.AppendLine();

                foreach (var (schema, table) in tables)
                {
                    sb.AppendLine($"-- Table: {schema}.{table}");
                    await using var cmd = new NpgsqlCommand($"SELECT * FROM {QuoteIdent(schema)}.{QuoteIdent(table)};", conn);
                    await using var rdr = await cmd.ExecuteReaderAsync(ct);
                    var colNames = new string[rdr.FieldCount];
                    for (int i = 0; i < rdr.FieldCount; i++) colNames[i] = QuoteIdent(rdr.GetName(i));
                    string colList = string.Join(", ", colNames);

                    int rowCount = 0;
                    while (await rdr.ReadAsync(ct))
                    {
                        var vals = new string[rdr.FieldCount];
                        for (int i = 0; i < rdr.FieldCount; i++)
                        {
                            vals[i] = rdr.IsDBNull(i) ? "NULL" : FormatSqlLiteral(rdr.GetValue(i));
                        }
                        sb.AppendLine($"INSERT INTO {QuoteIdent(schema)}.{QuoteIdent(table)} ({colList}) VALUES ({string.Join(", ", vals)}) ON CONFLICT DO NOTHING;");
                        rowCount++;
                    }
                    sb.AppendLine($"-- Rows: {rowCount}");
                    sb.AppendLine();
                }

                sb.AppendLine("COMMIT;");
                var bytes = Encoding.UTF8.GetBytes(sb.ToString());
                return Results.File(bytes, "application/sql; charset=utf-8", $"hotel_sync_backup_{stamp}.sql");
            }
            else
            {
                var tableList = new List<object>();
                foreach (var (schema, table) in tables)
                {
                    await using var cmd = new NpgsqlCommand($"SELECT * FROM {QuoteIdent(schema)}.{QuoteIdent(table)};", conn);
                    await using var rdr = await cmd.ExecuteReaderAsync(ct);
                    var cols = new List<string>(rdr.FieldCount);
                    for (int i = 0; i < rdr.FieldCount; i++) cols.Add(rdr.GetName(i));

                    var rows = new List<List<object?>>();
                    while (await rdr.ReadAsync(ct))
                    {
                        var row = new List<object?>(rdr.FieldCount);
                        for (int i = 0; i < rdr.FieldCount; i++)
                        {
                            if (rdr.IsDBNull(i)) row.Add(null);
                            else
                            {
                                var v = rdr.GetValue(i);
                                row.Add(v switch
                                {
                                    DateTime dt => dt.ToUniversalTime().ToString("o"),
                                    DateTimeOffset dto => dto.ToUniversalTime().ToString("o"),
                                    byte[] bin => Convert.ToBase64String(bin),
                                    _ => v
                                });
                            }
                        }
                        rows.Add(row);
                    }
                    tableList.Add(new { schema, table, columns = cols, rows });
                }

                var payload = new
                {
                    format = "korbian-pg-backup-v1",
                    database = conn.Database,
                    createdAtUtc = DateTime.UtcNow.ToString("o"),
                    tables = tableList
                };
                var bytes = JsonSerializer.SerializeToUtf8Bytes(payload);
                return Results.File(bytes, "application/json; charset=utf-8", $"hotel_sync_backup_{stamp}.json");
            }
        });

        // 3. Atomic restore from JSON backup (into current DB OR optional TargetDatabaseUrl for shifting servers)
        app.MapPost("/api/db-backup/restore", async (HttpContext ctx, PostgresRestoreRequest req, PosDbContext db, CancellationToken ct) =>
        {
            var auth = Authorize(ctx, config);
            if (!auth.Ok) return Results.Json(new { success = false, error = auth.Error }, statusCode: auth.StatusCode);
            if (useSqlite && string.IsNullOrWhiteSpace(req.TargetDatabaseUrl))
                return Results.BadRequest(new { success = false, error = "PostgreSQL required for DB restore." });
            if (req.Backup?.Tables == null || req.Backup.Tables.Count == 0)
                return Results.BadRequest(new { success = false, error = "Backup payload contains no tables." });

            string? connStr = db.Database.GetConnectionString();
            bool restoringToExternal = false;
            if (!string.IsNullOrWhiteSpace(req.TargetDatabaseUrl))
            {
                connStr = ParsePostgresConnection(req.TargetDatabaseUrl.Trim());
                if (connStr == null)
                    return Results.BadRequest(new { success = false, error = "Invalid TargetDatabaseUrl format. Use postgresql://user:pass@host/db or Npgsql Host=...; format." });
                restoringToExternal = true;
            }

            await using var conn = new NpgsqlConnection(connStr);
            await conn.OpenAsync(ct);

            // Only allow restoring into tables that actually exist in the target DB (safe against SQL injection)
            var existingTables = (await GetUserTablesAsync(conn, ct))
                .ToHashSet();

            await using var tx = await conn.BeginTransactionAsync(ct);
            var results = new List<object>();
            long totalInserted = 0;

            try
            {
                if (req.TruncateBeforeRestore)
                {
                    var toTruncate = req.Backup.Tables
                        .Where(t => AllowedSchemas.Contains(t.Schema) && existingTables.Contains((t.Schema, t.Table)))
                        .Select(t => $"{QuoteIdent(t.Schema)}.{QuoteIdent(t.Table)}")
                        .ToList();
                    if (toTruncate.Count > 0)
                    {
                        await using var trunc = new NpgsqlCommand($"TRUNCATE TABLE {string.Join(", ", toTruncate)} RESTART IDENTITY CASCADE;", conn, tx);
                        await trunc.ExecuteNonQueryAsync(ct);
                    }
                }

                foreach (var tbl in req.Backup.Tables)
                {
                    if (!AllowedSchemas.Contains(tbl.Schema) || !existingTables.Contains((tbl.Schema, tbl.Table)))
                    {
                        results.Add(new { schema = tbl.Schema, table = tbl.Table, skipped = true, reason = "Table not found on target DB" });
                        continue;
                    }

                    // Discover column data types on target DB for safe typed binding
                    var colTypes = await GetColumnTypesAsync(conn, tx, tbl.Schema, tbl.Table, ct);
                    var validIndices = new List<int>();
                    var validCols = new List<string>();
                    for (int i = 0; i < tbl.Columns.Count; i++)
                    {
                        if (colTypes.ContainsKey(tbl.Columns[i]))
                        {
                            validIndices.Add(i);
                            validCols.Add(tbl.Columns[i]);
                        }
                    }

                    if (validCols.Count == 0 || tbl.Rows == null || tbl.Rows.Count == 0)
                    {
                        results.Add(new { schema = tbl.Schema, table = tbl.Table, inserted = 0 });
                        continue;
                    }

                    string colList = string.Join(", ", validCols.Select(QuoteIdent));
                    string paramList = string.Join(", ", validCols.Select((_, idx) => $"@p{idx}"));
                    string insertSql = $"INSERT INTO {QuoteIdent(tbl.Schema)}.{QuoteIdent(tbl.Table)} ({colList}) VALUES ({paramList}) ON CONFLICT DO NOTHING;";

                    long inserted = 0;
                    foreach (var row in tbl.Rows)
                    {
                        await using var cmd = new NpgsqlCommand(insertSql, conn, tx);
                        for (int k = 0; k < validIndices.Count; k++)
                        {
                            int srcIdx = validIndices[k];
                            string colName = validCols[k];
                            string dataType = colTypes[colName];
                            object? val = srcIdx < row.Count ? ConvertJsonValue(row[srcIdx], dataType) : DBNull.Value;
                            cmd.Parameters.AddWithValue($"@p{k}", val ?? DBNull.Value);
                        }
                        inserted += await cmd.ExecuteNonQueryAsync(ct);
                    }

                    // Reset serial sequence if an "Id" column uses one
                    await TryResetSequenceAsync(conn, tx, tbl.Schema, tbl.Table, ct);

                    totalInserted += inserted;
                    results.Add(new { schema = tbl.Schema, table = tbl.Table, inserted, totalInBackup = tbl.Rows.Count });
                }

                await tx.CommitAsync(ct);
                return Results.Ok(new
                {
                    success = true,
                    target = restoringToExternal ? "external" : "current",
                    database = conn.Database,
                    truncated = req.TruncateBeforeRestore,
                    totalInserted,
                    tables = results
                });
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync(ct);
                return Results.Json(new { success = false, error = $"Restore rolled back: {ex.Message}" }, statusCode: 500);
            }
        });
    }

    private static (bool Ok, int StatusCode, string? Error) Authorize(HttpContext ctx, IConfiguration config)
    {
        var expected = Environment.GetEnvironmentVariable("DEVELOPER_MASTER_PASSWORD");
        if (string.IsNullOrWhiteSpace(expected)) expected = config["Security:DeveloperMasterPassword"];
        if (string.IsNullOrWhiteSpace(expected))
            return (false, 503, "DEVELOPER_MASTER_PASSWORD environment variable is not configured on Render.");

        var provided = ctx.Request.Headers["X-Developer-Password"].ToString();
        if (string.IsNullOrWhiteSpace(provided))
            return (false, 401, "Developer password required (X-Developer-Password header).");

        bool match = CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(provided)),
            SHA256.HashData(Encoding.UTF8.GetBytes(expected.Trim())));
        return match ? (true, 200, null) : (false, 401, "Invalid developer password.");
    }

    private static async Task<List<(string Schema, string Table)>> GetUserTablesAsync(NpgsqlConnection conn, CancellationToken ct)
    {
        var list = new List<(string, string)>();
        await using var cmd = new NpgsqlCommand("""
            SELECT table_schema, table_name
            FROM information_schema.tables
            WHERE table_type = 'BASE TABLE'
              AND table_schema = ANY(@schemas)
            ORDER BY table_schema, table_name;
            """, conn);
        cmd.Parameters.AddWithValue("@schemas", AllowedSchemas);
        await using var rdr = await cmd.ExecuteReaderAsync(ct);
        while (await rdr.ReadAsync(ct))
            list.Add((rdr.GetString(0), rdr.GetString(1)));
        return list;
    }

    private static async Task<Dictionary<string, string>> GetColumnTypesAsync(NpgsqlConnection conn, NpgsqlTransaction tx, string schema, string table, CancellationToken ct)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        await using var cmd = new NpgsqlCommand("""
            SELECT column_name, data_type
            FROM information_schema.columns
            WHERE table_schema = @s AND table_name = @t;
            """, conn, tx);
        cmd.Parameters.AddWithValue("@s", schema);
        cmd.Parameters.AddWithValue("@t", table);
        await using var rdr = await cmd.ExecuteReaderAsync(ct);
        while (await rdr.ReadAsync(ct))
            map[rdr.GetString(0)] = rdr.GetString(1).ToLowerInvariant();
        return map;
    }

    private static async Task TryResetSequenceAsync(NpgsqlConnection conn, NpgsqlTransaction tx, string schema, string table, CancellationToken ct)
    {
        try
        {
            await using var cmd = new NpgsqlCommand($"""
                SELECT setval(pg_get_serial_sequence('{schema}.{table}', 'Id'), COALESCE((SELECT MAX("Id") FROM {QuoteIdent(schema)}.{QuoteIdent(table)}), 1), true)
                WHERE pg_get_serial_sequence('{schema}.{table}', 'Id') IS NOT NULL;
                """, conn, tx);
            await cmd.ExecuteNonQueryAsync(ct);
        }
        catch { }
    }

    private static string? ParsePostgresConnection(string raw)
    {
        try
        {
            if (raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) || raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            {
                var uri = new Uri(raw);
                var userInfo = uri.UserInfo.Split(':');
                var b = new NpgsqlConnectionStringBuilder
                {
                    Host = uri.Host,
                    Port = uri.Port > 0 ? uri.Port : 5432,
                    Database = uri.AbsolutePath.TrimStart('/'),
                    Username = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : "",
                    Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "",
                    SslMode = SslMode.Prefer
                };
                return b.ConnectionString;
            }
            var validated = new NpgsqlConnectionStringBuilder(raw);
            return string.IsNullOrWhiteSpace(validated.Host) ? null : validated.ConnectionString;
        }
        catch
        {
            return null;
        }
    }

    private static object? ConvertJsonValue(JsonElement el, string pgType)
    {
        if (el.ValueKind == JsonValueKind.Null || el.ValueKind == JsonValueKind.Undefined)
            return DBNull.Value;

        try
        {
            if (pgType is "boolean")
                return el.ValueKind == JsonValueKind.True || (el.ValueKind == JsonValueKind.String && bool.Parse(el.GetString()!));
            if (pgType is "smallint")
                return el.ValueKind == JsonValueKind.Number ? el.GetInt16() : short.Parse(el.GetString()!);
            if (pgType is "integer")
                return el.ValueKind == JsonValueKind.Number ? el.GetInt32() : int.Parse(el.GetString()!);
            if (pgType is "bigint")
                return el.ValueKind == JsonValueKind.Number ? el.GetInt64() : long.Parse(el.GetString()!);
            if (pgType is "numeric" or "decimal")
                return el.ValueKind == JsonValueKind.Number ? el.GetDecimal() : decimal.Parse(el.GetString()!, CultureInfo.InvariantCulture);
            if (pgType is "double precision" or "real")
                return el.ValueKind == JsonValueKind.Number ? el.GetDouble() : double.Parse(el.GetString()!, CultureInfo.InvariantCulture);
            if (pgType.Contains("timestamp"))
            {
                var dt = DateTime.Parse(el.GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
                return pgType.Contains("with time zone") ? dt.ToUniversalTime() : DateTime.SpecifyKind(dt, DateTimeKind.Unspecified);
            }
            if (pgType is "date")
                return DateOnly.Parse(el.GetString()!, CultureInfo.InvariantCulture);
            if (pgType is "uuid")
                return Guid.Parse(el.GetString()!);
            if (pgType is "bytea")
                return Convert.FromBase64String(el.GetString()!);
            if (pgType is "json" or "jsonb")
                return el.ValueKind == JsonValueKind.String ? el.GetString()! : el.GetRawText();

            return el.ValueKind == JsonValueKind.String ? el.GetString()! : el.GetRawText();
        }
        catch
        {
            return el.ValueKind == JsonValueKind.String ? el.GetString()! : el.GetRawText();
        }
    }

    private static string FormatSqlLiteral(object val) => val switch
    {
        bool b => b ? "TRUE" : "FALSE",
        short or int or long => Convert.ToString(val, CultureInfo.InvariantCulture) ?? "0",
        float or double or decimal => Convert.ToString(val, CultureInfo.InvariantCulture) ?? "0",
        DateTime dt => $"'{dt.ToUniversalTime():yyyy-MM-dd HH:mm:ss.ffffff+00}'",
        DateTimeOffset dto => $"'{dto.ToUniversalTime():yyyy-MM-dd HH:mm:ss.ffffff+00}'",
        byte[] bytes => $"'\\x{Convert.ToHexString(bytes)}'",
        Guid g => $"'{g}'",
        _ => $"'{val.ToString()!.Replace("'", "''")}'"
    };

    private static string QuoteIdent(string ident) => $"\"{ident.Replace("\"", "\"\"")}\"";
}
