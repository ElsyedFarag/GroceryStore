using GroceryStore.Application.DTOs;

namespace GroceryStore.Web.Models;

/// <summary>
/// Combines the sales invoice with the store's settings (name, logo, tax number, etc.)
/// so the printable receipt view (Views/POS/Receipt.cshtml) can render a full, professional
/// invoice header/footer without the view reaching into IAppSettingsService itself.
/// </summary>
public class ReceiptViewModel
{
    public required StoreSettingsDto Store { get; set; }
    public required SalesInvoiceDto Invoice { get; set; }
    public string? CashierName { get; set; }
}
