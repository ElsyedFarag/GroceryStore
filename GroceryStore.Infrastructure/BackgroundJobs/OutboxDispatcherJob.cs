using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GroceryStore.Infrastructure.BackgroundJobs;

/// <summary>
/// Drains the outbox (see IOutboxService / OutboxMessage): every tick it asks for whichever
/// queued sends are due for another try, and re-runs them through the same sender used at
/// checkout. This is what makes "no internet at checkout" self-healing — the cashier's original
/// sale is never blocked or rolled back, and once connectivity returns this job quietly gets the
/// WhatsApp invoice out without anyone needing to notice or press the manual resend button.
/// Registered as a hosted service in Infrastructure/DependencyInjection.cs.
/// </summary>
public class OutboxDispatcherJob : BackgroundService
{
    // Frequent enough that a connection coming back is noticed quickly, cheap enough (a handful of
    // due rows at most) that running every tick is a non-issue even on modest hardware.
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
    private const int BatchSize = 20;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxDispatcherJob> _logger;

    public OutboxDispatcherJob(IServiceScopeFactory scopeFactory, ILogger<OutboxDispatcherJob> logger)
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
                await ProcessDueMessagesAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Never let one failed pass kill the background job permanently.
                _logger.LogError(ex, "Outbox dispatch pass failed; will retry next interval.");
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

    private async Task ProcessDueMessagesAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var outboxService = scope.ServiceProvider.GetRequiredService<IOutboxService>();

        var dueMessages = await outboxService.GetDueMessagesAsync(BatchSize, ct);
        if (dueMessages.Count == 0) return;

        var whatsAppSender = scope.ServiceProvider.GetRequiredService<IInvoiceWhatsAppSender>();

        foreach (var message in dueMessages)
        {
            if (ct.IsCancellationRequested) break;

            if (message.Type != OutboxMessageType.WhatsAppInvoice)
                continue; // only WhatsApp invoice sends are queued today; ignore anything unexpected.

            try
            {
                var result = await whatsAppSender.SendSalesInvoiceAsync(message.SalesInvoiceId, ct);
                if (result.Succeeded)
                {
                    await outboxService.MarkSentAsync(message.Id, ct);
                    _logger.LogInformation("Outbox: WhatsApp invoice retry succeeded for invoice {InvoiceId} (attempt {Attempt}).", message.SalesInvoiceId, message.AttemptCount + 1);
                }
                else
                {
                    var errorText = string.Join(" ", result.Errors);
                    await outboxService.MarkFailedAsync(message.Id, errorText, ct);
                    _logger.LogWarning("Outbox: WhatsApp invoice retry failed for invoice {InvoiceId} (attempt {Attempt}): {Errors}", message.SalesInvoiceId, message.AttemptCount + 1, errorText);
                }
            }
            catch (Exception ex)
            {
                await outboxService.MarkFailedAsync(message.Id, ex.Message, ct);
                _logger.LogError(ex, "Outbox: WhatsApp invoice retry threw for invoice {InvoiceId} (attempt {Attempt}).", message.SalesInvoiceId, message.AttemptCount + 1);
            }
        }
    }
}
