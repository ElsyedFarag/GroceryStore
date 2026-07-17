using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Interfaces;

public interface IPurchaseInvoiceService
{
    /// <summary>Creates a Draft invoice. Stock/balance/cash are untouched until Approve() is called.</summary>
    Task<Result<PurchaseInvoiceDto>> CreateAsync(CreatePurchaseInvoiceDto dto, CancellationToken ct = default);

    /// <summary>
    /// Approves a Draft invoice. This is the workflow that:
    /// increases product stock, writes an InventoryTransaction per item, updates the
    /// supplier's balance by the remaining (unpaid) amount, and creates a CashTransaction
    /// for any amount paid immediately. Runs inside a single DB transaction.
    /// </summary>
    Task<Result<PurchaseInvoiceDto>> ApproveAsync(int invoiceId, string? approvedByUserId, CancellationToken ct = default);

    Task<Result> CancelAsync(int invoiceId, CancellationToken ct = default);
    Task<PurchaseInvoiceDto?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<PagedResult<PurchaseInvoiceDto>> SearchAsync(PagedRequest request, int? supplierId = null, CancellationToken ct = default);
}

public interface IPurchaseReturnService
{
    /// <summary>Creates the return and immediately applies the workflow (decreases stock, reduces supplier balance).</summary>
    Task<Result<PurchaseReturnDto>> CreateAsync(CreatePurchaseReturnDto dto, string? createdByUserId, CancellationToken ct = default);
    Task<PurchaseReturnDto?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<PagedResult<PurchaseReturnDto>> SearchAsync(PagedRequest request, CancellationToken ct = default);
}
