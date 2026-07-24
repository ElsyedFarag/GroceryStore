using GroceryStore.Persistence.Identity;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.Security.Claims;

namespace GroceryStore.Web.Controllers;

[Authorize(Policy = Permissions.PurchasesManagement)]
public class PurchasesController : Controller
{
    private readonly IPurchaseInvoiceService _purchaseInvoiceService;
    private readonly ISupplierService _supplierService;
    private readonly IProductService _productService;

    public PurchasesController(IPurchaseInvoiceService purchaseInvoiceService, ISupplierService supplierService, IProductService productService)
    {
        _purchaseInvoiceService = purchaseInvoiceService;
        _supplierService = supplierService;
        _productService = productService;
    }

    public async Task<IActionResult> Index(string? search, int page = 1, CancellationToken ct = default)
    {
        var result = await _purchaseInvoiceService.SearchAsync(new PagedRequest { PageNumber = page, PageSize = 20, SearchTerm = search }, ct: ct);
        ViewBag.Search = search;
        return View(result);
    }

    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var invoice = await _purchaseInvoiceService.GetByIdAsync(id, ct);
        return invoice is null ? NotFound() : View(invoice);
    }

    public async Task<IActionResult> Create(CancellationToken ct)
    {
        await PopulateDropdownsAsync(ct);
        return View(new CreatePurchaseInvoiceDto { InvoiceNumber = $"PINV-{DateTime.UtcNow:yyyyMMddHHmmss}" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreatePurchaseInvoiceDto dto, CancellationToken ct)
    {
        dto.Items = dto.Items.Where(i => i.ProductId > 0 && i.Quantity > 0).ToList();

        if (dto.Items.Count == 0)
            ModelState.AddModelError(string.Empty, "يجب إضافة عنصر واحد على الأقل.");

        if (!ModelState.IsValid)
        {
            await PopulateDropdownsAsync(ct);
            return View(dto);
        }

        var result = await _purchaseInvoiceService.CreateAsync(dto, ct);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, string.Join(" ", result.Errors));
            await PopulateDropdownsAsync(ct);
            return View(dto);
        }

        TempData["Success"] = "تم إنشاء فاتورة الشراء كمسودة. اعتمدها لتحديث المخزون والأرصدة.";
        return RedirectToAction(nameof(Details), new { id = result.Data!.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var result = await _purchaseInvoiceService.ApproveAsync(id, userId, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم اعتماد الفاتورة: تم تحديث المخزون ورصيد المورد."
            : string.Join(" ", result.Errors);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.CancelPurchaseInvoice)]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        var result = await _purchaseInvoiceService.CancelAsync(id, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "تم إلغاء الفاتورة." : string.Join(" ", result.Errors);
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task PopulateDropdownsAsync(CancellationToken ct)
    {
        var suppliers = await _supplierService.SearchAsync(new PagedRequest { PageSize = 200 }, ct);
        ViewBag.Suppliers = suppliers.Items.Select(s => new SelectListItem(s.Name, s.Id.ToString()));

        var products = await _productService.SearchAsync(new PagedRequest { PageSize = 500 }, ct: ct);
        ViewBag.Products = products.Items.Select(p => new SelectListItem($"{p.Name} ({p.Barcode})", p.Id.ToString()));

        // Base unit (factor 1) + any extra purchase units (e.g. "Carton"), per product, for the item-row unit picker.
        ViewBag.ProductUnitsMap = products.Items.ToDictionary(
            p => p.Id,
            p => new[] { new { unitId = p.UnitId, name = p.UnitName, factor = 1m } }
                .Concat(p.ProductUnits.Select(pu => new { unitId = pu.UnitId, name = pu.UnitName, factor = pu.ConversionFactor }))
                .ToArray());
    }
}
