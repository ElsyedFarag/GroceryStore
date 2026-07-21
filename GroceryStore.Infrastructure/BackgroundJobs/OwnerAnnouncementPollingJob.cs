using GroceryStore.Application.Interfaces;
using GroceryStore.Infrastructure.Licensing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GroceryStore.Infrastructure.BackgroundJobs;

/// <summary>
/// Periodically asks the license server (see IOwnerAnnouncementFetcher) whether the app owner
/// posted a new message for this install, and turns any new one into a normal in-app
/// notification (bell icon). This is how you (the seller) can reach a customer's install
/// directly — e.g. "your subscription renews in 5 days" or "new version available" — without
/// needing their email or WhatsApp number. Runs on the same cadence as license refresh since
/// both hit the same server anyway.
/// </summary>
public class OwnerAnnouncementPollingJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<LicenseOptions> _options;
    private readonly ILogger<OwnerAnnouncementPollingJob> _logger;

    public OwnerAnnouncementPollingJob(IServiceScopeFactory scopeFactory, IOptionsMonitor<LicenseOptions> options, ILogger<OwnerAnnouncementPollingJob> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(45), stoppingToken); } catch (TaskCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var fetcher = scope.ServiceProvider.GetRequiredService<IOwnerAnnouncementFetcher>();
                var notificationService = scope.ServiceProvider.GetRequiredService<INotificationService>();

                var announcements = await fetcher.FetchActiveAsync(stoppingToken);
                if (announcements.Count > 0)
                    await notificationService.ImportOwnerAnnouncementsAsync(announcements, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogDebug(ex, "Owner announcement poll failed (expected when offline); will retry next interval.");
            }

            var interval = TimeSpan.FromHours(Math.Max(1, _options.CurrentValue.RefreshIntervalHours));
            try { await Task.Delay(interval, stoppingToken); } catch (TaskCanceledException) { return; }
        }
    }
}
