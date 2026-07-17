using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Interfaces;

public interface ISalesInvoiceService
{
    /// <summary>
    /// The POS checkout. Completes atomically in one DB transaction: decreases stock, writes an
    /// InventoryTransaction per item, updates the customer's balance (if any) by the remaining amount,
    /// and posts a CashTransaction for the amount paid to the active cash box.
    /// </summary>
    Task<Result<SalesInvoiceDto>> CheckoutAsync(CreateSalesInvoiceDto dto, CancellationToken ct = default);

    Task<SalesInvoiceDto?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<PagedResult<SalesInvoiceDto>> SearchAsync(PagedRequest request, int? customerId = null, CancellationToken ct = default);
}

public interface ISalesReturnService
{
    Task<Result<SalesReturnDto>> CreateAsync(CreateSalesReturnDto dto, string? createdByUserId, CancellationToken ct = default);
    Task<SalesReturnDto?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<PagedResult<SalesReturnDto>> SearchAsync(PagedRequest request, CancellationToken ct = default);
}
