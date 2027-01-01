using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MyApi.Services;

public record MasterEscrowSyncDto(
    string MachineId,
    string? RestaurantName,
    string Username,
    string? FullName,
    string? PhoneNumber,
    string PinCode,
    string? Password);

public record MasterRecoveryViewRequest(
    string DeveloperPassword,
    string? MachineId);

public record OfflineRecoveryCodeRequest(
    string DeveloperPassword,
    string MachineId);

public static class MasterRecoveryEndpoints
{
    private const string OfflineRecoverySalt = "KORBIAN_MASTER_RECOVERY_2026_OFFLINE_SALT";

    private const string PostgresSchemaSql = """
        CREATE TABLE IF NOT EXISTS "MasterCredentialEscrow" (
            "Id" BIGSERIAL PRIMARY KEY,
            "MachineId" VARCHAR(80) NOT NULL,
            "RestaurantName" VARCHAR(200) NOT NULL DEFAULT '',
            "Username" VARCHAR(120) NOT NULL,
            "FullName" VARCHAR(160) NOT NULL DEFAULT '',
            "PhoneNumber" VARCHAR(40) NULL,
            "EncryptedPin" TEXT NOT NULL,
            "EncryptedPassword" TEXT NOT NULL,
            "UpdatedAtUtc" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            UNIQUE ("MachineId", "Username")
        );

        CREATE TABLE IF NOT EXISTS "MasterRecoveryAuditLogs" (
            "Id" BIGSERIAL PRIMARY KEY,
            "MachineId" VARCHAR(80) NOT NULL,
            "Action" VARCHAR(60) NOT NULL,
            "ClientIp" VARCHAR(80) NULL,
            "Details" TEXT NULL,
            "CreatedAtUtc" TIMESTAMPTZ NOT NULL DEFAULT NOW()
        );

        CREATE INDEX IF NOT EXISTS "IX_MasterRecoveryAudit_CreatedAt" ON "MasterRecoveryAuditLogs" ("CreatedAtUtc" DESC);
        """;

    public static async Task EnsureMasterRecoverySchemaAsync(DbContext db, bool useSqlite)
    {
        if (useSqlite) return;
        await db.Database.ExecuteSqlRawAsync(PostgresSchemaSql);
    }

    public static void MapMasterRecoveryEndpoints(this WebApplication app, IConfiguration config, bool useSqlite)
    {
        // 1. Desktop client syncs Master PIN/Password into AES-256-GCM encrypted escrow
        app.MapPost("/api/master-recovery/sync", async (
            HttpContext ctx,
            MasterEscrowSyncDto req,
            PosDbContext db,
            CancellationToken ct) =>
        {
            if (useSqlite)
                return Results.BadRequest(new { error = "PostgreSQL required for master recovery escrow." });
            if (string.IsNullOrWhiteSpace(req.MachineId) || string.IsNullOrWhiteSpace(req.Username) || string.IsNullOrWhiteSpace(req.PinCode))
                return Results.BadRequest(new { error = "MachineId, Username, and PinCode are required." });

            var key = GetEncryptionKey(config);
            if (key == null)
                return Results.Json(new { success = false, error = "Server recovery key not configured. Set DEVELOPER_MASTER_PASSWORD on Render." }, statusCode: 503);

            string encPin = Encrypt(req.PinCode.Trim(), key);
            string encPwd = Encrypt(req.Password?.Trim() ?? string.Empty, key);
            string mid = req.MachineId.Trim().ToUpperInvariant();
            string uname = req.Username.Trim().ToLowerInvariant();
            string ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "Unknown";

            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);

            await using (var cmd = new NpgsqlCommand("""
                INSERT INTO "MasterCredentialEscrow" (
                    "MachineId","RestaurantName","Username","FullName","PhoneNumber",
                    "EncryptedPin","EncryptedPassword","UpdatedAtUtc"
                )
                VALUES (@mid,@rname,@uname,@fname,@phone,@epin,@epwd,NOW())
                ON CONFLICT ("MachineId","Username") DO UPDATE SET
                    "RestaurantName"=EXCLUDED."RestaurantName",
                    "FullName"=EXCLUDED."FullName",
                    "PhoneNumber"=EXCLUDED."PhoneNumber",
                    "EncryptedPin"=EXCLUDED."EncryptedPin",
                    "EncryptedPassword"=EXCLUDED."EncryptedPassword",
                    "UpdatedAtUtc"=NOW();
                """, conn))
            {
                cmd.Parameters.AddWithValue("mid", mid);
                cmd.Parameters.AddWithValue("rname", req.RestaurantName?.Trim() ?? string.Empty);
                cmd.Parameters.AddWithValue("uname", uname);
                cmd.Parameters.AddWithValue("fname", req.FullName?.Trim() ?? string.Empty);
                cmd.Parameters.AddWithValue("phone", (object?)req.PhoneNumber?.Trim() ?? DBNull.Value);
                cmd.Parameters.AddWithValue("epin", encPin);
                cmd.Parameters.AddWithValue("epwd", encPwd);
                await cmd.ExecuteNonQueryAsync(ct);
            }

            await WriteAuditAsync(conn, mid, "Sync", ip, $"Synced escrow for @{uname}", ct);
            return Results.Ok(new { success = true, machineId = mid, username = uname });
        });

        // 2. Developer retrieves decrypted Master PIN/Password using server-side Developer Password
        app.MapPost("/api/master-recovery/view", async (
            HttpContext ctx,
            MasterRecoveryViewRequest req,
            PosDbContext db,
            CancellationToken ct) =>
        {
            if (useSqlite)
                return Results.BadRequest(new { error = "PostgreSQL required for master recovery escrow." });

            var expectedPwd = GetDeveloperPassword(config);
            if (string.IsNullOrEmpty(expectedPwd))
                return Results.Json(new { success = false, error = "DEVELOPER_MASTER_PASSWORD environment variable is not configured on Render." }, statusCode: 503);

            string provided = !string.IsNullOrWhiteSpace(req.DeveloperPassword)
                ? req.DeveloperPassword
                : (ctx.Request.Headers["X-Developer-Password"].FirstOrDefault() ?? string.Empty);

            string midFilter = req.MachineId?.Trim().ToUpperInvariant() ?? string.Empty;
            string ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "Unknown";

            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);

            if (!SecureEquals(provided, expectedPwd))
            {
                await WriteAuditAsync(conn, string.IsNullOrEmpty(midFilter) ? "ALL" : midFilter, "ViewFailedAuth", ip, "Invalid developer password attempt", ct);
                return Results.Json(new { success = false, error = "Invalid developer password." }, statusCode: 401);
            }

            var key = GetEncryptionKey(config)!;
            var items = new List<object>();

            await using (var cmd = conn.CreateCommand())
            {
                if (!string.IsNullOrEmpty(midFilter))
                {
                    cmd.CommandText = """
                        SELECT "MachineId","RestaurantName","Username","FullName","PhoneNumber",
                               "EncryptedPin","EncryptedPassword","UpdatedAtUtc"
                        FROM "MasterCredentialEscrow"
                        WHERE "MachineId" = @mid
                        ORDER BY "UpdatedAtUtc" DESC;
                        """;
                    cmd.Parameters.AddWithValue("mid", midFilter);
                }
                else
                {
                    cmd.CommandText = """
                        SELECT "MachineId","RestaurantName","Username","FullName","PhoneNumber",
                               "EncryptedPin","EncryptedPassword","UpdatedAtUtc"
                        FROM "MasterCredentialEscrow"
                        ORDER BY "UpdatedAtUtc" DESC
                        LIMIT 100;
                        """;
                }

                await using var rdr = await cmd.ExecuteReaderAsync(ct);
                while (await rdr.ReadAsync(ct))
                {
                    string decPin = SafeDecrypt(rdr.GetString(5), key);
                    string decPwd = SafeDecrypt(rdr.GetString(6), key);
                    items.Add(new
                    {
                        machineId = rdr.GetString(0),
                        restaurantName = rdr.GetString(1),
                        username = rdr.GetString(2),
                        fullName = rdr.GetString(3),
                        phoneNumber = rdr.IsDBNull(4) ? null : rdr.GetString(4),
                        pinCode = decPin,
                        password = decPwd,
                        updatedAtUtc = rdr.GetDateTime(7)
                    });
                }
            }

            await WriteAuditAsync(conn, string.IsNullOrEmpty(midFilter) ? "ALL" : midFilter, "View", ip, $"Viewed {items.Count} master escrow record(s)", ct);
            return Results.Ok(new { success = true, count = items.Count, items });
        });

        // 3. Developer generates today's Offline Recovery Code for a specific MachineId
        app.MapPost("/api/master-recovery/offline-code", async (
            HttpContext ctx,
            OfflineRecoveryCodeRequest req,
            PosDbContext db,
            CancellationToken ct) =>
        {
            var expectedPwd = GetDeveloperPassword(config);
            if (string.IsNullOrEmpty(expectedPwd))
                return Results.Json(new { success = false, error = "DEVELOPER_MASTER_PASSWORD environment variable is not configured on Render." }, statusCode: 503);

            string mid = req.MachineId?.Trim().ToUpperInvariant() ?? string.Empty;
            if (string.IsNullOrEmpty(mid))
                return Results.BadRequest(new { success = false, error = "MachineId is required." });

            string ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "Unknown";

            if (!SecureEquals(req.DeveloperPassword ?? string.Empty, expectedPwd))
            {
                if (!useSqlite)
                {
                    await using var failConn = new NpgsqlConnection(db.Database.GetConnectionString());
                    await failConn.OpenAsync(ct);
                    await WriteAuditAsync(failConn, mid, "OfflineCodeFailedAuth", ip, "Invalid developer password attempt", ct);
                }
                return Results.Json(new { success = false, error = "Invalid developer password." }, statusCode: 401);
            }

            string dateUtc = DateTime.UtcNow.ToString("yyyy-MM-dd");
            string code = GenerateOfflineRecoveryCode(mid, dateUtc);

            if (!useSqlite)
            {
                await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
                await conn.OpenAsync(ct);
                await WriteAuditAsync(conn, mid, "OfflineCodeGenerated", ip, $"Generated offline reset code for {dateUtc}", ct);
            }

            return Results.Ok(new { success = true, machineId = mid, dateUtc, recoveryCode = code });
        });

        // 4. Developer views audit logs for master recovery access
        app.MapGet("/api/master-recovery/audit", async (
            HttpContext ctx,
            int? limit,
            PosDbContext db,
            CancellationToken ct) =>
        {
            if (useSqlite)
                return Results.BadRequest(new { error = "PostgreSQL required for master recovery audit logs." });

            var expectedPwd = GetDeveloperPassword(config);
            if (string.IsNullOrEmpty(expectedPwd))
                return Results.Json(new { success = false, error = "DEVELOPER_MASTER_PASSWORD is not configured on Render." }, statusCode: 503);

            string provided = ctx.Request.Headers["X-Developer-Password"].FirstOrDefault() ?? string.Empty;
            if (!SecureEquals(provided, expectedPwd))
                return Results.Json(new { success = false, error = "Invalid developer password." }, statusCode: 401);

            int maxRows = Math.Clamp(limit ?? 50, 1, 200);
            var logs = new List<object>();

            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT "Id","MachineId","Action","ClientIp","Details","CreatedAtUtc"
                FROM "MasterRecoveryAuditLogs"
                ORDER BY "CreatedAtUtc" DESC
                LIMIT @maxRows;
                """;
            cmd.Parameters.AddWithValue("maxRows", maxRows);

            await using var rdr = await cmd.ExecuteReaderAsync(ct);
            while (await rdr.ReadAsync(ct))
            {
                logs.Add(new
                {
                    id = rdr.GetInt64(0),
                    machineId = rdr.GetString(1),
                    action = rdr.GetString(2),
                    clientIp = rdr.IsDBNull(3) ? null : rdr.GetString(3),
                    details = rdr.IsDBNull(4) ? null : rdr.GetString(4),
                    createdAtUtc = rdr.GetDateTime(5)
                });
            }

            return Results.Ok(new { success = true, count = logs.Count, logs });
        });
    }

    public static string GenerateOfflineRecoveryCode(string machineId, string dateUtc)
    {
        var raw = Encoding.UTF8.GetBytes($"{machineId.Trim().ToUpperInvariant()}:{dateUtc.Trim()}");
        var key = Encoding.UTF8.GetBytes(OfflineRecoverySalt);
        using var hmac = new HMACSHA256(key);
        var hex = Convert.ToHexString(hmac.ComputeHash(raw)).ToUpperInvariant();
        return $"{hex[..4]}-{hex.Substring(4, 4)}";
    }

    private static string? GetDeveloperPassword(IConfiguration config)
    {
        var env = Environment.GetEnvironmentVariable("DEVELOPER_MASTER_PASSWORD");
        if (!string.IsNullOrWhiteSpace(env)) return env.Trim();
        var cfg = config["Security:DeveloperMasterPassword"];
        return string.IsNullOrWhiteSpace(cfg) ? null : cfg.Trim();
    }

    private static byte[]? GetEncryptionKey(IConfiguration config)
    {
        var explicitKey = Environment.GetEnvironmentVariable("DEVELOPER_RECOVERY_KEY");
        var source = !string.IsNullOrWhiteSpace(explicitKey)
            ? explicitKey.Trim()
            : GetDeveloperPassword(config);
        if (string.IsNullOrWhiteSpace(source)) return null;
        return SHA256.HashData(Encoding.UTF8.GetBytes(source + "|KORBIAN_MASTER_ESCROW_V1"));
    }

    private static bool SecureEquals(string a, string b)
    {
        var ba = SHA256.HashData(Encoding.UTF8.GetBytes(a));
        var bb = SHA256.HashData(Encoding.UTF8.GetBytes(b));
        return CryptographicOperations.FixedTimeEquals(ba, bb);
    }

    private static string Encrypt(string plaintext, byte[] key)
    {
        if (string.IsNullOrEmpty(plaintext)) return string.Empty;
        var nonce = RandomNumberGenerator.GetBytes(12);
        var plainBytes = Encoding.UTF8.GetBytes(plaintext);
        var cipher = new byte[plainBytes.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(key, 16);
        aes.Encrypt(nonce, plainBytes, cipher, tag);
        var packed = new byte[12 + 16 + cipher.Length];
        Buffer.BlockCopy(nonce, 0, packed, 0, 12);
        Buffer.BlockCopy(tag, 0, packed, 12, 16);
        Buffer.BlockCopy(cipher, 0, packed, 28, cipher.Length);
        return Convert.ToBase64String(packed);
    }

    private static string SafeDecrypt(string encoded, byte[] key)
    {
        if (string.IsNullOrEmpty(encoded)) return string.Empty;
        try
        {
            var packed = Convert.FromBase64String(encoded);
            if (packed.Length < 28) return string.Empty;
            var nonce = packed.AsSpan(0, 12);
            var tag = packed.AsSpan(12, 16);
            var cipher = packed.AsSpan(28);
            var plain = new byte[cipher.Length];
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(nonce, cipher, tag, plain);
            return Encoding.UTF8.GetString(plain);
        }
        catch
        {
            return "[Decryption Error - Check Key]";
        }
    }

    private static async Task WriteAuditAsync(NpgsqlConnection conn, string machineId, string action, string ip, string details, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand("""
            INSERT INTO "MasterRecoveryAuditLogs" ("MachineId","Action","ClientIp","Details")
            VALUES (@mid,@act,@ip,@det);
            """, conn);
        cmd.Parameters.AddWithValue("mid", machineId);
        cmd.Parameters.AddWithValue("act", action);
        cmd.Parameters.AddWithValue("ip", ip);
        cmd.Parameters.AddWithValue("det", details);
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
