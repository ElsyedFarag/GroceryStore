namespace GroceryStore.Application.DTOs;

public record LoyaltyAccountDto(
    int Id,
    int CustomerId,
    decimal PointsBalance,
    bool IsActive,
    DateTime EnrolledAt,
    DateTime? PointsExpiryDate);

public record LoyaltyTransactionDto(
    int Id,
    int LoyaltyAccountId,
    decimal PointsAmount,
    string TransactionType,
    int? SalesInvoiceId,
    DateTime CreatedAt,
    string? Notes);

public record LoyaltyStatsDto(
    int CustomerId,
    decimal CurrentPoints,
    decimal TotalPointsEarned,
    decimal TotalPointsRedeemed,
    int TransactionCount,
    DateTime? NextExpiryDate);
