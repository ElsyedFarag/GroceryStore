using GroceryStore.Domain.Common;

namespace GroceryStore.Domain.Entities;

/// <summary>
/// An extra unit a product can be bought or sold in, alongside its base unit (Product.Unit).
/// Example: a water bottle's base unit is "Piece" (this is what CurrentStock is tracked in),
/// but it can also be purchased by the "Carton" (ConversionFactor = 24, i.e. 1 carton = 24 pieces).
///
/// Stock is always kept in the product's base unit; whenever an invoice line uses a
/// ProductUnit, the quantity is converted to base units (Quantity * ConversionFactor) before
/// touching CurrentStock, so reporting and stock-taking stay in one consistent unit.
/// </summary>
public class ProductUnit : BaseEntity
{
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public int UnitId { get; set; }
    public UnitOfMeasure Unit { get; set; } = null!;

    /// <summary>How many base units (Product.Unit) one of this unit equals. E.g. a "Carton" of
    /// water with ConversionFactor = 24 means 1 carton = 24 pieces. Must be &gt; 0.</summary>
    public decimal ConversionFactor { get; set; }

    /// <summary>Optional override purchase price for this unit. When null, callers should fall
    /// back to Product.PurchasePrice * ConversionFactor.</summary>
    public decimal? PurchasePrice { get; set; }

    /// <summary>Optional override selling price for this unit. When null, callers should fall
    /// back to Product.SellingPrice * ConversionFactor.</summary>
    public decimal? SellingPrice { get; set; }

    /// <summary>Whether this is the unit pre-selected when creating a purchase invoice line for this product.</summary>
    public bool IsDefaultForPurchase { get; set; }

    /// <summary>Whether this is the unit pre-selected when creating a sales invoice line for this product.</summary>
    public bool IsDefaultForSale { get; set; }
}
