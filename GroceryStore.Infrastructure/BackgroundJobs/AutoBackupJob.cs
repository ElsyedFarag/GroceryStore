using GroceryStore.Application.Interfaces;
using GroceryStore.Application.Settings;
using GroceryStore.Infrastructure.Settings;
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

                    var result = await backupService.CreateBackupAsync(stoppingToken);
                    await backupService.ApplyRetentionAsync(options.RetentionCount, stoppingToken);

                    _lastBackupUtc = DateTime.UtcNow;
                    _logger.LogInformation("Automatic backup created at {Path}", result.FilePath);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Automatic backup run failed.");
            }

            try { await Task.Delay(CheckInterval, stoppingToken); } catch (TaskCanceledException) { break; }
        }
    }
}
