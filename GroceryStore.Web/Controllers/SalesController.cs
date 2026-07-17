using GroceryStore.Persistence.Identity;
using GroceryStore.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using GroceryStore.Application.Interfaces;

namespace GroceryStore.Web.Controllers;

[Authorize(Policy = Permissions.SalesManagement)]
public class SalesController : Controller
{
    private readonly ISalesInvoiceService _salesInvoiceService;

    public SalesController(ISalesInvoiceService salesInvoiceService)
    {
        _salesInvoiceService = salesInvoiceService;
    }

    public async Task<IActionResult> Index(string? search, int page = 1, CancellationToken ct = default)
    {
        var result = await _salesInvoiceService.SearchAsync(new PagedRequest { PageNumber = page, PageSize = 20, SearchTerm = search }, ct: ct);
        ViewBag.Search = search;
        return View(result);
    }

    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var invoice = await _salesInvoiceService.GetByIdAsync(id, ct);
        return invoice is null ? NotFound() : View(invoice);
    }
}
