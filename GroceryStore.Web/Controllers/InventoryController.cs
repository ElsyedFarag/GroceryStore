using GroceryStore.Persistence.Identity;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.Security.Claims;

namespace GroceryStore.Web.Controllers;

[Authorize(Policy = Permissions.InventoryManagement)]
public class InventoryController : Controller
{
    private readonly IInventoryService _inventoryService;
    private readonly IProductService _productService;

    public InventoryController(IInventoryService inventoryService, IProductService productService)
    {
        _inventoryService = inventoryService;
        _productService = productService;
    }

    public async Task<IActionResult> Index(string? search, CancellationToken ct)
    {
        var items = await _inventoryService.GetStockInquiryAsync(search, ct);
        ViewBag.Search = search;
        return View(items);
    }

    public async Task<IActionResult> LowStock(CancellationToken ct)
    {
        var items = await _inventoryService.GetLowStockAsync(ct);
        return View(items);
    }

    public async Task<IActionResult> Adjust(CancellationToken ct)
    {
        await PopulateProductsAsync(ct);
        return View(new StockAdjustmentDto());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Adjust(StockAdjustmentDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            await PopulateProductsAsync(ct);
            return View(dto);
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var result = await _inventoryService.AdjustStockAsync(dto, userId, ct);

        if (!result.Succeeded)
        {
            TempData["Error"] = string.Join(" ", result.Errors);
            await PopulateProductsAsync(ct);
            return View(dto);
        }

        TempData["Success"] = "تم تعديل المخزون بنجاح.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateProductsAsync(CancellationToken ct)
    {
        var products = await _productService.SearchAsync(new Application.Common.PagedRequest { PageSize = 500 }, ct: ct);
        ViewBag.Products = products.Items.Select(p => new SelectListItem($"{p.Name} ({p.Barcode}) - متوفر: {p.CurrentStock}", p.Id.ToString()));
    }

    public IActionResult StartCount() => View(new CreateInventoryCountDto { CountNumber = $"CNT-{DateTime.UtcNow:yyyyMMddHHmmss}" });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StartCount(CreateInventoryCountDto dto, CancellationToken ct)
    {
        var result = await _inventoryService.StartCountAsync(dto, ct);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, string.Join(" ", result.Errors));
            return View(dto);
        }

        return RedirectToAction(nameof(Count), new { id = result.Data!.Id });
    }

    public async Task<IActionResult> Count(int id, CancellationToken ct)
    {
        var count = await _inventoryService.GetCountByIdAsync(id, ct);
        return count is null ? NotFound() : View(count);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitCount(SubmitCountedQuantitiesDto dto, CancellationToken ct)
    {
        var result = await _inventoryService.SubmitCountedQuantitiesAsync(dto, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "تم حفظ الكميات المعدودة." : string.Join(" ", result.Errors);
        return RedirectToAction(nameof(Count), new { id = dto.InventoryCountId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reconcile(int id, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var result = await _inventoryService.ReconcileCountAsync(id, userId, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تمت المطابقة وتعديل المخزون بناءً على نتائج الجرد."
            : string.Join(" ", result.Errors);
        return RedirectToAction(nameof(Count), new { id });
    }

    public async Task<IActionResult> History(int? productId, int page = 1, CancellationToken ct = default)
    {
        var result = await _inventoryService.GetTransactionHistoryAsync(
            new Application.Common.PagedRequest { PageNumber = page, PageSize = 30 }, productId, ct);
        return View(result);
    }
}
