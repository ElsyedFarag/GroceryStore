using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Enums;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

/// <summary>
/// Default retry/backoff policy for the outbox: 2, 5, 15, 30, then 60 minutes between attempts,
/// giving up (Abandoned) after 8 failed retries — roughly 4-5 hours of total retrying, which
/// comfortably covers a normal internet outage while not retrying forever on a genuinely bad
/// number or a permanently misconfigured WhatsApp integration.
/// </summary>
public class OutboxService : IOutboxService
{
    private static readonly TimeSpan[] BackoffSchedule =
    {
        TimeSpan.FromMinutes(2),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(15),
        TimeSpan.FromMinutes(30),
        TimeSpan.FromHours(1),
    };

    private const int MaxAttempts = 8;

    private readonly IUnitOfWork _unitOfWork;

    public OutboxService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task EnqueueAsync(OutboxMessageType type, int salesInvoiceId, string? error, CancellationToken ct = default)
    {
        var message = new OutboxMessage
        {
            Type = type,
            SalesInvoiceId = salesInvoiceId,
            Status = OutboxStatus.Pending,
            AttemptCount = 0,
            LastError = error,
            NextAttemptAtUtc = DateTime.UtcNow.Add(BackoffSchedule[0])
        };

        await _unitOfWork.OutboxMessages.AddAsync(message, ct);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<OutboxMessage>> GetDueMessagesAsync(int maxBatchSize, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        return await _unitOfWork.OutboxMessages.Query()
            .Where(o => o.Status == OutboxStatus.Pending && o.NextAttemptAtUtc <= now)
            .OrderBy(o => o.NextAttemptAtUtc)
            .Take(maxBatchSize)
            .ToListAsync(ct);
    }

    public async Task MarkSentAsync(int outboxMessageId, CancellationToken ct = default)
    {
        var message = await _unitOfWork.OutboxMessages.GetByIdAsync(outboxMessageId, ct);
        if (message is null) return;

        message.Status = OutboxStatus.Sent;
        message.LastAttemptAtUtc = DateTime.UtcNow;
        message.LastError = null;

        _unitOfWork.OutboxMessages.Update(message);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task MarkFailedAsync(int outboxMessageId, string error, CancellationToken ct = default)
    {
        var message = await _unitOfWork.OutboxMessages.GetByIdAsync(outboxMessageId, ct);
        if (message is null) return;

        message.AttemptCount++;
        message.LastAttemptAtUtc = DateTime.UtcNow;
        message.LastError = error;

        if (message.AttemptCount >= MaxAttempts)
        {
            message.Status = OutboxStatus.Abandoned;
        }
        else
        {
            var scheduleIndex = message.AttemptCount - 1;
            var delay = scheduleIndex < BackoffSchedule.Length ? BackoffSchedule[scheduleIndex] : BackoffSchedule[^1];
            message.NextAttemptAtUtc = DateTime.UtcNow.Add(delay);
        }

        _unitOfWork.OutboxMessages.Update(message);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<OutboxMessageSummaryDto>> GetActiveSummaryAsync(int maxCount, CancellationToken ct = default)
    {
        var query =
            from o in _unitOfWork.OutboxMessages.Query()
            where o.Status == OutboxStatus.Pending || o.Status == OutboxStatus.Abandoned
            join i in _unitOfWork.SalesInvoices.Query() on o.SalesInvoiceId equals i.Id
            orderby o.Status descending, o.LastAttemptAtUtc descending, o.CreatedAtUtc descending
            select new OutboxMessageSummaryDto(
                o.Id,
                o.SalesInvoiceId,
                i.InvoiceNumber,
                o.Type,
                o.Status,
                o.AttemptCount,
                o.LastAttemptAtUtc,
                o.NextAttemptAtUtc,
                o.LastError);

        // OutboxStatus.Abandoned (3) sorts after Pending (1) alphabetically-by-value isn't guaranteed
        // once HasConversion<string>() is applied, so order in memory instead of relying on the enum's
        // underlying numeric value once translated through EF's string conversion.
        var results = await query.ToListAsync(ct);
        return results
            .OrderByDescending(r => r.Status == OutboxStatus.Abandoned)
            .ThenByDescending(r => r.LastAttemptAtUtc ?? DateTime.MinValue)
            .Take(maxCount)
            .ToList();
    }

    public async Task RequeueNowAsync(int outboxMessageId, CancellationToken ct = default)
    {
        var message = await _unitOfWork.OutboxMessages.GetByIdAsync(outboxMessageId, ct);
        if (message is null || message.Status != OutboxStatus.Abandoned) return;

        message.Status = OutboxStatus.Pending;
        message.NextAttemptAtUtc = DateTime.UtcNow;
        message.LastError = null;

        _unitOfWork.OutboxMessages.Update(message);
        await _unitOfWork.SaveChangesAsync(ct);
    }
}
