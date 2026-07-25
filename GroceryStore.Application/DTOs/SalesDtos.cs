using GroceryStore.Domain.Enums;

namespace GroceryStore.Application.DTOs;

public record SalesInvoiceDto(
    int Id,
    string InvoiceNumber,
    int? CustomerId,
    string? CustomerName,
    string? CustomerPhone,
    DateTime Date,
    decimal SubTotal,
    decimal Discount,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal RemainingAmount,
    PaymentMethod PaymentMethod,
    InvoiceStatus Status,
    string? CashierId,
    int? ShiftId,
    IReadOnlyList<SalesInvoiceItemDto> Items,
    /// <summary>VAT portion of TotalAmount (prices are VAT-inclusive). Zero when VAT is disabled.</summary>
    decimal TaxAmount = 0,
    EInvoiceStatus EInvoiceStatus = EInvoiceStatus.NotSubmitted);

public record SalesInvoiceItemDto(
    int ProductId, string ProductName, decimal Quantity, decimal Price, decimal Discount, decimal Total,
    /// <summary>Unit this line was sold in (e.g. "Carton"). Base-unit name when no ProductUnit was used.</summary>
    int? UnitId, string UnitName,
    decimal ConversionFactor,
    /// <summary>Quantity converted to the product's base unit (what was actually deducted from stock).</summary>
    decimal BaseQuantity);

/// <summary>
/// The POS "checkout" request. Unlike purchases, sales are completed atomically in one call
/// (there's no separate draft/approve step) since the cashier is standing at the register.
/// </summary>
public class CreateSalesInvoiceDto
{
    public string InvoiceNumber { get; set; } = string.Empty;
    public int? CustomerId { get; set; }
    public decimal Discount { get; set; }
    public decimal LoyaltyPointsRedeemed { get; set; }
    public decimal PaidAmount { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public string? CashierId { get; set; }
    public List<SalesInvoiceItemInputDto> Items { get; set; } = new();
}

public class SalesInvoiceItemInputDto
{
    public int ProductId { get; set; }

    /// <summary>Which unit Quantity is expressed in. Null (or the product's base UnitId) means the base unit, e.g. "Piece". Pass a ProductUnit's UnitId (e.g. "Carton") to sell in that unit instead.</summary>
    public int? UnitId { get; set; }
    public decimal Quantity { get; set; }
    public decimal Discount { get; set; }
}

public record SalesReturnDto(
    int Id,
    string ReturnNumber,
    int SalesInvoiceId,
    string SalesInvoiceNumber,
    DateTime Date,
    string? Notes,
    decimal TotalAmount,
    IReadOnlyList<SalesReturnItemDto> Items);

public record SalesReturnItemDto(int ProductId, string ProductName, decimal Quantity, decimal Price, decimal Total);

public class CreateSalesReturnDto
{
    public string ReturnNumber { get; set; } = string.Empty;
    public int SalesInvoiceId { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }
    public List<SalesInvoiceItemInputDto> Items { get; set; } = new();
}
