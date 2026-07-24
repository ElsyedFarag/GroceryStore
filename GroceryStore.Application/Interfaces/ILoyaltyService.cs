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

    /// <summary>Validate a points redemption and return the discount amount it would produce,
    /// WITHOUT deducting anything yet. Used by checkout to compute the invoice total before the
    /// sale is committed; call RedeemPointsAsync afterwards (inside the same sale transaction) to
    /// actually deduct the points once the sale is known to succeed.</summary>
    Task<Result<decimal>> PreviewRedemptionAsync(int customerId, decimal pointsToRedeem, CancellationToken ct = default);

    /// <summary>Redeem points as a discount on a purchase, returning the discount amount.
    /// <paramref name="salesInvoiceId"/> links the resulting transaction to the sale it discounted, if any.</summary>
    Task<Result<decimal>> RedeemPointsAsync(int customerId, decimal pointsToRedeem, int? salesInvoiceId = null, CancellationToken ct = default);

    /// <summary>Get transaction history for a customer's loyalty account (page, sort, filter).</summary>
    Task<PagedResult<LoyaltyTransactionDto>> GetTransactionHistoryAsync(int customerId, PagedRequest request, CancellationToken ct = default);

    /// <summary>Manually adjust points (for admin corrections, promos, etc).</summary>
    Task<Result> AdjustPointsAsync(int customerId, decimal pointsChange, string reason, CancellationToken ct = default);

    /// <summary>Reverses a proportional share of the points earned on a sale when part or all of it
    /// is returned (e.g. a full return reverses 100%, a half-value return reverses ~50%). The
    /// reversal is clamped to the account's current balance so it can never go negative — the
    /// customer may have already redeemed some of those points elsewhere. Without this, a
    /// buy-then-return cycle could be used to farm loyalty points for free.</summary>
    Task<Result> ReverseEarnedPointsForReturnAsync(int customerId, int salesInvoiceId, decimal returnAmount, decimal invoiceTotal, CancellationToken ct = default);
}
