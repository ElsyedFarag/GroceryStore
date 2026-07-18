using GroceryStore.Persistence.Identity;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace GroceryStore.Web.Controllers;

[Authorize(Policy = Permissions.SalesManagement)]
public class ShiftsController : Controller
{
    private readonly IShiftService _shiftService;
    private readonly UserManager<ApplicationUser> _userManager;

    public ShiftsController(IShiftService shiftService, UserManager<ApplicationUser> userManager)
    {
        _shiftService = shiftService;
        _userManager = userManager;
    }

    /// <summary>The signed-in cashier's own shift screen: open/close + their history.</summary>
    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        var cashierId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var openShift = cashierId is null ? null : await _shiftService.GetOpenShiftForCashierAsync(cashierId, ct);

        var history = await _shiftService.SearchAsync(new PagedRequest { PageNumber = page, PageSize = 20, SearchTerm = cashierId }, ct);

        ViewBag.OpenShift = openShift;
        return View(history);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Open(OpenShiftDto dto, CancellationToken ct)
    {
        var cashierId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var result = await _shiftService.OpenAsync(cashierId, dto, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "تم فتح الوردية بنجاح." : string.Join(" ", result.Errors);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(CloseShiftDto dto, CancellationToken ct)
    {
        var cashierId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var result = await _shiftService.CloseAsync(cashierId, dto, ct);
        if (!result.Succeeded)
        {
            TempData["Error"] = string.Join(" ", result.Errors);
            return RedirectToAction(nameof(Index));
        }

        return RedirectToAction(nameof(Report), new { id = result.Data!.Shift.Id });
    }

    /// <summary>Detailed reconciliation report for one shift (accessible to the cashier who ran it, or anyone with report access).</summary>
    [Authorize(Policy = Permissions.Reports)]
    public async Task<IActionResult> Report(int id, CancellationToken ct)
    {
        var report = await _shiftService.GetReportAsync(id, ct);
        if (report is null) return NotFound();

        ViewBag.CashierName = await ResolveCashierNameAsync(report.Shift.CashierId);
        return View(report);
    }

    /// <summary>Admin/manager overview of every currently open shift across all cashiers.</summary>
    [Authorize(Policy = Permissions.Reports)]
    public async Task<IActionResult> Active(CancellationToken ct)
    {
        var shifts = await _shiftService.GetOpenShiftsAsync(ct);
        var names = new Dictionary<string, string>();
        foreach (var shift in shifts)
            names[shift.CashierId] = await ResolveCashierNameAsync(shift.CashierId);

        ViewBag.CashierNames = names;
        return View(shifts);
    }

    private async Task<string> ResolveCashierNameAsync(string cashierId)
    {
        var user = await _userManager.FindByIdAsync(cashierId);
        return user?.FullName ?? cashierId;
    }
}
