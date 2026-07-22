using GroceryStore.Domain.Enums;

namespace GroceryStore.Application.DTOs;

/// <summary>A single outbox row joined with its invoice number, for display in the header badge/dropdown.</summary>
public record OutboxMessageSummaryDto(
    int Id,
    int SalesInvoiceId,
    string InvoiceNumber,
    OutboxMessageType Type,
    OutboxStatus Status,
    int AttemptCount,
    DateTime? LastAttemptAtUtc,
    DateTime NextAttemptAtUtc,
    string? LastError);
