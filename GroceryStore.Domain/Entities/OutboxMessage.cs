using GroceryStore.Domain.Common;
using GroceryStore.Domain.Enums;

namespace GroceryStore.Domain.Entities;

/// <summary>
/// A queued outbound notification (currently: WhatsApp invoice sends) that failed on its first
/// attempt — most commonly because the store had no internet connection at checkout time.
/// OutboxDispatcherJob retries these on a backoff schedule until they succeed or exhaust their
/// attempts, so the cashier never has to remember to resend an invoice manually once the
/// connection comes back. See IOutboxService / OutboxService for the enqueue/retry logic.
/// </summary>
public class OutboxMessage : BaseEntity
{
    public OutboxMessageType Type { get; set; }
    public int SalesInvoiceId { get; set; }

    public OutboxStatus Status { get; set; } = OutboxStatus.Pending;

    /// <summary>How many retry attempts have been made so far (does not count the original attempt
    /// that happened inline at checkout, before this row was ever created).</summary>
    public int AttemptCount { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastAttemptAtUtc { get; set; }

    /// <summary>When OutboxDispatcherJob should next try this message. Indexed together with Status
    /// so the dispatcher's "give me the due ones" query stays cheap even with a large backlog.</summary>
    public DateTime NextAttemptAtUtc { get; set; } = DateTime.UtcNow;

    public string? LastError { get; set; }
}
