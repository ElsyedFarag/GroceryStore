namespace GroceryStore.Application.DTOs;

public record CategoryDto(int Id, string Name, string? Description, int ProductCount);

public class CreateCategoryDto
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public class UpdateCategoryDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public record UnitDto(int Id, string Name, string? Symbol);

public class CreateUnitDto
{
    public string Name { get; set; } = string.Empty;
    public string? Symbol { get; set; }
}

public class UpdateUnitDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Symbol { get; set; }
}

/// <summary>An extra unit a product can be purchased/sold in besides its base unit (e.g. "Carton" for a product whose base unit is "Piece").</summary>
public record ProductUnitDto(
    int Id,
    int ProductId,
    int UnitId,
    string UnitName,
    string? UnitSymbol,
    decimal ConversionFactor,
    decimal? PurchasePrice,
    decimal? SellingPrice,
    /// <summary>Purchase price actually usable for this unit: PurchasePrice if set, otherwise Product.PurchasePrice * ConversionFactor.</summary>
    decimal EffectivePurchasePrice,
    /// <summary>Selling price actually usable for this unit: SellingPrice if set, otherwise Product.SellingPrice * ConversionFactor.</summary>
    decimal EffectiveSellingPrice,
    bool IsDefaultForPurchase,
    bool IsDefaultForSale);

public class CreateProductUnitDto
{
    public int ProductId { get; set; }
    public int UnitId { get; set; }
    public decimal ConversionFactor { get; set; }
    public decimal? PurchasePrice { get; set; }
    public decimal? SellingPrice { get; set; }
    public bool IsDefaultForPurchase { get; set; }
    public bool IsDefaultForSale { get; set; }
}

public class UpdateProductUnitDto
{
    public int Id { get; set; }
    public decimal ConversionFactor { get; set; }
    public decimal? PurchasePrice { get; set; }
    public decimal? SellingPrice { get; set; }
    public bool IsDefaultForPurchase { get; set; }
    public bool IsDefaultForSale { get; set; }
}
