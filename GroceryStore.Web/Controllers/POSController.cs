using GroceryStore.Persistence.Identity;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace GroceryStore.Web.Controllers;

[Authorize(Policy = Permissions.SalesManagement)]
public class POSController : Controller
{
    private readonly IProductService _productService;
    private readonly ICustomerService _customerService;
    private readonly ISalesInvoiceService _salesInvoiceService;
    private readonly ICashBoxService _cashBoxService;
    private readonly IShiftService _shiftService;
    private readonly IAppSettingsService _settingsService;
    private readonly UserManager<ApplicationUser> _userManager;

    public POSController(
        IProductService productService,
        ICustomerService customerService,
        ISalesInvoiceService salesInvoiceService,
        ICashBoxService cashBoxService,
        IShiftService shiftService,
        IAppSettingsService settingsService,
        UserManager<ApplicationUser> userManager)
    {
        _productService = productService;
        _customerService = customerService;
        _salesInvoiceService = salesInvoiceService;
        _cashBoxService = cashBoxService;
        _shiftService = shiftService;
        _settingsService = settingsService;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var cashBox = await _cashBoxService.GetMainCashBoxAsync(ct);
        if (cashBox is null)
        {
            TempData["Error"] = "يجب فتح الصندوق أولاً قبل البدء بالبيع.";
            return RedirectToAction("Index", "CashBox");
        }

        var cashierId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var shift = cashierId is null ? null : await _shiftService.GetOpenShiftForCashierAsync(cashierId, ct);
        if (shift is null)
        {
            TempData["Error"] = "يجب فتح وردية أولاً قبل البدء بالبيع.";
            return RedirectToAction("Index", "Shifts");
        }

        return View();
    }

    /// <summary>Live product search for the POS grid (name/barcode), called via fetch() from the page.</summary>
    [HttpGet]
    public async Task<IActionResult> SearchProducts(string? term, CancellationToken ct)
    {
        var result = await _productService.SearchAsync(new PagedRequest { PageSize = 40, SearchTerm = term }, ct: ct);
        var lookup = result.Items.Select(p => new ProductLookupDto(p.Id, p.Name, p.Barcode, p.SellingPrice, p.CurrentStock, p.UnitName));
        return Json(lookup);
    }

    [HttpGet]
    public async Task<IActionResult> SearchCustomers(string? term, CancellationToken ct)
    {
        var result = await _customerService.SearchAsync(new PagedRequest { PageSize = 20, SearchTerm = term }, ct);
        return Json(result.Items.Select(c => new { c.Id, c.Name, c.CurrentBalance }));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout([FromBody] CreateSalesInvoiceDto dto, CancellationToken ct)
    {
        dto.CashierId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(dto.InvoiceNumber))
            dto.InvoiceNumber = $"SINV-{DateTime.UtcNow:yyyyMMddHHmmssfff}";

        var result = await _salesInvoiceService.CheckoutAsync(dto, ct);

        if (!result.Succeeded)
            return BadRequest(new { errors = result.Errors });

        return Ok(new { invoiceId = result.Data!.Id, receiptUrl = Url.Action(nameof(Receipt), new { id = result.Data.Id }) });
    }

    public async Task<IActionResult> Receipt(int id, CancellationToken ct)
    {
        var invoice = await _salesInvoiceService.GetByIdAsync(id, ct);
        if (invoice is null) return NotFound();

        var store = await _settingsService.GetAsync(ct);

        string? cashierName = null;
        if (!string.IsNullOrWhiteSpace(invoice.CashierId))
        {
            var cashier = await _userManager.FindByIdAsync(invoice.CashierId);
            cashierName = cashier?.FullName;
        }

        return View(new ReceiptViewModel { Store = store, Invoice = invoice, CashierName = cashierName });
    }
}
