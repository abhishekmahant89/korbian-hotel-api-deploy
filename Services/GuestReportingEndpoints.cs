using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MyApi.Services;

public static class GuestReportingPoliceStatuses
{
    public const string Pending = "Pending";
    public const string ReadyForSubmission = "ReadyForSubmission";
    public const string Submitted = "Submitted";
    public const string Acknowledged = "Acknowledged";
    public const string Failed = "Failed";
    public const string NotRequired = "NotRequired";

    public static readonly HashSet<string> Valid = new(StringComparer.OrdinalIgnoreCase)
    {
        Pending, ReadyForSubmission, Submitted, Acknowledged, Failed, NotRequired
    };
}

public record GuestDashboardDto(
    int TotalGuestsToday,
    int CurrentlyCheckedInGuests,
    int TodaysCheckIns,
    int TodaysCheckOuts,
    int ExpectedCheckOuts,
    int DomesticGuests,
    int ForeignGuests,
    int PoliceReportingPending,
    int PoliceReportingSubmitted,
    int PoliceReportingAcknowledged,
    string Provider,
    DateTime GeneratedAtUtc);

public record GuestRegisterRowDto(
    long GuestStayId,
    string BookingNumber,
    string RoomNumber,
    string GuestName,
    string GuestIdType,
    string MaskedIdNumber,
    string MobileNumber,
    string Address,
    string Nationality,
    string GuestType,
    string CheckInDateTime,
    string CheckOutDateTime,
    string GuestStatus,
    int BranchId,
    string PoliceReportingStatus);

public record PagedResultDto<T>(
    int Page,
    int PageSize,
    int TotalCount,
    List<T> Items);

public record CreatePoliceSubmissionRequest(
    long GuestStayId,
    int BranchId,
    string? IdempotencyKey,
    string? AcknowledgementNumber,
    string? PortalReference,
    string? Remarks,
    DateTime? SubmittedAtUtc,
    bool ConfirmManualPortalSubmitted);

public record AcknowledgePoliceRequest(
    string AcknowledgementNumber,
    string? PortalReference,
    string? Remarks);

public record FailPoliceRequest(
    string FailureReason,
    string? Remarks);

public record ForeignGuestSummaryDto(
    long Id,
    long? GuestStayId,
    string GuestFullName,
    string Nationality,
    string PassportMasked,
    string? PassportValidity,
    string VisaMasked,
    string VisaType,
    string ArrivalFrom,
    string? PreviousPlaceOfStay,
    string PurposeOfVisit,
    string ArrivalDateTime,
    string? DepartureDateTime,
    string? NextDestination,
    string FormIIIStatus,
    string? ArrivalDeadlineUtc,
    string? DepartureDeadlineUtc,
    string? AcknowledgementNumber);

public static class GuestReportingEndpoints
{
    private const string SchemaSql = """
        CREATE SCHEMA IF NOT EXISTS guest_reporting;

        CREATE TABLE IF NOT EXISTS guest_reporting.police_submissions (
            "Id" BIGSERIAL PRIMARY KEY,
            "TenantId" INTEGER NOT NULL DEFAULT 1,
            "BranchId" INTEGER NOT NULL DEFAULT 1,
            "GuestStayId" BIGINT NOT NULL,
            "BookingNumber" VARCHAR(80) NOT NULL,
            "RoomNumber" VARCHAR(40) NOT NULL,
            "GuestName" VARCHAR(160) NOT NULL,
            "GuestIdType" VARCHAR(60) NOT NULL DEFAULT 'Aadhaar',
            "MaskedIdNumber" VARCHAR(80) NOT NULL DEFAULT '',
            "IdempotencyKey" VARCHAR(160) NOT NULL,
            "ReportingMode" VARCHAR(40) NOT NULL DEFAULT 'ManualPortal',
            "Status" VARCHAR(32) NOT NULL DEFAULT 'Pending',
            "SubmittedAtUtc" TIMESTAMPTZ NULL,
            "AcknowledgedAtUtc" TIMESTAMPTZ NULL,
            "AcknowledgementNumber" VARCHAR(120) NULL,
            "PortalReference" VARCHAR(160) NULL,
            "SubmittedByStaffId" VARCHAR(100) NULL,
            "Remarks" TEXT NULL,
            "FailureReason" TEXT NULL,
            "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            "CreatedBy" VARCHAR(100) NOT NULL DEFAULT 'System',
            "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            "UpdatedBy" VARCHAR(100) NOT NULL DEFAULT 'System',
            CONSTRAINT "CK_PoliceSub_Status" CHECK ("Status" IN ('Pending','ReadyForSubmission','Submitted','Acknowledged','Failed','NotRequired')),
            CONSTRAINT "UQ_PoliceSub_Tenant_Idem" UNIQUE ("TenantId", "IdempotencyKey"),
            CONSTRAINT "UQ_PoliceSub_Tenant_Stay" UNIQUE ("TenantId", "GuestStayId")
        );

        CREATE INDEX IF NOT EXISTS "IX_PoliceSub_Tenant_Status" ON guest_reporting.police_submissions ("TenantId", "BranchId", "Status");

        CREATE TABLE IF NOT EXISTS guest_reporting.police_submission_attempts (
            "Id" BIGSERIAL PRIMARY KEY,
            "TenantId" INTEGER NOT NULL DEFAULT 1,
            "SubmissionId" BIGINT NOT NULL REFERENCES guest_reporting.police_submissions("Id") ON DELETE CASCADE,
            "AttemptNumber" INTEGER NOT NULL DEFAULT 1,
            "Status" VARCHAR(32) NOT NULL,
            "AcknowledgementNumber" VARCHAR(120) NULL,
            "PortalReference" VARCHAR(160) NULL,
            "PerformedByStaffId" VARCHAR(100) NOT NULL,
            "Remarks" TEXT NULL,
            "AttemptedAtUtc" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            "CreatedBy" VARCHAR(100) NOT NULL DEFAULT 'System',
            "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            "UpdatedBy" VARCHAR(100) NOT NULL DEFAULT 'System'
        );

        CREATE TABLE IF NOT EXISTS guest_reporting.foreign_guest_reporting (
            "Id" BIGSERIAL PRIMARY KEY,
            "TenantId" INTEGER NOT NULL DEFAULT 1,
            "BranchId" INTEGER NOT NULL DEFAULT 1,
            "ForeignGuestDetailId" BIGINT NOT NULL,
            "GuestStayId" BIGINT NULL,
            "FormIIIStatus" VARCHAR(32) NOT NULL DEFAULT 'Pending',
            "ArrivalDeadlineUtc" TIMESTAMPTZ NULL,
            "DepartureDeadlineUtc" TIMESTAMPTZ NULL,
            "NextDestination" TEXT NULL,
            "AcknowledgementNumber" VARCHAR(120) NULL,
            "SubmittedAtUtc" TIMESTAMPTZ NULL,
            "SubmittedByStaffId" VARCHAR(100) NULL,
            "Remarks" TEXT NULL,
            "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            "CreatedBy" VARCHAR(100) NOT NULL DEFAULT 'System',
            "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            "UpdatedBy" VARCHAR(100) NOT NULL DEFAULT 'System',
            CONSTRAINT "UQ_ForeignRep_Tenant_Guest" UNIQUE ("TenantId", "ForeignGuestDetailId")
        );

        CREATE TABLE IF NOT EXISTS guest_reporting.guest_reporting_audit (
            "Id" BIGSERIAL PRIMARY KEY,
            "TenantId" INTEGER NOT NULL DEFAULT 1,
            "BranchId" INTEGER NOT NULL DEFAULT 1,
            "EntityType" VARCHAR(60) NOT NULL,
            "EntityId" VARCHAR(80) NOT NULL,
            "Action" VARCHAR(60) NOT NULL,
            "OldStatus" VARCHAR(40) NULL,
            "NewStatus" VARCHAR(40) NULL,
            "MaskedSummary" TEXT NULL,
            "PerformedBy" VARCHAR(100) NOT NULL,
            "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            "CreatedBy" VARCHAR(100) NOT NULL DEFAULT 'System',
            "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            "UpdatedBy" VARCHAR(100) NOT NULL DEFAULT 'System'
        );
        """;

    public static string MaskValue(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var s = raw.Trim();
        if (s.StartsWith("DPAPI:", StringComparison.Ordinal)) return "****(Protected)";
        if (s.Length <= 4) return new string('*', s.Length);
        return new string('*', s.Length - 4) + s[^4..];
    }

    private static (int TenantId, string StaffId, string Role) ResolveCaller(HttpContext ctx)
    {
        // Derive TenantId from authenticated claim first; fallback to header/default 1 for single-property setup
        var tenantClaim = ctx.User.FindFirstValue("tenant_id") ?? ctx.Request.Headers["X-Tenant-Id"].FirstOrDefault();
        int tenantId = int.TryParse(tenantClaim, out var t) && t > 0 ? t : 1;

        var staffId = ctx.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? ctx.User.FindFirstValue("sub")
            ?? ctx.Request.Headers["X-Staff-Id"].FirstOrDefault()
            ?? "Manager";

        var role = ctx.User.FindFirstValue(ClaimTypes.Role)
            ?? ctx.Request.Headers["X-User-Role"].FirstOrDefault()
            ?? "Manager";

        return (tenantId, staffId, role);
    }

    public static async Task EnsureGuestReportingSchemaAsync(DbContext db, bool useSqlite)
    {
        if (useSqlite) return;
        await db.Database.ExecuteSqlRawAsync(SchemaSql);
    }

    public static void MapGuestReportingEndpoints(this WebApplication app, bool useSqlite)
    {
        var group = app.MapGroup("/api/guest-reports");

        // 1. Dashboard KPIs
        group.MapGet("/dashboard", async (HttpContext ctx, PosDbContext db, CancellationToken ct) =>
        {
            if (useSqlite) return Results.BadRequest(new { error = "PostgreSQL required for guest reporting API." });
            var (tenantId, _, _) = ResolveCaller(ctx);
            var todayStr = DateTime.UtcNow.Date.ToString("yyyy-MM-dd");

            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);

            var bookings = await LoadBookingsAsync(conn, ct);
            var foreign = await LoadForeignGuestsAsync(conn, tenantId, ct);
            var police = await LoadPoliceSubmissionsMapAsync(conn, tenantId, ct);

            var foreignStayIds = foreign.Where(f => f.GuestStayId.HasValue).Select(f => f.GuestStayId!.Value).ToHashSet();
            int checkedIn = bookings.Count(b => b.BookingStatus.Equals("CheckedIn", StringComparison.OrdinalIgnoreCase));
            int todaysCheckIns = bookings.Count(b => b.CheckInDate.StartsWith(todayStr, StringComparison.Ordinal));
            int todaysCheckOuts = bookings.Count(b => !string.IsNullOrEmpty(b.ActualCheckOutDate) && b.ActualCheckOutDate.StartsWith(todayStr, StringComparison.Ordinal));
            int expectedCheckOuts = bookings.Count(b => b.BookingStatus.Equals("CheckedIn", StringComparison.OrdinalIgnoreCase) && b.ExpectedCheckOutDate.StartsWith(todayStr, StringComparison.Ordinal));
            int foreignCount = foreign.Count;
            int domesticCount = bookings.Count(b => !foreignStayIds.Contains(b.GuestStayId));

            int polPending = bookings.Count(b => !foreignStayIds.Contains(b.GuestStayId) && (!police.TryGetValue(b.GuestStayId, out var p) || p is "Pending" or "ReadyForSubmission" or "Failed"));
            int polSubmitted = police.Values.Count(v => v == "Submitted");
            int polAck = police.Values.Count(v => v == "Acknowledged");

            return Results.Ok(new GuestDashboardDto(
                TotalGuestsToday: checkedIn + todaysCheckOuts,
                CurrentlyCheckedInGuests: checkedIn,
                TodaysCheckIns: todaysCheckIns,
                TodaysCheckOuts: todaysCheckOuts,
                ExpectedCheckOuts: expectedCheckOuts,
                DomesticGuests: domesticCount,
                ForeignGuests: foreignCount,
                PoliceReportingPending: polPending,
                PoliceReportingSubmitted: polSubmitted,
                PoliceReportingAcknowledged: polAck,
                Provider: "PostgreSQL",
                GeneratedAtUtc: DateTime.UtcNow));
        });

        // 2. Guest Register (filtered + paginated + masked IDs)
        group.MapGet("/register", async (
            HttpContext ctx, PosDbContext db,
            string? fromDate, string? toDate, string? guestName,
            string? roomNumber, string? bookingNumber, string? guestType,
            string? status, int? branchId, int page = 1, int pageSize = 50,
            CancellationToken ct = default) =>
        {
            if (useSqlite) return Results.BadRequest(new { error = "PostgreSQL required." });
            var (tenantId, _, _) = ResolveCaller(ctx);
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 200);

            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);

            var bookings = await LoadBookingsAsync(conn, ct);
            var foreign = await LoadForeignGuestsAsync(conn, tenantId, ct);
            var police = await LoadPoliceSubmissionsMapAsync(conn, tenantId, ct);
            var foreignByStay = foreign.Where(f => f.GuestStayId.HasValue).GroupBy(f => f.GuestStayId!.Value).ToDictionary(g => g.Key, g => g.First());

            var rows = bookings.Select(b =>
            {
                bool isForeign = foreignByStay.TryGetValue(b.GuestStayId, out var fg);
                return new GuestRegisterRowDto(
                    GuestStayId: b.GuestStayId,
                    BookingNumber: b.BookingNumber,
                    RoomNumber: b.RoomNumber,
                    GuestName: b.GuestName,
                    GuestIdType: isForeign ? "Passport" : b.IdProofType,
                    MaskedIdNumber: isForeign ? fg!.PassportMasked : MaskValue(b.IdProofNumber),
                    MobileNumber: b.GuestPhone,
                    Address: b.GuestAddress ?? "",
                    Nationality: isForeign ? fg!.Nationality : "India",
                    GuestType: isForeign ? "Foreign" : "Domestic",
                    CheckInDateTime: b.CheckInDate,
                    CheckOutDateTime: b.ActualCheckOutDate ?? b.ExpectedCheckOutDate,
                    GuestStatus: b.BookingStatus,
                    BranchId: 1,
                    PoliceReportingStatus: isForeign ? fg!.FormIIIStatus : (police.GetValueOrDefault(b.GuestStayId, "Pending")));
            }).AsEnumerable();

            if (!string.IsNullOrWhiteSpace(guestName)) rows = rows.Where(r => r.GuestName.Contains(guestName, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(roomNumber)) rows = rows.Where(r => r.RoomNumber.Contains(roomNumber, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(bookingNumber)) rows = rows.Where(r => r.BookingNumber.Contains(bookingNumber, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(guestType) && !guestType.Equals("All", StringComparison.OrdinalIgnoreCase)) rows = rows.Where(r => r.GuestType.Equals(guestType, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(status) && !status.Equals("All", StringComparison.OrdinalIgnoreCase)) rows = rows.Where(r => r.GuestStatus.Equals(status, StringComparison.OrdinalIgnoreCase));
            if (branchId.HasValue) rows = rows.Where(r => r.BranchId == branchId.Value);
            if (DateTime.TryParse(fromDate, out var fd)) rows = rows.Where(r => DateTime.TryParse(r.CheckInDateTime, out var d) && d.Date >= fd.Date);
            if (DateTime.TryParse(toDate, out var td)) rows = rows.Where(r => DateTime.TryParse(r.CheckInDateTime, out var d) && d.Date <= td.Date);

            var all = rows.OrderByDescending(r => r.GuestStayId).ToList();
            var paged = all.Skip((page - 1) * pageSize).Take(pageSize).ToList();
            return Results.Ok(new PagedResultDto<GuestRegisterRowDto>(page, pageSize, all.Count, paged));
        });

        // 3. Check-In Report
        group.MapGet("/check-ins", async (HttpContext ctx, PosDbContext db, string? fromDate, string? toDate, string? groupBy, CancellationToken ct) =>
        {
            if (useSqlite) return Results.BadRequest(new { error = "PostgreSQL required." });
            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);
            var bookings = await LoadBookingsAsync(conn, ct);

            IEnumerable<BookingRow> q = bookings;
            if (DateTime.TryParse(fromDate, out var fd)) q = q.Where(b => DateTime.TryParse(b.CheckInDate, out var d) && d.Date >= fd.Date);
            if (DateTime.TryParse(toDate, out var td)) q = q.Where(b => DateTime.TryParse(b.CheckInDate, out var d) && d.Date <= td.Date);

            var list = q.OrderByDescending(b => b.CheckInDate).Select(b => new
            {
                b.GuestStayId, b.BookingNumber, b.RoomNumber, b.GuestName, b.GuestPhone,
                b.CheckInDate, b.ExpectedCheckOutDate, b.BookingStatus,
                maskedId = MaskValue(b.IdProofNumber)
            }).ToList();

            return Results.Ok(new { groupBy = groupBy ?? "date", totalCount = list.Count, items = list });
        });

        // 4. Check-Out Report
        group.MapGet("/check-outs", async (HttpContext ctx, PosDbContext db, string? category, CancellationToken ct) =>
        {
            if (useSqlite) return Results.BadRequest(new { error = "PostgreSQL required." });
            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);
            var bookings = await LoadBookingsAsync(conn, ct);
            var today = DateTime.UtcNow.Date;

            IEnumerable<BookingRow> q = bookings;
            switch ((category ?? "all").ToLowerInvariant())
            {
                case "today":
                    q = q.Where(b => DateTime.TryParse(b.ActualCheckOutDate ?? b.ExpectedCheckOutDate, out var d) && d.Date == today);
                    break;
                case "pending":
                    q = q.Where(b => b.BookingStatus.Equals("CheckedIn", StringComparison.OrdinalIgnoreCase));
                    break;
                case "early":
                    q = q.Where(b => !string.IsNullOrEmpty(b.ActualCheckOutDate) && DateTime.TryParse(b.ActualCheckOutDate, out var ad) && DateTime.TryParse(b.ExpectedCheckOutDate, out var ed) && ad.Date < ed.Date);
                    break;
                case "extended":
                    q = q.Where(b => DateTime.TryParse(b.ActualCheckOutDate ?? DateTime.UtcNow.ToString("O"), out var ad) && DateTime.TryParse(b.ExpectedCheckOutDate, out var ed) && ad.Date > ed.Date && !b.BookingStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase));
                    break;
            }

            var list = q.Select(b => new
            {
                b.GuestStayId, b.BookingNumber, b.RoomNumber, b.GuestName, b.CheckInDate,
                b.ExpectedCheckOutDate, b.ActualCheckOutDate, b.BookingStatus
            }).ToList();

            return Results.Ok(new { category = category ?? "all", totalCount = list.Count, items = list });
        });

        // 5. Police Pending (Domestic stays ONLY — separate from Foreign Form III)
        group.MapGet("/police/pending", async (HttpContext ctx, PosDbContext db, CancellationToken ct) =>
        {
            if (useSqlite) return Results.BadRequest(new { error = "PostgreSQL required." });
            var (tenantId, _, _) = ResolveCaller(ctx);
            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);

            var bookings = await LoadBookingsAsync(conn, ct);
            var foreignStayIds = (await LoadForeignGuestsAsync(conn, tenantId, ct))
                .Where(f => f.GuestStayId.HasValue).Select(f => f.GuestStayId!.Value).ToHashSet();
            var police = await LoadPoliceSubmissionsMapAsync(conn, tenantId, ct);

            var pending = bookings
                .Where(b => !foreignStayIds.Contains(b.GuestStayId))
                .Select(b => new
                {
                    b.GuestStayId, b.BookingNumber, b.RoomNumber, b.GuestName, b.GuestPhone,
                    b.IdProofType, maskedId = MaskValue(b.IdProofNumber), b.GuestAddress,
                    b.CheckInDate, b.ExpectedCheckOutDate, b.BookingStatus,
                    status = police.GetValueOrDefault(b.GuestStayId, "Pending")
                })
                .Where(x => x.status is "Pending" or "ReadyForSubmission" or "Failed")
                .ToList();

            return Results.Ok(new { reportingMode = "ManualPortalOnly", totalCount = pending.Count, items = pending });
        });

        // 6. Police Submission History
        group.MapGet("/police/history", async (HttpContext ctx, PosDbContext db, CancellationToken ct) =>
        {
            if (useSqlite) return Results.BadRequest(new { error = "PostgreSQL required." });
            var (tenantId, _, _) = ResolveCaller(ctx);
            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);

            var list = new List<object>();
            await using var cmd = new NpgsqlCommand("""
                SELECT "Id","GuestStayId","BookingNumber","RoomNumber","GuestName","GuestIdType","MaskedIdNumber",
                       "Status","SubmittedAtUtc","AcknowledgedAtUtc","AcknowledgementNumber","PortalReference",
                       "SubmittedByStaffId","Remarks","FailureReason","UpdatedAt"
                FROM guest_reporting.police_submissions
                WHERE "TenantId"=@tid
                ORDER BY "UpdatedAt" DESC LIMIT 200
                """, conn);
            cmd.Parameters.AddWithValue("tid", tenantId);
            await using var rdr = await cmd.ExecuteReaderAsync(ct);
            while (await rdr.ReadAsync(ct))
            {
                list.Add(new
                {
                    id = rdr.GetInt64(0),
                    guestStayId = rdr.GetInt64(1),
                    bookingNumber = rdr.GetString(2),
                    roomNumber = rdr.GetString(3),
                    guestName = rdr.GetString(4),
                    guestIdType = rdr.GetString(5),
                    maskedIdNumber = rdr.GetString(6),
                    status = rdr.GetString(7),
                    submittedAtUtc = rdr.IsDBNull(8) ? (DateTime?)null : rdr.GetDateTime(8),
                    acknowledgedAtUtc = rdr.IsDBNull(9) ? (DateTime?)null : rdr.GetDateTime(9),
                    acknowledgementNumber = rdr.IsDBNull(10) ? null : rdr.GetString(10),
                    portalReference = rdr.IsDBNull(11) ? null : rdr.GetString(11),
                    submittedByStaffId = rdr.IsDBNull(12) ? null : rdr.GetString(12),
                    remarks = rdr.IsDBNull(13) ? null : rdr.GetString(13),
                    failureReason = rdr.IsDBNull(14) ? null : rdr.GetString(14),
                    updatedAt = rdr.GetDateTime(15)
                });
            }
            return Results.Ok(new { totalCount = list.Count, items = list });
        });

        // 7. Create Manual Police Submission (NEVER auto-submits; requires explicit manager confirmation!)
        group.MapPost("/police/submissions", async (HttpContext ctx, CreatePoliceSubmissionRequest req, PosDbContext db, CancellationToken ct) =>
        {
            if (useSqlite) return Results.BadRequest(new { error = "PostgreSQL required." });
            var (tenantId, staffId, role) = ResolveCaller(ctx);
            if (!role.Equals("Master", StringComparison.OrdinalIgnoreCase) && !role.Equals("Manager", StringComparison.OrdinalIgnoreCase) && !role.Equals("Admin", StringComparison.OrdinalIgnoreCase))
                return Results.StatusCode(403);
            if (!req.ConfirmManualPortalSubmitted)
                return Results.BadRequest(new { error = "Manual confirmation required: confirm official portal submission was completed." });

            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);

            var bookings = await LoadBookingsAsync(conn, ct);
            var booking = bookings.FirstOrDefault(b => b.GuestStayId == req.GuestStayId);
            if (booking is null) return Results.NotFound(new { error = "Guest stay not found." });

            var idemKey = string.IsNullOrWhiteSpace(req.IdempotencyKey) ? $"POLICE-{tenantId}-{req.GuestStayId}" : req.IdempotencyKey.Trim();
            var status = string.IsNullOrWhiteSpace(req.AcknowledgementNumber) ? "Submitted" : "Acknowledged";
            var maskedId = MaskValue(booking.IdProofNumber);

            await using var tx = await conn.BeginTransactionAsync(ct);
            await using var cmd = new NpgsqlCommand("""
                INSERT INTO guest_reporting.police_submissions
                    ("TenantId","BranchId","GuestStayId","BookingNumber","RoomNumber","GuestName","GuestIdType","MaskedIdNumber",
                     "IdempotencyKey","ReportingMode","Status","SubmittedAtUtc","AcknowledgedAtUtc","AcknowledgementNumber",
                     "PortalReference","SubmittedByStaffId","Remarks","CreatedBy","UpdatedBy")
                VALUES (@tid,@bid,@sid,@bnum,@rnum,@gname,@idtype,@mid,@idem,'ManualPortal',@st,@subAt,@ackAt,@ack,@pref,@staff,@rem,@staff,@staff)
                ON CONFLICT ("TenantId","GuestStayId") DO NOTHING
                RETURNING "Id";
                """, conn, tx);
            cmd.Parameters.AddWithValue("tid", tenantId);
            cmd.Parameters.AddWithValue("bid", Math.Max(1, req.BranchId));
            cmd.Parameters.AddWithValue("sid", req.GuestStayId);
            cmd.Parameters.AddWithValue("bnum", booking.BookingNumber);
            cmd.Parameters.AddWithValue("rnum", booking.RoomNumber);
            cmd.Parameters.AddWithValue("gname", booking.GuestName);
            cmd.Parameters.AddWithValue("idtype", booking.IdProofType);
            cmd.Parameters.AddWithValue("mid", maskedId);
            cmd.Parameters.AddWithValue("idem", idemKey);
            cmd.Parameters.AddWithValue("st", status);
            cmd.Parameters.AddWithValue("subAt", req.SubmittedAtUtc ?? DateTime.UtcNow);
            cmd.Parameters.AddWithValue("ackAt", status == "Acknowledged" ? (object)DateTime.UtcNow : DBNull.Value);
            cmd.Parameters.AddWithValue("ack", (object?)req.AcknowledgementNumber?.Trim() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("pref", (object?)req.PortalReference?.Trim() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("staff", staffId);
            cmd.Parameters.AddWithValue("rem", (object?)req.Remarks?.Trim() ?? DBNull.Value);

            var inserted = await cmd.ExecuteScalarAsync(ct);
            if (inserted is null)
                return Results.Conflict(new { error = "Duplicate submission prevented: guest stay already has a police reporting record." });

            long subId = Convert.ToInt64(inserted);
            await InsertAttemptAndAuditAsync(conn, tx, tenantId, req.BranchId, subId, 1, status, req.AcknowledgementNumber, req.PortalReference, staffId, req.Remarks, "Created", null, $"Booking={booking.BookingNumber}, MaskedId={maskedId}", ct);
            await tx.CommitAsync(ct);

            return Results.Created($"/api/guest-reports/police/history", new { id = subId, status, bookingNumber = booking.BookingNumber, maskedId });
        });

        // 8. Acknowledge Manual Police Submission
        group.MapPost("/police/submissions/{id:long}/acknowledge", async (long id, AcknowledgePoliceRequest req, HttpContext ctx, PosDbContext db, CancellationToken ct) =>
        {
            if (useSqlite) return Results.BadRequest(new { error = "PostgreSQL required." });
            if (string.IsNullOrWhiteSpace(req.AcknowledgementNumber))
                return Results.BadRequest(new { error = "Actual official acknowledgement/reference number is required." });
            var (tenantId, staffId, _) = ResolveCaller(ctx);

            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            await using var cmd = new NpgsqlCommand("""
                UPDATE guest_reporting.police_submissions
                SET "Status"='Acknowledged',"AcknowledgementNumber"=@ack,"PortalReference"=@pref,
                    "AcknowledgedAtUtc"=NOW(),"Remarks"=COALESCE(@rem,"Remarks"),"UpdatedAt"=NOW(),"UpdatedBy"=@staff
                WHERE "Id"=@id AND "TenantId"=@tid
                RETURNING "BranchId";
                """, conn, tx);
            cmd.Parameters.AddWithValue("ack", req.AcknowledgementNumber.Trim());
            cmd.Parameters.AddWithValue("pref", (object?)req.PortalReference?.Trim() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("rem", (object?)req.Remarks?.Trim() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("staff", staffId);
            cmd.Parameters.AddWithValue("id", id);
            cmd.Parameters.AddWithValue("tid", tenantId);

            var branchObj = await cmd.ExecuteScalarAsync(ct);
            if (branchObj is null) return Results.NotFound(new { error = "Submission not found." });

            await InsertAttemptAndAuditAsync(conn, tx, tenantId, Convert.ToInt32(branchObj), id, 2, "Acknowledged", req.AcknowledgementNumber, req.PortalReference, staffId, req.Remarks, "Acknowledged", "Submitted", $"Ack={req.AcknowledgementNumber.Trim()}", ct);
            await tx.CommitAsync(ct);
            return Results.Ok(new { id, status = "Acknowledged" });
        });

        // 9. Mark Police Submission Failed
        group.MapPost("/police/submissions/{id:long}/fail", async (long id, FailPoliceRequest req, HttpContext ctx, PosDbContext db, CancellationToken ct) =>
        {
            if (useSqlite) return Results.BadRequest(new { error = "PostgreSQL required." });
            if (string.IsNullOrWhiteSpace(req.FailureReason))
                return Results.BadRequest(new { error = "Failure reason is required." });
            var (tenantId, staffId, _) = ResolveCaller(ctx);

            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            await using var cmd = new NpgsqlCommand("""
                UPDATE guest_reporting.police_submissions
                SET "Status"='Failed',"FailureReason"=@fr,"Remarks"=COALESCE(@rem,"Remarks"),"UpdatedAt"=NOW(),"UpdatedBy"=@staff
                WHERE "Id"=@id AND "TenantId"=@tid
                RETURNING "BranchId";
                """, conn, tx);
            cmd.Parameters.AddWithValue("fr", req.FailureReason.Trim());
            cmd.Parameters.AddWithValue("rem", (object?)req.Remarks?.Trim() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("staff", staffId);
            cmd.Parameters.AddWithValue("id", id);
            cmd.Parameters.AddWithValue("tid", tenantId);

            var branchObj = await cmd.ExecuteScalarAsync(ct);
            if (branchObj is null) return Results.NotFound(new { error = "Submission not found." });

            await InsertAttemptAndAuditAsync(conn, tx, tenantId, Convert.ToInt32(branchObj), id, 2, "Failed", null, null, staffId, req.FailureReason, "Failed", "Pending", req.FailureReason, ct);
            await tx.CommitAsync(ct);
            return Results.Ok(new { id, status = "Failed" });
        });

        // 10–12. Foreign Guest Endpoints (Masked passport & visa!)
        group.MapGet("/foreign-guests", async (HttpContext ctx, PosDbContext db, CancellationToken ct) =>
        {
            if (useSqlite) return Results.BadRequest(new { error = "PostgreSQL required." });
            var (tenantId, _, _) = ResolveCaller(ctx);
            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);
            var list = await LoadForeignGuestsAsync(conn, tenantId, ct);
            return Results.Ok(new { totalCount = list.Count, items = list });
        });

        group.MapGet("/foreign-guests/{id:long}", async (long id, HttpContext ctx, PosDbContext db, CancellationToken ct) =>
        {
            if (useSqlite) return Results.BadRequest(new { error = "PostgreSQL required." });
            var (tenantId, _, _) = ResolveCaller(ctx);
            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);
            var item = (await LoadForeignGuestsAsync(conn, tenantId, ct)).FirstOrDefault(x => x.Id == id);
            return item is null ? Results.NotFound(new { error = "Foreign guest not found." }) : Results.Ok(item);
        });

        group.MapGet("/foreign-guests/{id:long}/form-iii-status", async (long id, HttpContext ctx, PosDbContext db, CancellationToken ct) =>
        {
            if (useSqlite) return Results.BadRequest(new { error = "PostgreSQL required." });
            var (tenantId, _, _) = ResolveCaller(ctx);
            await using var conn = new NpgsqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync(ct);
            var item = (await LoadForeignGuestsAsync(conn, tenantId, ct)).FirstOrDefault(x => x.Id == id);
            return item is null
                ? Results.NotFound(new { error = "Foreign guest not found." })
                : Results.Ok(new
                {
                    item.Id,
                    item.GuestFullName,
                    item.FormIIIStatus,
                    item.ArrivalDeadlineUtc,
                    item.DepartureDeadlineUtc,
                    item.AcknowledgementNumber
                });
        });
    }

    private static async Task InsertAttemptAndAuditAsync(
        NpgsqlConnection conn, NpgsqlTransaction tx, int tenantId, int branchId, long subId,
        int attemptNo, string status, string? ack, string? pref, string staffId, string? remarks,
        string action, string? oldStatus, string maskedSummary, CancellationToken ct)
    {
        await using var att = new NpgsqlCommand("""
            INSERT INTO guest_reporting.police_submission_attempts
                ("TenantId","SubmissionId","AttemptNumber","Status","AcknowledgementNumber","PortalReference","PerformedByStaffId","Remarks","CreatedBy","UpdatedBy")
            VALUES (@tid,@sid,@no,@st,@ack,@pref,@staff,@rem,@staff,@staff);
            """, conn, tx);
        att.Parameters.AddWithValue("tid", tenantId);
        att.Parameters.AddWithValue("sid", subId);
        att.Parameters.AddWithValue("no", attemptNo);
        att.Parameters.AddWithValue("st", status);
        att.Parameters.AddWithValue("ack", (object?)ack?.Trim() ?? DBNull.Value);
        att.Parameters.AddWithValue("pref", (object?)pref?.Trim() ?? DBNull.Value);
        att.Parameters.AddWithValue("staff", staffId);
        att.Parameters.AddWithValue("rem", (object?)remarks?.Trim() ?? DBNull.Value);
        await att.ExecuteNonQueryAsync(ct);

        await using var aud = new NpgsqlCommand("""
            INSERT INTO guest_reporting.guest_reporting_audit
                ("TenantId","BranchId","EntityType","EntityId","Action","OldStatus","NewStatus","MaskedSummary","PerformedBy","CreatedBy","UpdatedBy")
            VALUES (@tid,@bid,'PoliceSubmission',@eid,@act,@old,@new,@sum,@staff,@staff,@staff);
            """, conn, tx);
        aud.Parameters.AddWithValue("tid", tenantId);
        aud.Parameters.AddWithValue("bid", Math.Max(1, branchId));
        aud.Parameters.AddWithValue("eid", subId.ToString());
        aud.Parameters.AddWithValue("act", action);
        aud.Parameters.AddWithValue("old", (object?)oldStatus ?? DBNull.Value);
        aud.Parameters.AddWithValue("new", status);
        aud.Parameters.AddWithValue("sum", maskedSummary);
        aud.Parameters.AddWithValue("staff", staffId);
        await aud.ExecuteNonQueryAsync(ct);
    }

    private record BookingRow(
        long GuestStayId, string BookingNumber, string RoomNumber, string GuestName, string GuestPhone,
        string IdProofType, string? IdProofNumber, string? GuestAddress,
        string CheckInDate, string ExpectedCheckOutDate, string? ActualCheckOutDate, string BookingStatus);

    private static async Task<List<BookingRow>> LoadBookingsAsync(NpgsqlConnection conn, CancellationToken ct)
    {
        var list = new List<BookingRow>();
        await using var cmd = new NpgsqlCommand("""
            SELECT "LocalId","BookingNumber","RoomNumber","GuestName","GuestPhone",
                   "IdProofType","IdProofNumber","GuestAddress",
                   "CheckInDate","ExpectedCheckOutDate","ActualCheckOutDate","BookingStatus"
            FROM "HotelBookings" ORDER BY "LocalId" DESC
            """, conn);
        await using var rdr = await cmd.ExecuteReaderAsync(ct);
        while (await rdr.ReadAsync(ct))
        {
            list.Add(new BookingRow(
                rdr.GetInt64(0), rdr.GetString(1), rdr.GetString(2), rdr.GetString(3), rdr.GetString(4),
                rdr.GetString(5), rdr.IsDBNull(6) ? null : rdr.GetString(6), rdr.IsDBNull(7) ? null : rdr.GetString(7),
                rdr.GetString(8), rdr.GetString(9), rdr.IsDBNull(10) ? null : rdr.GetString(10), rdr.GetString(11)));
        }
        return list;
    }

    private static async Task<Dictionary<long, string>> LoadPoliceSubmissionsMapAsync(NpgsqlConnection conn, int tenantId, CancellationToken ct)
    {
        var map = new Dictionary<long, string>();
        await using var cmd = new NpgsqlCommand("""
            SELECT "GuestStayId","Status" FROM guest_reporting.police_submissions WHERE "TenantId"=@tid
            """, conn);
        cmd.Parameters.AddWithValue("tid", tenantId);
        await using var rdr = await cmd.ExecuteReaderAsync(ct);
        while (await rdr.ReadAsync(ct))
            map[rdr.GetInt64(0)] = rdr.GetString(1);
        return map;
    }

    private static async Task<List<ForeignGuestSummaryDto>> LoadForeignGuestsAsync(NpgsqlConnection conn, int tenantId, CancellationToken ct)
    {
        var list = new List<ForeignGuestSummaryDto>();
        await using var cmd = new NpgsqlCommand("""
            SELECT g."LocalId", g."BookingId", g."GuestFullName", g."Nationality", g."PassportNumber", g."PassportValidity",
                   g."VisaNumber", g."VisaType", g."ArrivalFrom", g."PreviousPlaceOfStay", g."PurposeOfVisit",
                   g."ArrivalDateTime", g."DepartureDateTime", r."NextDestination",
                   COALESCE(r."FormIIIStatus", t."Status", 'Pending'),
                   COALESCE(r."ArrivalDeadlineUtc"::text, t."DueAtUtc"),
                   r."DepartureDeadlineUtc"::text,
                   COALESCE(r."AcknowledgementNumber", s."AcknowledgementNumber")
            FROM "ForeignGuestDetails" g
            LEFT JOIN guest_reporting.foreign_guest_reporting r ON r."TenantId"=@tid AND r."ForeignGuestDetailId"=g."LocalId"
            LEFT JOIN LATERAL (SELECT "Status","DueAtUtc","LocalId" FROM "ForeignGuestReportingTasks" WHERE "ForeignGuestDetailId"=g."LocalId" ORDER BY "LocalId" DESC LIMIT 1) t ON TRUE
            LEFT JOIN LATERAL (SELECT "AcknowledgementNumber" FROM "ForeignGuestSubmissions" WHERE "ReportingTaskId"=t."LocalId" ORDER BY "LocalId" DESC LIMIT 1) s ON TRUE
            ORDER BY g."LocalId" DESC
            """, conn);
        cmd.Parameters.AddWithValue("tid", tenantId);
        await using var rdr = await cmd.ExecuteReaderAsync(ct);
        while (await rdr.ReadAsync(ct))
        {
            list.Add(new ForeignGuestSummaryDto(
                Id: rdr.GetInt64(0),
                GuestStayId: rdr.IsDBNull(1) ? null : rdr.GetInt64(1),
                GuestFullName: rdr.GetString(2),
                Nationality: rdr.GetString(3),
                PassportMasked: MaskValue(rdr.GetString(4)),
                PassportValidity: rdr.IsDBNull(5) ? null : rdr.GetString(5),
                VisaMasked: MaskValue(rdr.GetString(6)),
                VisaType: rdr.GetString(7),
                ArrivalFrom: rdr.GetString(8),
                PreviousPlaceOfStay: rdr.IsDBNull(9) ? null : rdr.GetString(9),
                PurposeOfVisit: rdr.GetString(10),
                ArrivalDateTime: rdr.GetString(11),
                DepartureDateTime: rdr.IsDBNull(12) ? null : rdr.GetString(12),
                NextDestination: rdr.IsDBNull(13) ? null : rdr.GetString(13),
                FormIIIStatus: rdr.GetString(14),
                ArrivalDeadlineUtc: rdr.IsDBNull(15) ? null : rdr.GetString(15),
                DepartureDeadlineUtc: rdr.IsDBNull(16) ? null : rdr.GetString(16),
                AcknowledgementNumber: rdr.IsDBNull(17) ? null : rdr.GetString(17)));
        }
        return list;
    }
}
