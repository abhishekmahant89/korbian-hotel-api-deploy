using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MyApi.Services;

public record HotelRoomSyncDto(
    long LocalId,
    string SourceDeviceId,
    string RoomNumber,
    string Floor,
    string RoomType,
    decimal TariffPerNight,
    int MaxGuests,
    string Status,
    string Amenities,
    long? CurrentBookingId,
    string? Notes,
    string UpdatedAt);

public record HotelBookingSyncDto(
    long LocalId,
    string SourceDeviceId,
    string BookingNumber,
    long RoomId,
    string RoomNumber,
    string RoomType,
    string GuestName,
    string GuestPhone,
    string? GuestEmail,
    string IdProofType,
    string? IdProofNumber,
    string? GuestAddress,
    int AdultsCount,
    int ChildrenCount,
    string? CompanyName,
    string? GuestGstin,
    string CheckInDate,
    string ExpectedCheckOutDate,
    string? ActualCheckOutDate,
    int Nights,
    decimal TariffPerNight,
    decimal RoomChargesTotal,
    decimal RestaurantChargesTotal,
    decimal ExtraChargesTotal,
    decimal DiscountAmount,
    decimal TaxRate,
    decimal TaxAmount,
    decimal GrandTotal,
    decimal AdvancePaid,
    decimal PaidAmount,
    decimal BalanceDue,
    string BookingStatus,
    string PaymentStatus,
    string PaymentMethod,
    string? Notes,
    string CreatedAt);

public static class HotelSyncEndpoints
{
    private const string PostgresSchemaSql = """
        CREATE TABLE IF NOT EXISTS "HotelRooms" (
            "Id" BIGSERIAL PRIMARY KEY,
            "LocalId" BIGINT NOT NULL,
            "SourceDeviceId" VARCHAR(64) NOT NULL DEFAULT 'POS-MAIN-01',
            "RoomNumber" VARCHAR(40) NOT NULL UNIQUE,
            "Floor" VARCHAR(60) NOT NULL DEFAULT '1st Floor',
            "RoomType" VARCHAR(60) NOT NULL DEFAULT 'Standard',
            "TariffPerNight" NUMERIC(12,2) NOT NULL DEFAULT 1500,
            "MaxGuests" INTEGER NOT NULL DEFAULT 2,
            "Status" VARCHAR(40) NOT NULL DEFAULT 'Available',
            "Amenities" TEXT NOT NULL DEFAULT 'AC, WiFi, TV',
            "CurrentBookingId" BIGINT NULL,
            "Notes" TEXT NULL,
            "UpdatedAt" VARCHAR(64) NOT NULL,
            "SyncedAtUtc" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            UNIQUE ("SourceDeviceId", "LocalId")
        );

        CREATE TABLE IF NOT EXISTS "HotelBookings" (
            "Id" BIGSERIAL PRIMARY KEY,
            "LocalId" BIGINT NOT NULL,
            "SourceDeviceId" VARCHAR(64) NOT NULL DEFAULT 'POS-MAIN-01',
            "BookingNumber" VARCHAR(80) NOT NULL UNIQUE,
            "RoomId" BIGINT NOT NULL,
            "RoomNumber" VARCHAR(40) NOT NULL,
            "RoomType" VARCHAR(60) NOT NULL DEFAULT 'Standard',
            "GuestName" VARCHAR(160) NOT NULL,
            "GuestPhone" VARCHAR(40) NOT NULL,
            "GuestEmail" VARCHAR(200) NULL,
            "IdProofType" VARCHAR(60) NOT NULL DEFAULT 'Aadhaar',
            "IdProofNumber" VARCHAR(120) NULL,
            "GuestAddress" TEXT NULL,
            "AdultsCount" INTEGER NOT NULL DEFAULT 1,
            "ChildrenCount" INTEGER NOT NULL DEFAULT 0,
            "CompanyName" VARCHAR(180) NULL,
            "GuestGstin" VARCHAR(40) NULL,
            "CheckInDate" VARCHAR(64) NOT NULL,
            "ExpectedCheckOutDate" VARCHAR(64) NOT NULL,
            "ActualCheckOutDate" VARCHAR(64) NULL,
            "Nights" INTEGER NOT NULL DEFAULT 1,
            "TariffPerNight" NUMERIC(12,2) NOT NULL DEFAULT 0,
            "RoomChargesTotal" NUMERIC(12,2) NOT NULL DEFAULT 0,
            "RestaurantChargesTotal" NUMERIC(12,2) NOT NULL DEFAULT 0,
            "ExtraChargesTotal" NUMERIC(12,2) NOT NULL DEFAULT 0,
            "DiscountAmount" NUMERIC(12,2) NOT NULL DEFAULT 0,
            "TaxRate" NUMERIC(6,2) NOT NULL DEFAULT 12,
            "TaxAmount" NUMERIC(12,2) NOT NULL DEFAULT 0,
            "GrandTotal" NUMERIC(12,2) NOT NULL DEFAULT 0,
            "AdvancePaid" NUMERIC(12,2) NOT NULL DEFAULT 0,
            "PaidAmount" NUMERIC(12,2) NOT NULL DEFAULT 0,
            "BalanceDue" NUMERIC(12,2) NOT NULL DEFAULT 0,
            "BookingStatus" VARCHAR(40) NOT NULL DEFAULT 'CheckedIn',
            "PaymentStatus" VARCHAR(40) NOT NULL DEFAULT 'Pending',
            "PaymentMethod" VARCHAR(40) NOT NULL DEFAULT 'Cash',
            "Notes" TEXT NULL,
            "CreatedAt" VARCHAR(64) NOT NULL,
            "SyncedAtUtc" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            UNIQUE ("SourceDeviceId", "LocalId")
        );

        CREATE INDEX IF NOT EXISTS "IX_HotelBookings_RoomNumber" ON "HotelBookings" ("RoomNumber");
        CREATE INDEX IF NOT EXISTS "IX_HotelBookings_Status" ON "HotelBookings" ("BookingStatus");

        CREATE TABLE IF NOT EXISTS "HotelRoomCharges" (
            "Id" BIGSERIAL PRIMARY KEY,
            "LocalId" BIGINT NOT NULL,
            "SourceDeviceId" VARCHAR(64) NOT NULL DEFAULT 'POS-MAIN-01',
            "BookingId" BIGINT NOT NULL,
            "RoomNumber" VARCHAR(40) NOT NULL,
            "ChargeType" VARCHAR(60) NOT NULL DEFAULT 'Extra',
            "Description" TEXT NOT NULL,
            "Amount" NUMERIC(12,2) NOT NULL DEFAULT 0,
            "OrderId" BIGINT NULL,
            "AddedAt" VARCHAR(64) NOT NULL,
            "SyncedAtUtc" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            UNIQUE ("SourceDeviceId", "LocalId")
        );

        CREATE TABLE IF NOT EXISTS "HotelHousekeepingTasks" (
            "Id" BIGSERIAL PRIMARY KEY,
            "LocalId" BIGINT NOT NULL,
            "SourceDeviceId" VARCHAR(64) NOT NULL DEFAULT 'POS-MAIN-01',
            "RoomId" BIGINT NOT NULL,
            "RoomNumber" VARCHAR(40) NOT NULL,
            "TaskType" VARCHAR(80) NOT NULL DEFAULT 'Checkout Cleaning',
            "AssignedTo" VARCHAR(120) NOT NULL DEFAULT 'Housekeeping Staff',
            "Priority" VARCHAR(40) NOT NULL DEFAULT 'Normal',
            "Status" VARCHAR(40) NOT NULL DEFAULT 'Pending',
            "Notes" TEXT NULL,
            "CreatedAt" VARCHAR(64) NOT NULL,
            "CompletedAt" VARCHAR(64) NULL,
            "SyncedAtUtc" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            UNIQUE ("SourceDeviceId", "LocalId")
        );

        CREATE TABLE IF NOT EXISTS "ForeignGuestDetails" (
            "Id" BIGSERIAL PRIMARY KEY,
            "LocalId" BIGINT NOT NULL,
            "SourceDeviceId" VARCHAR(64) NOT NULL DEFAULT 'POS-MAIN-01',
            "PublicId" VARCHAR(80) NOT NULL UNIQUE,
            "PropertyId" INTEGER NOT NULL DEFAULT 1,
            "BranchId" INTEGER NOT NULL DEFAULT 1,
            "BookingId" BIGINT NULL,
            "GuestFullName" VARCHAR(180) NOT NULL,
            "Nationality" VARCHAR(100) NOT NULL,
            "DateOfBirth" VARCHAR(64) NULL,
            "PassportNumber" TEXT NOT NULL,
            "PassportIssuingCountry" VARCHAR(100) NOT NULL,
            "PassportValidity" VARCHAR(64) NULL,
            "VisaNumber" TEXT NOT NULL,
            "VisaType" VARCHAR(60) NOT NULL DEFAULT 'Tourist',
            "VisaValidity" VARCHAR(64) NULL,
            "IndianAddress" TEXT NOT NULL DEFAULT '',
            "IndianContact" VARCHAR(60) NOT NULL DEFAULT '',
            "Email" VARCHAR(200) NULL,
            "ArrivalFrom" VARCHAR(160) NOT NULL DEFAULT '',
            "PreviousPlaceOfStay" TEXT NULL,
            "PurposeOfVisit" VARCHAR(120) NOT NULL DEFAULT 'Tourism',
            "ArrivalDateTime" VARCHAR(64) NOT NULL,
            "DepartureDateTime" VARCHAR(64) NULL,
            "SupportingDocumentRefs" TEXT NULL,
            "CreatedAt" VARCHAR(64) NOT NULL,
            "UpdatedAt" VARCHAR(64) NOT NULL,
            "SyncedAtUtc" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            UNIQUE ("SourceDeviceId", "LocalId")
        );

        CREATE TABLE IF NOT EXISTS "ForeignGuestReportingTasks" (
            "Id" BIGSERIAL PRIMARY KEY,
            "LocalId" BIGINT NOT NULL,
            "SourceDeviceId" VARCHAR(64) NOT NULL DEFAULT 'POS-MAIN-01',
            "PropertyId" INTEGER NOT NULL DEFAULT 1,
            "BranchId" INTEGER NOT NULL DEFAULT 1,
            "ForeignGuestDetailId" BIGINT NOT NULL,
            "BookingId" BIGINT NULL,
            "FormType" VARCHAR(60) NOT NULL DEFAULT 'Form III',
            "DueAtUtc" VARCHAR(64) NOT NULL,
            "Status" VARCHAR(40) NOT NULL DEFAULT 'Pending',
            "ValidationErrors" TEXT NULL,
            "PreparedPayloadJson" TEXT NULL,
            "CreatedAt" VARCHAR(64) NOT NULL,
            "UpdatedAt" VARCHAR(64) NOT NULL,
            "SyncedAtUtc" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            UNIQUE ("SourceDeviceId", "LocalId")
        );

        CREATE TABLE IF NOT EXISTS "ForeignGuestSubmissions" (
            "Id" BIGSERIAL PRIMARY KEY,
            "LocalId" BIGINT NOT NULL,
            "SourceDeviceId" VARCHAR(64) NOT NULL DEFAULT 'POS-MAIN-01',
            "ReportingTaskId" BIGINT NOT NULL,
            "PropertyId" INTEGER NOT NULL DEFAULT 1,
            "SubmissionMode" VARCHAR(80) NOT NULL DEFAULT 'PortalAssistedManual',
            "SubmittedAtUtc" VARCHAR(64) NOT NULL,
            "SubmittedBy" VARCHAR(120) NOT NULL,
            "AcknowledgementNumber" VARCHAR(120) NOT NULL,
            "PortalReference" VARCHAR(160) NULL,
            "Remarks" TEXT NULL,
            "CreatedAt" VARCHAR(64) NOT NULL,
            "SyncedAtUtc" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            UNIQUE ("SourceDeviceId", "LocalId")
        );

        CREATE TABLE IF NOT EXISTS "GuestConsentRecords" (
            "Id" BIGSERIAL PRIMARY KEY,
            "LocalId" BIGINT NOT NULL,
            "SourceDeviceId" VARCHAR(64) NOT NULL DEFAULT 'POS-MAIN-01',
            "PropertyId" INTEGER NOT NULL DEFAULT 1,
            "BookingId" BIGINT NULL,
            "GuestName" VARCHAR(180) NOT NULL,
            "NoticeVersion" VARCHAR(40) NOT NULL DEFAULT '2026.1',
            "PurposeCode" VARCHAR(80) NOT NULL DEFAULT 'CHECKIN_KYC',
            "IsGranted" BOOLEAN NOT NULL DEFAULT TRUE,
            "ConsentedAt" VARCHAR(64) NOT NULL,
            "WithdrawnAt" VARCHAR(64) NULL,
            "SyncedAtUtc" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            UNIQUE ("SourceDeviceId", "LocalId")
        );

        CREATE TABLE IF NOT EXISTS "SyncCheckpoints" (
            "Id" BIGSERIAL PRIMARY KEY,
            "SourceDeviceId" VARCHAR(64) NOT NULL,
            "EntityName" VARCHAR(80) NOT NULL,
            "LastLocalId" BIGINT NOT NULL DEFAULT 0,
            "RowsSynced" INTEGER NOT NULL DEFAULT 0,
            "LastSyncedAtUtc" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            UNIQUE ("SourceDeviceId", "EntityName")
        );

        CREATE TABLE IF NOT EXISTS "SyncAuditLogs" (
            "Id" BIGSERIAL PRIMARY KEY,
            "SourceDeviceId" VARCHAR(64) NOT NULL,
            "EntityName" VARCHAR(80) NOT NULL,
            "RowsProcessed" INTEGER NOT NULL DEFAULT 0,
            "Status" VARCHAR(30) NOT NULL,
            "Message" TEXT NULL,
            "CreatedAtUtc" TIMESTAMPTZ NOT NULL DEFAULT NOW()
        );
        """;

    public static async Task EnsureHotelSyncSchemaAsync(DbContext db, bool useSqlite)
    {
        if (useSqlite) return;
        await db.Database.ExecuteSqlRawAsync(PostgresSchemaSql);
    }

    public static void MapHotelSyncEndpoints(this WebApplication app, bool useSqlite)
    {
        app.MapGet("/api/hotel/summary", async (PosDbContext db) =>
        {
            if (useSqlite)
                return Results.Ok(new { provider = "SQLite", hotelSyncEnabled = false, message = "Set DATABASE_URL or DatabaseProvider=Postgres to enable hotel sync." });

            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT 'HotelRooms', COUNT(*) FROM "HotelRooms"
                UNION ALL SELECT 'HotelBookings', COUNT(*) FROM "HotelBookings"
                UNION ALL SELECT 'HotelRoomCharges', COUNT(*) FROM "HotelRoomCharges"
                UNION ALL SELECT 'HotelHousekeepingTasks', COUNT(*) FROM "HotelHousekeepingTasks"
                UNION ALL SELECT 'ForeignGuestDetails', COUNT(*) FROM "ForeignGuestDetails"
                UNION ALL SELECT 'SyncCheckpoints', COUNT(*) FROM "SyncCheckpoints"
                """;
            var counts = new Dictionary<string, long>();
            await using var rdr = await cmd.ExecuteReaderAsync();
            while (await rdr.ReadAsync())
                counts[rdr.GetString(0)] = rdr.GetInt64(1);

            return Results.Ok(new { provider = "PostgreSQL", hotelSyncEnabled = true, counts });
        });

        app.MapGet("/api/hotel/rooms", async (PosDbContext db) =>
        {
            if (useSqlite) return Results.BadRequest(new { error = "PostgreSQL required for hotel sync." });

            var list = new List<object>();
            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT "LocalId", "SourceDeviceId", "RoomNumber", "Floor", "RoomType", "TariffPerNight", "MaxGuests", "Status", "Amenities", "CurrentBookingId", "Notes", "UpdatedAt", "SyncedAtUtc"
                FROM "HotelRooms" ORDER BY "RoomNumber"
                """;
            await using var rdr = await cmd.ExecuteReaderAsync();
            while (await rdr.ReadAsync())
            {
                list.Add(new
                {
                    localId = rdr.GetInt64(0),
                    sourceDeviceId = rdr.GetString(1),
                    roomNumber = rdr.GetString(2),
                    floor = rdr.GetString(3),
                    roomType = rdr.GetString(4),
                    tariffPerNight = rdr.GetDecimal(5),
                    maxGuests = rdr.GetInt32(6),
                    status = rdr.GetString(7),
                    amenities = rdr.GetString(8),
                    currentBookingId = rdr.IsDBNull(9) ? (long?)null : rdr.GetInt64(9),
                    notes = rdr.IsDBNull(10) ? null : rdr.GetString(10),
                    updatedAt = rdr.GetString(11),
                    syncedAtUtc = rdr.GetDateTime(12)
                });
            }
            return Results.Ok(new { success = true, rooms = list });
        });

        app.MapGet("/api/hotel/bookings", async (PosDbContext db) =>
        {
            if (useSqlite) return Results.BadRequest(new { error = "PostgreSQL required for hotel sync." });

            var list = new List<object>();
            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT "LocalId", "SourceDeviceId", "BookingNumber", "RoomNumber", "RoomType", "GuestName", "GuestPhone", "CheckInDate", "ExpectedCheckOutDate", "GrandTotal", "PaidAmount", "BalanceDue", "BookingStatus", "PaymentStatus", "SyncedAtUtc"
                FROM "HotelBookings" ORDER BY "Id" DESC LIMIT 100
                """;
            await using var rdr = await cmd.ExecuteReaderAsync();
            while (await rdr.ReadAsync())
            {
                list.Add(new
                {
                    localId = rdr.GetInt64(0),
                    sourceDeviceId = rdr.GetString(1),
                    bookingNumber = rdr.GetString(2),
                    roomNumber = rdr.GetString(3),
                    roomType = rdr.GetString(4),
                    guestName = rdr.GetString(5),
                    guestPhone = rdr.GetString(6),
                    checkInDate = rdr.GetString(7),
                    expectedCheckOutDate = rdr.GetString(8),
                    grandTotal = rdr.GetDecimal(9),
                    paidAmount = rdr.GetDecimal(10),
                    balanceDue = rdr.GetDecimal(11),
                    bookingStatus = rdr.GetString(12),
                    paymentStatus = rdr.GetString(13),
                    syncedAtUtc = rdr.GetDateTime(14)
                });
            }
            return Results.Ok(new { success = true, bookings = list });
        });

        app.MapPost("/api/sync/hotel/rooms", async (List<HotelRoomSyncDto> items, PosDbContext db) =>
        {
            if (useSqlite) return Results.BadRequest(new { error = "PostgreSQL required for hotel sync." });
            if (items.Count == 0) return Results.Ok(new { success = true, synced = 0 });

            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync();
            await using var tx = await conn.BeginTransactionAsync();

            long maxId = 0;
            string deviceId = string.IsNullOrWhiteSpace(items[0].SourceDeviceId) ? "POS-MAIN-01" : items[0].SourceDeviceId;
            foreach (var r in items)
            {
                maxId = Math.Max(maxId, r.LocalId);
                await using var cmd = new NpgsqlCommand("""
                    INSERT INTO "HotelRooms" ("LocalId","SourceDeviceId","RoomNumber","Floor","RoomType","TariffPerNight","MaxGuests","Status","Amenities","CurrentBookingId","Notes","UpdatedAt","SyncedAtUtc")
                    VALUES (@lid,@dev,@num,@flr,@typ,@tar,@max,@st,@am,@bid,@notes,@upd,NOW())
                    ON CONFLICT ("SourceDeviceId","LocalId") DO UPDATE SET
                        "RoomNumber"=EXCLUDED."RoomNumber","Floor"=EXCLUDED."Floor","RoomType"=EXCLUDED."RoomType",
                        "TariffPerNight"=EXCLUDED."TariffPerNight","MaxGuests"=EXCLUDED."MaxGuests","Status"=EXCLUDED."Status",
                        "Amenities"=EXCLUDED."Amenities","CurrentBookingId"=EXCLUDED."CurrentBookingId",
                        "Notes"=EXCLUDED."Notes","UpdatedAt"=EXCLUDED."UpdatedAt","SyncedAtUtc"=NOW();
                    """, conn, tx);
                cmd.Parameters.AddWithValue("lid", r.LocalId);
                cmd.Parameters.AddWithValue("dev", string.IsNullOrWhiteSpace(r.SourceDeviceId) ? deviceId : r.SourceDeviceId);
                cmd.Parameters.AddWithValue("num", r.RoomNumber);
                cmd.Parameters.AddWithValue("flr", r.Floor);
                cmd.Parameters.AddWithValue("typ", r.RoomType);
                cmd.Parameters.AddWithValue("tar", r.TariffPerNight);
                cmd.Parameters.AddWithValue("max", r.MaxGuests);
                cmd.Parameters.AddWithValue("st", r.Status);
                cmd.Parameters.AddWithValue("am", r.Amenities);
                cmd.Parameters.AddWithValue("bid", (object?)r.CurrentBookingId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("notes", (object?)r.Notes ?? DBNull.Value);
                cmd.Parameters.AddWithValue("upd", r.UpdatedAt);
                await cmd.ExecuteNonQueryAsync();
            }

            await RecordSyncAsync(conn, tx, deviceId, "HotelRooms", maxId, items.Count);
            await tx.CommitAsync();
            return Results.Ok(new { success = true, synced = items.Count });
        });

        app.MapPost("/api/sync/hotel/bookings", async (List<HotelBookingSyncDto> items, PosDbContext db) =>
        {
            if (useSqlite) return Results.BadRequest(new { error = "PostgreSQL required for hotel sync." });
            if (items.Count == 0) return Results.Ok(new { success = true, synced = 0 });

            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync();
            await using var tx = await conn.BeginTransactionAsync();

            long maxId = 0;
            string deviceId = string.IsNullOrWhiteSpace(items[0].SourceDeviceId) ? "POS-MAIN-01" : items[0].SourceDeviceId;
            foreach (var b in items)
            {
                maxId = Math.Max(maxId, b.LocalId);
                await using var cmd = new NpgsqlCommand("""
                    INSERT INTO "HotelBookings" ("LocalId","SourceDeviceId","BookingNumber","RoomId","RoomNumber","RoomType","GuestName","GuestPhone","GuestEmail","IdProofType","IdProofNumber","GuestAddress","AdultsCount","ChildrenCount","CompanyName","GuestGstin","CheckInDate","ExpectedCheckOutDate","ActualCheckOutDate","Nights","TariffPerNight","RoomChargesTotal","RestaurantChargesTotal","ExtraChargesTotal","DiscountAmount","TaxRate","TaxAmount","GrandTotal","AdvancePaid","PaidAmount","BalanceDue","BookingStatus","PaymentStatus","PaymentMethod","Notes","CreatedAt","SyncedAtUtc")
                    VALUES (@lid,@dev,@bnum,@rid,@rnum,@rtyp,@gname,@gph,@gem,@idtype,@idnum,@gaddr,@ad,@ch,@comp,@gst,@cin,@ecout,@acout,@nights,@tar,@rtot,@resttot,@exttot,@disc,@trate,@tax,@gtot,@adv,@paid,@bal,@bst,@pst,@pm,@notes,@cat,NOW())
                    ON CONFLICT ("SourceDeviceId","LocalId") DO UPDATE SET
                        "BookingNumber"=EXCLUDED."BookingNumber","RoomId"=EXCLUDED."RoomId","RoomNumber"=EXCLUDED."RoomNumber",
                        "RoomType"=EXCLUDED."RoomType","GuestName"=EXCLUDED."GuestName","GuestPhone"=EXCLUDED."GuestPhone",
                        "GuestEmail"=EXCLUDED."GuestEmail","ActualCheckOutDate"=EXCLUDED."ActualCheckOutDate","Nights"=EXCLUDED."Nights",
                        "RoomChargesTotal"=EXCLUDED."RoomChargesTotal","RestaurantChargesTotal"=EXCLUDED."RestaurantChargesTotal",
                        "ExtraChargesTotal"=EXCLUDED."ExtraChargesTotal","DiscountAmount"=EXCLUDED."DiscountAmount",
                        "TaxAmount"=EXCLUDED."TaxAmount","GrandTotal"=EXCLUDED."GrandTotal","PaidAmount"=EXCLUDED."PaidAmount",
                        "BalanceDue"=EXCLUDED."BalanceDue","BookingStatus"=EXCLUDED."BookingStatus","PaymentStatus"=EXCLUDED."PaymentStatus",
                        "PaymentMethod"=EXCLUDED."PaymentMethod","Notes"=EXCLUDED."Notes","SyncedAtUtc"=NOW();
                    """, conn, tx);
                cmd.Parameters.AddWithValue("lid", b.LocalId);
                cmd.Parameters.AddWithValue("dev", string.IsNullOrWhiteSpace(b.SourceDeviceId) ? deviceId : b.SourceDeviceId);
                cmd.Parameters.AddWithValue("bnum", b.BookingNumber);
                cmd.Parameters.AddWithValue("rid", b.RoomId);
                cmd.Parameters.AddWithValue("rnum", b.RoomNumber);
                cmd.Parameters.AddWithValue("rtyp", b.RoomType);
                cmd.Parameters.AddWithValue("gname", b.GuestName);
                cmd.Parameters.AddWithValue("gph", b.GuestPhone);
                cmd.Parameters.AddWithValue("gem", (object?)b.GuestEmail ?? DBNull.Value);
                cmd.Parameters.AddWithValue("idtype", b.IdProofType);
                cmd.Parameters.AddWithValue("idnum", (object?)b.IdProofNumber ?? DBNull.Value);
                cmd.Parameters.AddWithValue("gaddr", (object?)b.GuestAddress ?? DBNull.Value);
                cmd.Parameters.AddWithValue("ad", b.AdultsCount);
                cmd.Parameters.AddWithValue("ch", b.ChildrenCount);
                cmd.Parameters.AddWithValue("comp", (object?)b.CompanyName ?? DBNull.Value);
                cmd.Parameters.AddWithValue("gst", (object?)b.GuestGstin ?? DBNull.Value);
                cmd.Parameters.AddWithValue("cin", b.CheckInDate);
                cmd.Parameters.AddWithValue("ecout", b.ExpectedCheckOutDate);
                cmd.Parameters.AddWithValue("acout", (object?)b.ActualCheckOutDate ?? DBNull.Value);
                cmd.Parameters.AddWithValue("nights", b.Nights);
                cmd.Parameters.AddWithValue("tar", b.TariffPerNight);
                cmd.Parameters.AddWithValue("rtot", b.RoomChargesTotal);
                cmd.Parameters.AddWithValue("resttot", b.RestaurantChargesTotal);
                cmd.Parameters.AddWithValue("exttot", b.ExtraChargesTotal);
                cmd.Parameters.AddWithValue("disc", b.DiscountAmount);
                cmd.Parameters.AddWithValue("trate", b.TaxRate);
                cmd.Parameters.AddWithValue("tax", b.TaxAmount);
                cmd.Parameters.AddWithValue("gtot", b.GrandTotal);
                cmd.Parameters.AddWithValue("adv", b.AdvancePaid);
                cmd.Parameters.AddWithValue("paid", b.PaidAmount);
                cmd.Parameters.AddWithValue("bal", b.BalanceDue);
                cmd.Parameters.AddWithValue("bst", b.BookingStatus);
                cmd.Parameters.AddWithValue("pst", b.PaymentStatus);
                cmd.Parameters.AddWithValue("pm", b.PaymentMethod);
                cmd.Parameters.AddWithValue("notes", (object?)b.Notes ?? DBNull.Value);
                cmd.Parameters.AddWithValue("cat", b.CreatedAt);
                await cmd.ExecuteNonQueryAsync();
            }

            await RecordSyncAsync(conn, tx, deviceId, "HotelBookings", maxId, items.Count);
            await tx.CommitAsync();
            return Results.Ok(new { success = true, synced = items.Count });
        });
    }

    private static async Task RecordSyncAsync(NpgsqlConnection conn, NpgsqlTransaction tx, string deviceId, string entity, long maxId, int count)
    {
        await using var cp = new NpgsqlCommand("""
            INSERT INTO "SyncCheckpoints" ("SourceDeviceId","EntityName","LastLocalId","RowsSynced","LastSyncedAtUtc")
            VALUES (@dev,@ent,@lid,@cnt,NOW())
            ON CONFLICT ("SourceDeviceId","EntityName") DO UPDATE SET
                "LastLocalId"=GREATEST("SyncCheckpoints"."LastLocalId",EXCLUDED."LastLocalId"),
                "RowsSynced"=EXCLUDED."RowsSynced","LastSyncedAtUtc"=NOW();
            """, conn, tx);
        cp.Parameters.AddWithValue("dev", deviceId);
        cp.Parameters.AddWithValue("ent", entity);
        cp.Parameters.AddWithValue("lid", maxId);
        cp.Parameters.AddWithValue("cnt", count);
        await cp.ExecuteNonQueryAsync();

        await using var log = new NpgsqlCommand("""
            INSERT INTO "SyncAuditLogs" ("SourceDeviceId","EntityName","RowsProcessed","Status","Message")
            VALUES (@dev,@ent,@cnt,'Success','API batch sync');
            """, conn, tx);
        log.Parameters.AddWithValue("dev", deviceId);
        log.Parameters.AddWithValue("ent", entity);
        log.Parameters.AddWithValue("cnt", count);
        await log.ExecuteNonQueryAsync();
    }
}
