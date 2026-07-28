using GroceryStore.Application.Interfaces;
using GroceryStore.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.Controllers;

/// <summary>
/// Serves the customer-facing "second screen" page: a full-screen, read-only view of the current
/// cart that a cashier opens on a second monitor facing the customer. It carries no sensitive
/// data (just the items/prices already visible on the receipt) and no login is required to view
/// it, since a customer standing at the counter obviously isn't signed into the POS — the same
/// reasoning that makes an ordinary receipt or price tag public. Live updates arrive over
/// SignalR (see CustomerDisplayHub); this action only renders the static shell.
/// </summary>
[AllowAnonymous]
public class CustomerDisplayController : Controller
{
    private readonly IAppSettingsService _settingsService;

    public CustomerDisplayController(IAppSettingsService settingsService)
    {
        _settingsService = settingsService;
    }

    /// <param name="cashierId">Identifies which POS terminal's cart this screen mirrors — must match
    /// the cashierId the POS page pushes updates under (see CustomerDisplayHub). The POS page's
    /// "فتح شاشة العميل" button already builds this link with the right value, so the cashier never
    /// has to type anything.</param>
    public async Task<IActionResult> Show(string cashierId, CancellationToken ct)
    {
        var store = await _settingsService.GetAsync(ct);
        return View(new CustomerDisplayViewModel { CashierId = cashierId ?? string.Empty, Store = store });
    }
}
