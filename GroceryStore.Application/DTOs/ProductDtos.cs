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
    bool IsNearExpiry);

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
}

/// <summary>Lightweight shape used by the POS barcode/product search endpoint.</summary>
public record ProductLookupDto(int Id,string? ImagePath, string Name, string Barcode, decimal SellingPrice, decimal CurrentStock, string UnitName);
