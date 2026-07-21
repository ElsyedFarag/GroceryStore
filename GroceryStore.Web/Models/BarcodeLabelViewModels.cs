namespace GroceryStore.Web.Models;

/// <summary>
/// One product's row on the "prepare barcode labels" screen and, once posted back, one entry
/// to render on the print page. Carries the product's own data (rather than just an id) so the
/// print action can render labels directly from what the user confirmed, without a second
/// product lookup.
/// </summary>
public class BarcodeLabelItemViewModel
{
    public int ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Barcode { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int Quantity { get; set; } = 1;
}
