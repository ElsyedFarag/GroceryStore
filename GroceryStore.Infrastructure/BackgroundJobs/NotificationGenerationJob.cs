using GroceryStore.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GroceryStore.Infrastructure.BackgroundJobs;

/// <summary>
/// Runs INotificationService.GenerateNotificationsAsync() on a timer so low-stock/debt alerts
/// appear even if nobody happens to trigger a sale/purchase that would otherwise surface them.
/// Registered as a hosted service in Program.cs: builder.Services.AddHostedService&lt;NotificationGenerationJob&gt;();
/// </summary>
public class NotificationGenerationJob : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(30);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NotificationGenerationJob> _logger;

    public NotificationGenerationJob(IServiceScopeFactory scopeFactory, ILogger<NotificationGenerationJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var notificationService = scope.ServiceProvider.GetRequiredService<INotificationService>();
                await notificationService.GenerateNotificationsAsync(stoppingToken);
                _logger.LogInformation("Notification scan completed at {Time}", DateTimeOffset.UtcNow);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Never let one failed scan kill the background job permanently.
                _logger.LogError(ex, "Notification generation job failed; will retry next interval.");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
