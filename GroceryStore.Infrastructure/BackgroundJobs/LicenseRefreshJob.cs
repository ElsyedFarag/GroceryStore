using GroceryStore.Application.Interfaces;
using GroceryStore.Infrastructure.Licensing;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GroceryStore.Infrastructure.BackgroundJobs;

/// <summary>
/// Periodically calls the license server to extend the local token's rolling validity window
/// (see LicenseService). Runs quietly in the background so a store with intermittent internet
/// stays activated without the cashier ever noticing; if there's no connection it just no-ops
/// and tries again next tick.
/// </summary>
public class LicenseRefreshJob : BackgroundService
{
    private readonly ILicenseService _licenseService;
    private readonly IOptionsMonitor<LicenseOptions> _options;
    private readonly ILogger<LicenseRefreshJob> _logger;

    public LicenseRefreshJob(ILicenseService licenseService, IOptionsMonitor<LicenseOptions> options, ILogger<LicenseRefreshJob> logger)
    {
        _licenseService = licenseService;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); } catch (TaskCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _licenseService.TryRefreshAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "License refresh tick failed (expected when offline).");
            }

            var interval = TimeSpan.FromHours(Math.Max(1, _options.CurrentValue.RefreshIntervalHours));
            try { await Task.Delay(interval, stoppingToken); } catch (TaskCanceledException) { return; }
        }
    }
}
