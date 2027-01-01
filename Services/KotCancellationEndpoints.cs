using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MyApi.Services;

public record KotModificationSyncDto(
    long LocalId,
    string SourceDeviceId,
    string ChangeNumber,
    string? KotNumber,
    string OrderNumber,
    string TableNumber,
    string ItemName,
    decimal ItemPrice,
    int OriginalQuantity,
    int CancelledQuantity,
    int NewQuantity,
    decimal CancelledAmount,
    string ActionType,
    string Reason,
    string CancelledBy,
    DateTime? CreatedAt,
    bool PrintedToKitchen,
    string? Notes);

public static class KotCancellationEndpoints
{
    private const string PostgresSchemaSql = """
        CREATE TABLE IF NOT EXISTS "KotModificationRecords" (
            "Id" BIGSERIAL PRIMARY KEY,
            "LocalId" BIGINT NOT NULL,
            "SourceDeviceId" VARCHAR(64) NOT NULL DEFAULT 'POS-MAIN-01',
            "ChangeNumber" VARCHAR(80) NOT NULL,
            "KotNumber" VARCHAR(80) NOT NULL DEFAULT '',
            "OrderNumber" VARCHAR(80) NOT NULL,
            "TableNumber" VARCHAR(40) NOT NULL DEFAULT 'Counter',
            "ItemName" VARCHAR(200) NOT NULL,
            "ItemPrice" NUMERIC(12,2) NOT NULL DEFAULT 0,
            "OriginalQuantity" INTEGER NOT NULL DEFAULT 1,
            "CancelledQuantity" INTEGER NOT NULL DEFAULT 1,
            "NewQuantity" INTEGER NOT NULL DEFAULT 0,
            "CancelledAmount" NUMERIC(12,2) NOT NULL DEFAULT 0,
            "ActionType" VARCHAR(40) NOT NULL DEFAULT 'Cancelled',
            "Reason" VARCHAR(200) NOT NULL DEFAULT 'Customer Request',
            "CancelledBy" VARCHAR(120) NOT NULL DEFAULT 'Cashier',
            "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            "PrintedToKitchen" BOOLEAN NOT NULL DEFAULT FALSE,
            "Notes" TEXT NULL,
            "SyncedAtUtc" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            UNIQUE ("SourceDeviceId", "ChangeNumber")
        );

        CREATE INDEX IF NOT EXISTS "IX_KotMod_TableNumber" ON "KotModificationRecords" ("TableNumber");
        CREATE INDEX IF NOT EXISTS "IX_KotMod_CreatedAt" ON "KotModificationRecords" ("CreatedAt" DESC);
        CREATE INDEX IF NOT EXISTS "IX_KotMod_ActionType" ON "KotModificationRecords" ("ActionType");
        """;

    public static async Task EnsureKotCancellationSchemaAsync(DbContext db, bool useSqlite)
    {
        if (useSqlite) return;
        await db.Database.ExecuteSqlRawAsync(PostgresSchemaSql);
    }

    public static void MapKotCancellationEndpoints(this WebApplication app, bool useSqlite)
    {
        app.MapGet("/api/kot-cancellations", async (
            DateTime? fromDate,
            DateTime? toDate,
            string? tableNumber,
            string? actionType,
            int? limit,
            PosDbContext db,
            CancellationToken ct) =>
        {
            if (useSqlite)
                return Results.BadRequest(new { error = "PostgreSQL required for cloud KOT cancellations." });

            int maxRows = Math.Clamp(limit ?? 200, 1, 500);
            var list = new List<object>();

            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);

            var clauses = new List<string>();
            await using var cmd = conn.CreateCommand();

            if (fromDate.HasValue)
            {
                clauses.Add("\"CreatedAt\" >= @fromDate");
                cmd.Parameters.AddWithValue("fromDate", DateTime.SpecifyKind(fromDate.Value.Date, DateTimeKind.Utc));
            }
            if (toDate.HasValue)
            {
                clauses.Add("\"CreatedAt\" < @toDate");
                cmd.Parameters.AddWithValue("toDate", DateTime.SpecifyKind(toDate.Value.Date.AddDays(1), DateTimeKind.Utc));
            }
            if (!string.IsNullOrWhiteSpace(tableNumber) && !tableNumber.Equals("All", StringComparison.OrdinalIgnoreCase))
            {
                clauses.Add("\"TableNumber\" = @tableNumber");
                cmd.Parameters.AddWithValue("tableNumber", tableNumber.Trim());
            }
            if (!string.IsNullOrWhiteSpace(actionType) && !actionType.Equals("All", StringComparison.OrdinalIgnoreCase))
            {
                clauses.Add("\"ActionType\" = @actionType");
                cmd.Parameters.AddWithValue("actionType", actionType.Trim());
            }

            string whereSql = clauses.Count > 0 ? "WHERE " + string.Join(" AND ", clauses) : string.Empty;
            cmd.CommandText = $"""
                SELECT "Id", "LocalId", "SourceDeviceId", "ChangeNumber", "KotNumber", "OrderNumber",
                       "TableNumber", "ItemName", "ItemPrice", "OriginalQuantity", "CancelledQuantity",
                       "NewQuantity", "CancelledAmount", "ActionType", "Reason", "CancelledBy",
                       "CreatedAt", "PrintedToKitchen", "Notes", "SyncedAtUtc"
                FROM "KotModificationRecords"
                {whereSql}
                ORDER BY "CreatedAt" DESC
                LIMIT @maxRows
                """;
            cmd.Parameters.AddWithValue("maxRows", maxRows);

            int totalCancelledQty = 0;
            decimal totalCancelledAmount = 0m;

            await using var rdr = await cmd.ExecuteReaderAsync(ct);
            while (await rdr.ReadAsync(ct))
            {
                int cancelledQty = rdr.GetInt32(10);
                decimal cancelledAmt = rdr.GetDecimal(12);
                totalCancelledQty += cancelledQty;
                totalCancelledAmount += cancelledAmt;

                list.Add(new
                {
                    id = rdr.GetInt64(0),
                    localId = rdr.GetInt64(1),
                    sourceDeviceId = rdr.GetString(2),
                    changeNumber = rdr.GetString(3),
                    kotNumber = rdr.GetString(4),
                    orderNumber = rdr.GetString(5),
                    tableNumber = rdr.GetString(6),
                    itemName = rdr.GetString(7),
                    itemPrice = rdr.GetDecimal(8),
                    originalQuantity = rdr.GetInt32(9),
                    cancelledQuantity = cancelledQty,
                    newQuantity = rdr.GetInt32(11),
                    cancelledAmount = cancelledAmt,
                    actionType = rdr.GetString(13),
                    reason = rdr.GetString(14),
                    cancelledBy = rdr.GetString(15),
                    createdAt = rdr.GetDateTime(16),
                    printedToKitchen = rdr.GetBoolean(17),
                    notes = rdr.IsDBNull(18) ? null : rdr.GetString(18),
                    syncedAtUtc = rdr.GetDateTime(19)
                });
            }

            return Results.Ok(new
            {
                success = true,
                count = list.Count,
                totalCancelledQuantity = totalCancelledQty,
                totalCancelledAmount,
                records = list
            });
        });

        app.MapGet("/api/kot-cancellations/summary", async (
            DateTime? fromDate,
            DateTime? toDate,
            PosDbContext db,
            CancellationToken ct) =>
        {
            if (useSqlite)
                return Results.BadRequest(new { error = "PostgreSQL required for cloud KOT cancellations." });

            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);

            var clauses = new List<string>();
            await using var cmd = conn.CreateCommand();
            if (fromDate.HasValue)
            {
                clauses.Add("\"CreatedAt\" >= @fromDate");
                cmd.Parameters.AddWithValue("fromDate", DateTime.SpecifyKind(fromDate.Value.Date, DateTimeKind.Utc));
            }
            if (toDate.HasValue)
            {
                clauses.Add("\"CreatedAt\" < @toDate");
                cmd.Parameters.AddWithValue("toDate", DateTime.SpecifyKind(toDate.Value.Date.AddDays(1), DateTimeKind.Utc));
            }
            string whereSql = clauses.Count > 0 ? "WHERE " + string.Join(" AND ", clauses) : string.Empty;

            cmd.CommandText = $"""
                SELECT COUNT(*),
                       COALESCE(SUM("CancelledQuantity"), 0),
                       COALESCE(SUM("CancelledAmount"), 0),
                       COUNT(*) FILTER (WHERE "ActionType" = 'Cancelled'),
                       COUNT(*) FILTER (WHERE "ActionType" = 'Reduced')
                FROM "KotModificationRecords"
                {whereSql}
                """;

            await using var rdr = await cmd.ExecuteReaderAsync(ct);
            await rdr.ReadAsync(ct);
            return Results.Ok(new
            {
                success = true,
                totalModifications = rdr.GetInt64(0),
                totalCancelledQuantity = rdr.GetInt64(1),
                totalCancelledAmount = rdr.GetDecimal(2),
                fullCancellations = rdr.GetInt64(3),
                partialReductions = rdr.GetInt64(4)
            });
        });

        app.MapPost("/api/kot-cancellations", async (
            KotModificationSyncDto item,
            PosDbContext db,
            CancellationToken ct) =>
        {
            if (useSqlite)
                return Results.BadRequest(new { error = "PostgreSQL required for cloud KOT cancellations." });
            if (string.IsNullOrWhiteSpace(item.ChangeNumber) || string.IsNullOrWhiteSpace(item.ItemName))
                return Results.BadRequest(new { error = "ChangeNumber and ItemName are required." });

            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            string deviceId = string.IsNullOrWhiteSpace(item.SourceDeviceId) ? "POS-MAIN-01" : item.SourceDeviceId.Trim();
            await UpsertRecordAsync(conn, tx, item, deviceId, ct);
            await tx.CommitAsync(ct);

            return Results.Ok(new { success = true, changeNumber = item.ChangeNumber, sourceDeviceId = deviceId });
        });

        app.MapPost("/api/sync/kot-cancellations", async (
            List<KotModificationSyncDto> items,
            PosDbContext db,
            CancellationToken ct) =>
        {
            if (useSqlite)
                return Results.BadRequest(new { error = "PostgreSQL required for cloud KOT cancellations." });
            if (items.Count == 0)
                return Results.Ok(new { success = true, synced = 0 });

            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            long maxId = 0;
            string deviceId = string.IsNullOrWhiteSpace(items[0].SourceDeviceId) ? "POS-MAIN-01" : items[0].SourceDeviceId.Trim();

            foreach (var item in items)
            {
                if (string.IsNullOrWhiteSpace(item.ChangeNumber) || string.IsNullOrWhiteSpace(item.ItemName))
                    continue;
                maxId = Math.Max(maxId, item.LocalId);
                string dev = string.IsNullOrWhiteSpace(item.SourceDeviceId) ? deviceId : item.SourceDeviceId.Trim();
                await UpsertRecordAsync(conn, tx, item, dev, ct);
            }

            await using (var cp = new NpgsqlCommand("""
                INSERT INTO "SyncCheckpoints" ("SourceDeviceId","EntityName","LastLocalId","RowsSynced","LastSyncedAtUtc")
                VALUES (@dev,'KotModificationRecords',@lid,@cnt,NOW())
                ON CONFLICT ("SourceDeviceId","EntityName") DO UPDATE SET
                    "LastLocalId"=GREATEST("SyncCheckpoints"."LastLocalId",EXCLUDED."LastLocalId"),
                    "RowsSynced"=EXCLUDED."RowsSynced","LastSyncedAtUtc"=NOW();
                """, conn, tx))
            {
                cp.Parameters.AddWithValue("dev", deviceId);
                cp.Parameters.AddWithValue("lid", maxId);
                cp.Parameters.AddWithValue("cnt", items.Count);
                await cp.ExecuteNonQueryAsync(ct);
            }

            await using (var log = new NpgsqlCommand("""
                INSERT INTO "SyncAuditLogs" ("SourceDeviceId","EntityName","RowsProcessed","Status","Message")
                VALUES (@dev,'KotModificationRecords',@cnt,'Success','API batch sync');
                """, conn, tx))
            {
                log.Parameters.AddWithValue("dev", deviceId);
                log.Parameters.AddWithValue("cnt", items.Count);
                await log.ExecuteNonQueryAsync(ct);
            }

            await tx.CommitAsync(ct);
            return Results.Ok(new { success = true, synced = items.Count });
        });
    }

    private static async Task UpsertRecordAsync(
        NpgsqlConnection conn,
        NpgsqlTransaction tx,
        KotModificationSyncDto item,
        string deviceId,
        CancellationToken ct)
    {
        var createdAtUtc = item.CreatedAt.HasValue
            ? (item.CreatedAt.Value.Kind == DateTimeKind.Utc
                ? item.CreatedAt.Value
                : item.CreatedAt.Value.ToUniversalTime())
            : DateTime.UtcNow;

        await using var cmd = new NpgsqlCommand("""
            INSERT INTO "KotModificationRecords" (
                "LocalId","SourceDeviceId","ChangeNumber","KotNumber","OrderNumber","TableNumber",
                "ItemName","ItemPrice","OriginalQuantity","CancelledQuantity","NewQuantity","CancelledAmount",
                "ActionType","Reason","CancelledBy","CreatedAt","PrintedToKitchen","Notes","SyncedAtUtc"
            )
            VALUES (
                @lid,@dev,@cnum,@knum,@onum,@tnum,
                @iname,@iprice,@oqty,@cqty,@nqty,@camt,
                @act,@rsn,@cby,@cat,@ptk,@notes,NOW()
            )
            ON CONFLICT ("SourceDeviceId","ChangeNumber") DO UPDATE SET
                "LocalId"=EXCLUDED."LocalId",
                "KotNumber"=EXCLUDED."KotNumber",
                "OrderNumber"=EXCLUDED."OrderNumber",
                "TableNumber"=EXCLUDED."TableNumber",
                "ItemName"=EXCLUDED."ItemName",
                "ItemPrice"=EXCLUDED."ItemPrice",
                "OriginalQuantity"=EXCLUDED."OriginalQuantity",
                "CancelledQuantity"=EXCLUDED."CancelledQuantity",
                "NewQuantity"=EXCLUDED."NewQuantity",
                "CancelledAmount"=EXCLUDED."CancelledAmount",
                "ActionType"=EXCLUDED."ActionType",
                "Reason"=EXCLUDED."Reason",
                "CancelledBy"=EXCLUDED."CancelledBy",
                "PrintedToKitchen"=EXCLUDED."PrintedToKitchen",
                "Notes"=EXCLUDED."Notes",
                "SyncedAtUtc"=NOW();
            """, conn, tx);

        cmd.Parameters.AddWithValue("lid", item.LocalId);
        cmd.Parameters.AddWithValue("dev", deviceId);
        cmd.Parameters.AddWithValue("cnum", item.ChangeNumber.Trim());
        cmd.Parameters.AddWithValue("knum", item.KotNumber?.Trim() ?? string.Empty);
        cmd.Parameters.AddWithValue("onum", item.OrderNumber?.Trim() ?? string.Empty);
        cmd.Parameters.AddWithValue("tnum", string.IsNullOrWhiteSpace(item.TableNumber) ? "Counter" : item.TableNumber.Trim());
        cmd.Parameters.AddWithValue("iname", item.ItemName.Trim());
        cmd.Parameters.AddWithValue("iprice", item.ItemPrice);
        cmd.Parameters.AddWithValue("oqty", item.OriginalQuantity);
        cmd.Parameters.AddWithValue("cqty", item.CancelledQuantity);
        cmd.Parameters.AddWithValue("nqty", item.NewQuantity);
        cmd.Parameters.AddWithValue("camt", item.CancelledAmount);
        cmd.Parameters.AddWithValue("act", string.IsNullOrWhiteSpace(item.ActionType) ? "Cancelled" : item.ActionType.Trim());
        cmd.Parameters.AddWithValue("rsn", string.IsNullOrWhiteSpace(item.Reason) ? "Customer Request" : item.Reason.Trim());
        cmd.Parameters.AddWithValue("cby", string.IsNullOrWhiteSpace(item.CancelledBy) ? "Cashier" : item.CancelledBy.Trim());
        cmd.Parameters.AddWithValue("cat", createdAtUtc);
        cmd.Parameters.AddWithValue("ptk", item.PrintedToKitchen);
        cmd.Parameters.AddWithValue("notes", (object?)item.Notes ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
