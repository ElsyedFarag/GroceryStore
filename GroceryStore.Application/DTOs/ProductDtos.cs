namespace GroceryStore.Application.DTOs;

public record ProductDto(
    int Id,
    string Name,
    string Barcode,
    string? Description,
    int CategoryId,
    string CategoryName,
    int UnitId,
    string UnitName,
    decimal PurchasePrice,
    decimal SellingPrice,
    decimal CurrentStock,
    decimal MinimumStock,
    DateTime? ExpiryDate,
    string? ImagePath,
    bool IsActive,
    bool IsLowStock,
    bool IsExpired,
    bool IsNearExpiry,
    bool IsSoldByWeight,
    int? PreferredSupplierId,
    string? PreferredSupplierName,
    /// <summary>Extra units this product can be bought/sold in besides its base Unit above (e.g. "Carton").</summary>
    IReadOnlyList<ProductUnitDto> ProductUnits,
    /// <summary>Whether this product is subject to VAT (false = tax-exempt item).</summary>
    bool IsTaxable = true);

public class CreateProductDto
{
    public string Name { get; set; } = string.Empty;
    public string Barcode { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int CategoryId { get; set; }
    public int UnitId { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal SellingPrice { get; set; }
    public decimal MinimumStock { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public string? ImagePath { get; set; }
    public bool IsSoldByWeight { get; set; }
    public int? PreferredSupplierId { get; set; }
    public bool IsTaxable { get; set; } = true;
}

public class UpdateProductDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Barcode { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int CategoryId { get; set; }
    public int UnitId { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal SellingPrice { get; set; }
    public decimal MinimumStock { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public string? ImagePath { get; set; }
    public bool IsActive { get; set; }
    public bool IsSoldByWeight { get; set; }
    public int? PreferredSupplierId { get; set; }
    public bool IsTaxable { get; set; } = true;
}

/// <summary>Lightweight shape used by the POS barcode/product search endpoint.</summary>
public record ProductLookupDto(
    int Id,
    string? ImagePath,
    string Name,
    string Barcode,
    decimal SellingPrice,
    decimal CurrentStock,
    string UnitName,
    bool IsSoldByWeight = false,
    /// <summary>For weight-embedded barcode scans: the weight (kg) decoded from the barcode, to pre-fill the cart line quantity.</summary>
    decimal? PresetQuantity = null,
    /// <summary>SellingPrice after any currently-running scheduled discount is applied. Null when no discount is active.</summary>
    decimal? EffectiveUnitPrice = null,
    bool HasActiveDiscount = false,
    /// <summary>Extra units this product can be sold in besides its base unit (e.g. "Carton"), for the cashier to pick at checkout.</summary>
    IReadOnlyList<ProductUnitDto>? AvailableSaleUnits = null);
