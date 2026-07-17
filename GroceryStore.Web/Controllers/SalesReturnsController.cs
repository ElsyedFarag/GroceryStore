using GroceryStore.Persistence.Identity;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace GroceryStore.Web.Controllers;

[Authorize(Policy = Permissions.SalesManagement)]
public class SalesReturnsController : Controller
{
    private readonly ISalesReturnService _salesReturnService;
    private readonly ISalesInvoiceService _salesInvoiceService;

    public SalesReturnsController(ISalesReturnService salesReturnService, ISalesInvoiceService salesInvoiceService)
    {
        _salesReturnService = salesReturnService;
        _salesInvoiceService = salesInvoiceService;
    }

    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        var result = await _salesReturnService.SearchAsync(new PagedRequest { PageNumber = page, PageSize = 20 }, ct);
        return View(result);
    }

    public async Task<IActionResult> Create(int salesInvoiceId, CancellationToken ct)
    {
        var invoice = await _salesInvoiceService.GetByIdAsync(salesInvoiceId, ct);
        if (invoice is null) return NotFound();

        ViewBag.Invoice = invoice;
        return View(new CreateSalesReturnDto
        {
            ReturnNumber = $"SRET-{DateTime.UtcNow:yyyyMMddHHmmss}",
            SalesInvoiceId = salesInvoiceId,
            Items = invoice.Items.Select(i => new SalesInvoiceItemInputDto { ProductId = i.ProductId, Quantity = 0 }).ToList()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateSalesReturnDto dto, CancellationToken ct)
    {
        dto.Items = dto.Items.Where(i => i.Quantity > 0).ToList();
        if (dto.Items.Count == 0)
        {
            TempData["Error"] = "يجب تحديد كمية لعنصر واحد على الأقل لإرجاعه.";
            return RedirectToAction(nameof(Create), new { salesInvoiceId = dto.SalesInvoiceId });
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var result = await _salesReturnService.CreateAsync(dto, userId, ct);

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم تسجيل مرتجع البيع وتحديث المخزون."
            : string.Join(" ", result.Errors);

        return result.Succeeded
            ? RedirectToAction(nameof(Index))
            : RedirectToAction(nameof(Create), new { salesInvoiceId = dto.SalesInvoiceId });
    }
}
