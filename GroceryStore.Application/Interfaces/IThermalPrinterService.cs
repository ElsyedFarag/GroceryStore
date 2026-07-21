using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Interfaces;

/// <summary>
/// Sends a sales receipt to the physical 58/80mm ESC/POS thermal printer configured on the
/// Settings screen. Implemented in Infrastructure (see GroceryStore.Infrastructure/Printing),
/// which supports two connection modes (Windows-spooled printer, or a raw TCP/IP printer on
/// the LAN) — see IAppSettingsService's StoreSettingsDto.PrinterConnectionType.
/// </summary>
public interface IThermalPrinterService
{
    /// <summary>Prints the given sales invoice as a receipt on the configured thermal printer.
    /// <paramref name="cashierName"/> is optional display text (the invoice DTO only carries the
    /// cashier's user id) — pass it to show the cashier's name on the printed slip.</summary>
    Task<Result> PrintReceiptAsync(SalesInvoiceDto invoice, string? cashierName = null, CancellationToken ct = default);

    /// <summary>Prints a short test slip so the cashier can confirm the printer settings are correct
    /// before relying on it during a live sale.</summary>
    Task<Result> TestPrintAsync(CancellationToken ct = default);

    /// <summary>Sends the cash-drawer "kick" pulse through the receipt printer's drawer port
    /// (RJ11), for stores whose cash drawer is wired through the printer rather than opened by hand.</summary>
    Task<Result> OpenCashDrawerAsync(CancellationToken ct = default);
}
