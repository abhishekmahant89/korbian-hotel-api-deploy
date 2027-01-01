using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PosLicenseServer.Data;
using PosLicenseServer.Models;
using MyApi.Services;

namespace MyApi.Services;

public static class LicenseEndpoints
{
    public static void MapLicenseEndpoints(this IEndpointRouteBuilder app)
    {
        // 1. POS Client Heartbeat & Verification
        app.MapPost("/api/license/verify", async (HttpContext ctx, LicenseCheckRequest req, LicenseDb db, NotificationAlertService alerts) =>
        {
            if (string.IsNullOrWhiteSpace(req.MachineId))
            {
                return Results.BadRequest(new { success = false, message = "MachineId is required." });
            }

            var clientIp = ctx.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
            var license = await db.RegisterOrHeartbeatAsync(req, clientIp);

            // Queue Android Notification Alert if a new POS application instance just started (ON)
            if (license.IsNewSession)
            {
                var clientName = !string.IsNullOrWhiteSpace(license.RestaurantName) ? license.RestaurantName : (req.RestaurantName ?? license.MachineId);
                _ = alerts.NotifyAppStartedAsync(license.MachineId, clientName, req.ProcessId ?? 0, clientIp);
            }

            var response = new LicenseResponse
            {
                Success = true,
                MachineId = license.MachineId,
                Status = license.Status,
                IsAllowed = license.IsAllowed,
                TrialDaysRemaining = license.TrialDaysRemaining,
                TrialExpiresAt = license.TrialExpiresAt,
                DeveloperMessage = license.DeveloperMessage,
                RunningInstances = license.RunningCount,
                InstallState = license.InstallState,
                ServerUtcTime = DateTime.UtcNow,
                DeveloperContact = new DeveloperContactInfo()
            };

            return Results.Ok(response);
        });

        // 2. Client Install Notification
        app.MapPost("/api/license/install", async (HttpContext ctx, LicenseCheckRequest req, LicenseDb db) =>
        {
            if (string.IsNullOrWhiteSpace(req.MachineId))
            {
                return Results.BadRequest(new { success = false, message = "MachineId is required." });
            }

            req.Action = "install";
            var clientIp = ctx.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
            var license = await db.RegisterOrHeartbeatAsync(req, clientIp);
            return Results.Ok(new { success = true, installState = "Installed", machineId = license.MachineId });
        });

        // 3. Client Uninstall Notification
        app.MapPost("/api/license/uninstall", async (LicenseCheckRequest req, LicenseDb db) =>
        {
            if (string.IsNullOrWhiteSpace(req.MachineId))
            {
                return Results.BadRequest(new { success = false, message = "MachineId is required." });
            }

            req.Action = "uninstall";
            var license = await db.RegisterOrHeartbeatAsync(req, "Uninstaller");
            return Results.Ok(new { success = true, installState = "Uninstalled", machineId = req.MachineId });
        });

        // 4. Client Exit Notification
        app.MapPost("/api/license/exit", async (LicenseCheckRequest req, LicenseDb db) =>
        {
            if (string.IsNullOrWhiteSpace(req.MachineId))
            {
                return Results.BadRequest(new { success = false, message = "MachineId is required." });
            }

            req.Action = "exit";
            await db.RegisterOrHeartbeatAsync(req, "ExitHandler");
            return Results.Ok(new { success = true });
        });

        // 5. Developer: Get All Registered Client Machines
        app.MapGet("/api/license/clients", async (LicenseDb db) =>
        {
            var clients = await db.GetAllAsync();
            return Results.Ok(clients);
        });

        // 6. Developer: Get Full Diagnostics
        app.MapGet("/api/license/clients/{machineId}/details", async (string machineId, LicenseDb db) =>
        {
            var details = await db.GetClientFullDetailsAsync(machineId);
            if (details == null)
            {
                return Results.NotFound(new { success = false, message = "Machine not found." });
            }
            return Results.Ok(details);
        });

        // 7. Client: Report Data Sync Activity
        app.MapPost("/api/license/sync-report", async (SyncReportRequest req, LicenseDb db, NotificationAlertService alerts) =>
        {
            if (string.IsNullOrWhiteSpace(req.MachineId))
            {
                return Results.BadRequest(new { success = false, message = "MachineId is required." });
            }
            await db.AddSyncLogAsync(req);

            // Queue Android Alert if Sync Failed or had Error
            if (!string.Equals(req.Status, "Success", StringComparison.OrdinalIgnoreCase))
            {
                var license = await db.GetByMachineIdAsync(req.MachineId);
                var clientName = license?.RestaurantName ?? req.MachineId;
                _ = alerts.NotifySyncErrorAsync(req.MachineId, clientName, req.SyncType, req.RecordsCount, req.Status, req.Details);
            }

            return Results.Ok(new { success = true });
        });

        // 8. Client: Report Error or Warning Log
        app.MapPost("/api/license/report-error", async (ErrorReportRequest req, LicenseDb db, NotificationAlertService alerts) =>
        {
            if (string.IsNullOrWhiteSpace(req.MachineId))
            {
                return Results.BadRequest(new { success = false, message = "MachineId is required." });
            }
            await db.AddErrorLogAsync(req);

            // Queue Android Alert if severity is Error, Fatal, or Critical
            if (string.Equals(req.Severity, "Error", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(req.Severity, "Critical", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(req.Severity, "Fatal", StringComparison.OrdinalIgnoreCase))
            {
                var license = await db.GetByMachineIdAsync(req.MachineId);
                var clientName = license?.RestaurantName ?? req.MachineId;
                _ = alerts.NotifyAppErrorAsync(req.MachineId, clientName, req.Severity, req.Source, req.Message);
            }

            return Results.Ok(new { success = true });
        });

        // 9. Developer: Remote Control
        app.MapPost("/api/license/control", async (RemoteControlRequest req, LicenseDb db) =>
        {
            if (string.IsNullOrWhiteSpace(req.MachineId) || string.IsNullOrWhiteSpace(req.Action))
            {
                return Results.BadRequest(new { success = false, message = "MachineId and Action are required." });
            }

            var success = await db.ApplyRemoteControlAsync(req);
            if (!success)
            {
                return Results.NotFound(new { success = false, message = "Machine not found." });
            }

            var updated = await db.GetByMachineIdAsync(req.MachineId);
            return Results.Ok(new { success = true, license = updated });
        });

        // 10. Developer: Generate Offline Activation Key
        app.MapGet("/api/license/generate-key/{machineId}", (string machineId) =>
        {
            if (string.IsNullOrWhiteSpace(machineId))
            {
                return Results.BadRequest(new { success = false, message = "MachineId required" });
            }
            var key = LicenseDb.GenerateOfflineActivationKey(machineId);
            return Results.Ok(new { machineId, activationKey = key });
        });

        // 11. Developer: Delete Client Record
        app.MapDelete("/api/license/clients/{machineId}", async (string machineId, LicenseDb db) =>
        {
            var deleted = await db.DeleteLicenseAsync(machineId);
            return Results.Ok(new { success = deleted });
        });

        // 12. Notification Alerts Feed (Replaces Telegram Bot -> Consumed by PosLicenseAndroid)
        app.MapGet("/api/license/alerts", async (long? sinceId, int? limit, LicenseDb db) =>
        {
            var items = await db.GetNotificationAlertsAsync(sinceId ?? 0, limit ?? 100);
            var unreadCount = items.Count(x => !x.IsRead);
            return Results.Ok(new { success = true, unreadCount, items });
        });

        // 13. Notification Alerts: Mark as Read
        app.MapPost("/api/license/alerts/mark-read", async (long? id, LicenseDb db) =>
        {
            await db.MarkAlertsReadAsync(id);
            return Results.Ok(new { success = true });
        });

        // 14. Notification Alerts: Clear Feed
        app.MapPost("/api/license/alerts/clear", async (long? id, LicenseDb db) =>
        {
            await db.ClearNotificationAlertsAsync(id);
            return Results.Ok(new { success = true });
        });

        // 15. Notification Alerts: Get Settings
        app.MapGet("/api/license/alerts/settings", async (NotificationAlertService alerts) =>
        {
            var settings = await alerts.GetSettingsAsync();
            return Results.Ok(settings);
        });

        // 16. Notification Alerts: Save Settings
        app.MapPost("/api/license/alerts/settings", async (NotificationAlertSettings newConfig, NotificationAlertService alerts) =>
        {
            await alerts.SaveSettingsAsync(newConfig);
            return Results.Ok(new { success = true, settings = newConfig });
        });

        // 17. Notification Alerts: Trigger Test Notification for Android App
        app.MapPost("/api/license/alerts/test", async (TestAlertRequest? req, NotificationAlertService alerts) =>
        {
            var result = await alerts.CreateTestAlertAsync(req?.CustomMessage);
            return Results.Ok(new { success = result.Success, alertId = result.AlertId, message = result.Message });
        });

        // 18. POS Reset Events: Log Reset Event from Client (Sales Reset, Account/GST Reset, Register Reset)
        app.MapPost("/api/license/client/reset-event", async (PosResetEventRequest req, LicenseDb db, NotificationAlertService alerts) =>
        {
            if (string.IsNullOrWhiteSpace(req.MachineId))
            {
                return Results.BadRequest(new { error = "MachineId is required." });
            }

            var clientName = req.ClientName;
            if (string.IsNullOrWhiteSpace(clientName))
            {
                var lic = await db.GetByMachineIdAsync(req.MachineId);
                clientName = lic?.RestaurantName ?? lic?.ClientName ?? "Unknown Client";
            }

            var newId = await db.LogResetEventAsync(
                req.MachineId,
                clientName,
                req.ResetType,
                req.Title,
                req.Details,
                req.AuthorizedBy
            );

            // Queue instant Android notification alert
            _ = alerts.NotifyResetEventAsync(
                req.MachineId,
                clientName,
                req.ResetType,
                req.Title,
                req.Details,
                req.AuthorizedBy
            );

            return Results.Ok(new { success = true, id = newId, message = "Reset event logged and Android alert dispatched." });
        });

        // 17. POS Reset Events: Get Reset History
        app.MapGet("/api/license/resets", async (int? limit, string? machineId, string? resetType, LicenseDb db) =>
        {
            var items = await db.GetResetHistoryAsync(limit ?? 100, machineId, resetType);
            var totalCount = await db.GetResetCountAsync(machineId);
            return Results.Ok(new { success = true, count = items.Count, total = totalCount, items });
        });

        // 18. POS Reset Events: Clear History
        app.MapPost("/api/license/resets/clear", async (long? id, LicenseDb db) =>
        {
            await db.ClearResetHistoryAsync(id);
            return Results.Ok(new { success = true, message = "Reset history cleared." });
        });

        // 19. DEVELOPER WEB PORTAL DASHBOARD (Available at /license and /portal)
        app.MapGet("/license", () => Results.Content(DeveloperPortal.DeveloperPortalHtml, "text/html; charset=utf-8", System.Text.Encoding.UTF8));
        app.MapGet("/portal", () => Results.Content(DeveloperPortal.DeveloperPortalHtml, "text/html; charset=utf-8", System.Text.Encoding.UTF8));
    }
}
