using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Interfaces;

/// <summary>
/// Manages customer loyalty points: enrolling customers, earning points on purchases,
/// redeeming points for discounts, and viewing transaction history.
/// </summary>
public interface ILoyaltyService
{
    /// <summary>Get or create a loyalty account for a customer, returning current balance and status.</summary>
    Task<LoyaltyAccountDto?> GetAccountAsync(int customerId, CancellationToken ct = default);

    /// <summary>Enroll a customer in the loyalty program (creates an empty account).</summary>
    Task<Result<LoyaltyAccountDto>> EnrollAsync(int customerId, CancellationToken ct = default);

    /// <summary>Award points to a customer based on purchase amount (called after checkout).</summary>
    Task<Result> EarnPointsAsync(int customerId, decimal purchaseAmount, int? salesInvoiceId, CancellationToken ct = default);

    /// <summary>Redeem points as a discount on a purchase, returning the discount amount.</summary>
    Task<Result<decimal>> RedeemPointsAsync(int customerId, decimal pointsToRedeem, CancellationToken ct = default);

    /// <summary>Get transaction history for a customer's loyalty account (page, sort, filter).</summary>
    Task<PagedResult<LoyaltyTransactionDto>> GetTransactionHistoryAsync(int customerId, PagedRequest request, CancellationToken ct = default);

    /// <summary>Manually adjust points (for admin corrections, promos, etc).</summary>
    Task<Result> AdjustPointsAsync(int customerId, decimal pointsChange, string reason, CancellationToken ct = default);
}
