using GroceryStore.Persistence.Identity;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace GroceryStore.Web.Controllers;

[Authorize(Policy = Permissions.PurchasesManagement)]
public class PurchaseReturnsController : Controller
{
    private readonly IPurchaseReturnService _purchaseReturnService;
    private readonly IPurchaseInvoiceService _purchaseInvoiceService;

    public PurchaseReturnsController(IPurchaseReturnService purchaseReturnService, IPurchaseInvoiceService purchaseInvoiceService)
    {
        _purchaseReturnService = purchaseReturnService;
        _purchaseInvoiceService = purchaseInvoiceService;
    }

    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        var result = await _purchaseReturnService.SearchAsync(new PagedRequest { PageNumber = page, PageSize = 20 }, ct);
        return View(result);
    }

    public async Task<IActionResult> Create(int purchaseInvoiceId, CancellationToken ct)
    {
        var invoice = await _purchaseInvoiceService.GetByIdAsync(purchaseInvoiceId, ct);
        if (invoice is null) return NotFound();

        ViewBag.Invoice = invoice;
        return View(new CreatePurchaseReturnDto
        {
            ReturnNumber = $"PRET-{DateTime.UtcNow:yyyyMMddHHmmss}",
            PurchaseInvoiceId = purchaseInvoiceId,
            Items = invoice.Items.Select(i => new PurchaseInvoiceItemInputDto { ProductId = i.ProductId, Quantity = 0, UnitPrice = i.UnitPrice }).ToList()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreatePurchaseReturnDto dto, CancellationToken ct)
    {
        dto.Items = dto.Items.Where(i => i.Quantity > 0).ToList();
        if (dto.Items.Count == 0)
        {
            TempData["Error"] = "يجب تحديد كمية لعنصر واحد على الأقل لإرجاعه.";
            return RedirectToAction(nameof(Create), new { purchaseInvoiceId = dto.PurchaseInvoiceId });
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var result = await _purchaseReturnService.CreateAsync(dto, userId, ct);

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم تسجيل مرتجع الشراء وتحديث المخزون ورصيد المورد."
            : string.Join(" ", result.Errors);

        return result.Succeeded
            ? RedirectToAction(nameof(Index))
            : RedirectToAction(nameof(Create), new { purchaseInvoiceId = dto.PurchaseInvoiceId });
    }
}
