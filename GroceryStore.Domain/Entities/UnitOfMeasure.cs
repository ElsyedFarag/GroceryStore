using GroceryStore.Domain.Common;

namespace GroceryStore.Domain.Entities;

/// <summary>
/// Named UnitOfMeasure (not "Unit") to avoid confusion with EF Core's Unit of Work pattern.
/// Examples: Piece, Box, Kg, Gram, Liter.
/// </summary>
public class UnitOfMeasure : BaseAuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Symbol { get; set; }

    public ICollection<Product> Products { get; set; } = new List<Product>();
}
