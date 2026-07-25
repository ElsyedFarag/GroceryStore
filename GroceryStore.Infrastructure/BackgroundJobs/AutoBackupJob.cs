using GroceryStore.Application.Interfaces;
using GroceryStore.Application.Settings;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Enums;
using GroceryStore.Domain.Interfaces;
using GroceryStore.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GroceryStore.Infrastructure.BackgroundJobs;

/// <summary>
/// Checks BackupOptions (editable from the Settings screen, see AppSettingsService) once an hour;
/// if auto-backup is enabled and enough time has passed since the last run, takes a backup and
/// trims old files down to RetentionCount. Values are read from IOptionsMonitor so a settings
/// change takes effect on the next tick without restarting the app.
/// </summary>
public class AutoBackupJob : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<BackupOptions> _options;
    private readonly ILogger<AutoBackupJob> _logger;
    private DateTime _lastBackupUtc = DateTime.MinValue;

    public AutoBackupJob(IServiceScopeFactory scopeFactory, IOptionsMonitor<BackupOptions> options, ILogger<AutoBackupJob> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Small initial delay so this doesn't compete with app startup.
        try { await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken); } catch (TaskCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var options = _options.CurrentValue;
                var dueForBackup = DateTime.UtcNow - _lastBackupUtc >= TimeSpan.FromHours(Math.Max(1, options.AutoBackupIntervalHours));

                if (options.AutoBackupEnabled && dueForBackup)
                {
                    using var scope = _scopeFactory.CreateScope();
                    var backupService = scope.ServiceProvider.GetRequiredService<IDatabaseBackupService>();

                    try
                    {
                        var result = await backupService.CreateBackupAsync(stoppingToken);
                        await backupService.ApplyRetentionAsync(options.RetentionCount, stoppingToken);

                        _lastBackupUtc = DateTime.UtcNow;
                        _logger.LogInformation("Automatic backup created at {Path}", result.FilePath);

                        // Best-effort: a cloud upload failure (offline, expired auth, etc.) should
                        // never mark the whole backup as failed — the local file is already safe.
                        try
                        {
                            var cloudBackupService = scope.ServiceProvider.GetRequiredService<ICloudBackupService>();
                            var uploadResult = await cloudBackupService.UploadBackupAsync(result.FilePath, stoppingToken);
                            if (!uploadResult.Succeeded)
                                _logger.LogWarning("Google Drive backup upload skipped/failed: {Errors}", string.Join("; ", uploadResult.Errors));
                        }
                        catch (Exception cloudEx) when (cloudEx is not OperationCanceledException)
                        {
                            _logger.LogWarning(cloudEx, "Google Drive backup upload threw unexpectedly.");
                        }
                    }
                    catch (Exception backupEx) when (backupEx is not OperationCanceledException)
                    {
                        // Still counts as "attempted" — otherwise a persistently failing backup
                        // (e.g. disk full) would retry every tick instead of respecting the
                        // configured interval, spamming both the log and the notification below.
                        _lastBackupUtc = DateTime.UtcNow;
                        _logger.LogError(backupEx, "Automatic backup failed.");
                        await NotifyBackupFailureAsync(scope.ServiceProvider, backupEx, stoppingToken);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Automatic backup run failed.");
            }

            try { await Task.Delay(CheckInterval, stoppingToken); } catch (TaskCanceledException) { break; }
        }
    }

    /// <summary>
    /// Surfaces the failure as an in-app notification (bell icon, /Notifications) so the store
    /// owner actually notices — a log entry nobody reads doesn't help when a backup silently
    /// stops working for weeks. Skips creating a duplicate while an earlier unread failure
    /// notification is still sitting there unread, matching the dedup pattern
    /// NotificationService.GenerateNotificationsAsync uses for its own alerts.
    /// </summary>
    private async Task NotifyBackupFailureAsync(IServiceProvider services, Exception backupEx, CancellationToken ct)
    {
        try
        {
            var uow = services.GetRequiredService<IUnitOfWork>();

            var alreadyFlagged = await uow.Notifications.Query()
                .AnyAsync(n => !n.IsRead && n.Type == NotificationType.BackupFailed, ct);
            if (alreadyFlagged) return;

            await uow.Notifications.AddAsync(new Notification
            {
                Type = NotificationType.BackupFailed,
                Message = $"فشلت عملية النسخ الاحتياطي التلقائي في {DateTime.Now:yyyy-MM-dd HH:mm}. " +
                           $"السبب: {backupEx.Message}. من فضلك تأكد من مساحة التخزين وصلاحيات المجلد، أو خذ نسخة احتياطية يدوية من شاشة الإعدادات.",
                ReferenceType = nameof(AutoBackupJob)
            }, ct);

            await uow.SaveChangesAsync(ct);
        }
        catch (Exception notifyEx)
        {
            // Don't let a failure to *report* the failure crash the whole hosted service.
            _logger.LogError(notifyEx, "Failed to record the backup-failure notification itself.");
        }
    }
}
