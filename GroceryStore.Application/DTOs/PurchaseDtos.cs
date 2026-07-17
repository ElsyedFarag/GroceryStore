using GroceryStore.Domain.Enums;

namespace GroceryStore.Application.DTOs;

public record PurchaseInvoiceDto(
    int Id,
    string InvoiceNumber,
    int SupplierId,
    string SupplierName,
    DateTime Date,
    string? Notes,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal RemainingAmount,
    PaymentMethod PaymentMethod,
    InvoiceStatus Status,
    IReadOnlyList<PurchaseInvoiceItemDto> Items);

public record PurchaseInvoiceItemDto(int ProductId, string ProductName, decimal Quantity, decimal UnitPrice, decimal Total);

/// <summary>
/// Create is always a Draft. Approving (a separate action) is what triggers the
/// stock/balance/cash workflow, since edits should stay possible until then.
/// </summary>
public class CreatePurchaseInvoiceDto
{
    public string InvoiceNumber { get; set; } = string.Empty;
    public int SupplierId { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }
    public decimal PaidAmount { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public List<PurchaseInvoiceItemInputDto> Items { get; set; } = new();
}

public class PurchaseInvoiceItemInputDto
{
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public record PurchaseReturnDto(
    int Id,
    string ReturnNumber,
    int PurchaseInvoiceId,
    string PurchaseInvoiceNumber,
    DateTime Date,
    string? Notes,
    decimal TotalAmount,
    IReadOnlyList<PurchaseReturnItemDto> Items);

public record PurchaseReturnItemDto(int ProductId, string ProductName, decimal Quantity, decimal UnitPrice, decimal Total);

public class CreatePurchaseReturnDto
{
    public string ReturnNumber { get; set; } = string.Empty;
    public int PurchaseInvoiceId { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }
    public List<PurchaseInvoiceItemInputDto> Items { get; set; } = new();
}
