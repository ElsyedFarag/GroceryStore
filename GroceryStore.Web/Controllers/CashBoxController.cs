using GroceryStore.Persistence.Identity;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace GroceryStore.Web.Controllers;

[Authorize(Policy = Permissions.InventoryManagement)]
public class CashBoxController : Controller
{
    private readonly ICashBoxService _cashBoxService;

    public CashBoxController(ICashBoxService cashBoxService)
    {
        _cashBoxService = cashBoxService;
    }

    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        var cashBox = await _cashBoxService.GetMainCashBoxAsync(ct);
        var transactions = await _cashBoxService.GetTransactionsAsync(new PagedRequest { PageNumber = page, PageSize = 30 }, ct: ct);

        ViewBag.CashBox = cashBox;
        return View(transactions);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Open(OpenCashBoxDto dto, CancellationToken ct)
    {
        var result = await _cashBoxService.OpenAsync(dto, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "تم فتح الصندوق بنجاح." : string.Join(" ", result.Errors);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordManual(RecordManualCashTransactionDto dto, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var result = await _cashBoxService.RecordManualTransactionAsync(dto, userId, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "تم تسجيل الحركة." : string.Join(" ", result.Errors);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(CloseCashBoxDto dto, CancellationToken ct)
    {
        var result = await _cashBoxService.CloseAsync(dto, ct);
        if (!result.Succeeded)
        {
            TempData["Error"] = string.Join(" ", result.Errors);
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = $"تم إغلاق اليوم. الفرق: {result.Data!.Variance:C}";
        return RedirectToAction(nameof(Index));
    }
}
