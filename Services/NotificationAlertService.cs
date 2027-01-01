using System;
using System.Collections.Concurrent;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using PosLicenseServer.Data;
using PosLicenseServer.Models;

namespace MyApi.Services;

public class NotificationAlertService
{
    private readonly LicenseDb _licenseDb;
    private readonly ILogger<NotificationAlertService> _logger;

    // In-memory throttling caches to avoid notification flooding
    private readonly ConcurrentDictionary<string, DateTime> _lastAppStartAlerts = new();
    private readonly ConcurrentDictionary<string, DateTime> _lastSyncErrorAlerts = new();
    private readonly ConcurrentDictionary<string, DateTime> _lastAppErrorAlerts = new();

    public NotificationAlertService(
        LicenseDb licenseDb,
        ILogger<NotificationAlertService> logger)
    {
        _licenseDb = licenseDb;
        _logger = logger;
    }

    public Task<NotificationAlertSettings> GetSettingsAsync() => _licenseDb.GetAlertSettingsAsync();

    public Task SaveSettingsAsync(NotificationAlertSettings settings) => _licenseDb.SaveAlertSettingsAsync(settings);

    public async Task<(bool Success, long AlertId, string Message)> CreateTestAlertAsync(string? customMessage = null)
    {
        var istNow = DateTime.UtcNow.AddHours(5).AddMinutes(30);
        var title = "🔔 MAHANT POS ANDROID ALERT CONNECTED!";
        var msg = string.IsNullOrWhiteSpace(customMessage)
            ? $"License Hub Android notification feed is active.\nServer: license.abhishekmahant.in\nTime: {istNow:dd-MMM-yyyy hh:mm:ss tt} IST"
            : customMessage.Trim();

        var id = await _licenseDb.AddNotificationAlertAsync("TEST", "info", "SERVER", "License Server", title, msg);
        return (true, id, "Test notification queued for Android License Hub.");
    }

    public async Task NotifyAppStartedAsync(string machineId, string clientName, int processId, string ip)
    {
        try
        {
            var settings = await _licenseDb.GetAlertSettingsAsync();
            if (!settings.EnableAppStartAlert) return;

            // Throttle to max 1 alert per machine every 2 minutes
            var now = DateTime.UtcNow;
            if (_lastAppStartAlerts.TryGetValue(machineId, out var lastTime) && (now - lastTime).TotalMinutes < 2)
            {
                return;
            }
            _lastAppStartAlerts[machineId] = now;

            var istNow = DateTime.UtcNow.AddHours(5).AddMinutes(30);
            var title = $"🟢 POS Started: {clientName}";
            var msg = new StringBuilder();
            msg.AppendLine($"Machine ID: {machineId}");
            msg.AppendLine($"Process ID: {processId} | IP: {ip}");
            msg.Append($"Started At: {istNow:dd-MMM-yyyy hh:mm:ss tt} IST");

            await _licenseDb.AddNotificationAlertAsync("APP_START", "info", machineId, clientName, title, msg.ToString());
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed in NotifyAppStartedAsync");
        }
    }

    public async Task NotifySyncErrorAsync(string machineId, string clientName, string syncType, int count, string status, string details)
    {
        try
        {
            var settings = await _licenseDb.GetAlertSettingsAsync();
            if (!settings.EnableSyncErrorAlert) return;

            // Throttle to max 1 alert per machine every 10 minutes
            var now = DateTime.UtcNow;
            var throttleKey = $"{machineId}-sync";
            if (_lastSyncErrorAlerts.TryGetValue(throttleKey, out var lastTime) && (now - lastTime).TotalMinutes < 10)
            {
                return;
            }
            _lastSyncErrorAlerts[throttleKey] = now;

            var istNow = DateTime.UtcNow.AddHours(5).AddMinutes(30);
            var title = $"🚨 Sync Error: {clientName}";
            var msg = new StringBuilder();
            msg.AppendLine($"Action: {syncType} ({count} records) • Status: {status}");
            if (!string.IsNullOrWhiteSpace(details))
            {
                msg.AppendLine($"Details: {details}");
            }
            msg.Append($"Time: {istNow:dd-MMM-yyyy hh:mm:ss tt} IST");

            await _licenseDb.AddNotificationAlertAsync("SYNC_ERROR", "warning", machineId, clientName, title, msg.ToString());
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed in NotifySyncErrorAsync");
        }
    }

    public async Task NotifyAppErrorAsync(string machineId, string clientName, string severity, string source, string message)
    {
        try
        {
            var settings = await _licenseDb.GetAlertSettingsAsync();
            if (!settings.EnableAppErrorAlert) return;

            // Throttle to max 1 alert per machine+module every 5 minutes
            var now = DateTime.UtcNow;
            var throttleKey = $"{machineId}-err-{source}";
            if (_lastAppErrorAlerts.TryGetValue(throttleKey, out var lastTime) && (now - lastTime).TotalMinutes < 5)
            {
                return;
            }
            _lastAppErrorAlerts[throttleKey] = now;

            var istNow = DateTime.UtcNow.AddHours(5).AddMinutes(30);
            var title = $"⚠️ POS {severity}: {clientName}";
            var msg = new StringBuilder();
            msg.AppendLine($"Module: {source}");
            msg.AppendLine($"Message: {message}");
            msg.Append($"Time: {istNow:dd-MMM-yyyy hh:mm:ss tt} IST");

            await _licenseDb.AddNotificationAlertAsync("APP_ERROR", "critical", machineId, clientName, title, msg.ToString());
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed in NotifyAppErrorAsync");
        }
    }

    public async Task NotifyResetEventAsync(string machineId, string clientName, string resetType, string title, string details, string authorizedBy)
    {
        try
        {
            var settings = await _licenseDb.GetAlertSettingsAsync();
            if (!settings.EnableResetAlert) return;

            var istNow = DateTime.UtcNow.AddHours(5).AddMinutes(30);
            var icon = resetType switch
            {
                "OrdersReset" => "🗑️",
                "AccountGstReset" => "📑",
                "RegisterReset" => "🔢",
                _ => "⚠️"
            };

            var alertTitle = $"{icon} Data Reset: {clientName}";
            var msg = new StringBuilder();
            msg.AppendLine($"Type: {resetType} • Action: {title}");
            if (!string.IsNullOrWhiteSpace(details))
            {
                msg.AppendLine($"Details: {details}");
            }
            if (!string.IsNullOrWhiteSpace(authorizedBy))
            {
                msg.AppendLine($"Authorized By: {authorizedBy}");
            }
            msg.Append($"Time: {istNow:dd-MMM-yyyy hh:mm:ss tt} IST");

            await _licenseDb.AddNotificationAlertAsync("RESET_EVENT", "critical", machineId, clientName, alertTitle, msg.ToString());
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed in NotifyResetEventAsync");
        }
    }
}
