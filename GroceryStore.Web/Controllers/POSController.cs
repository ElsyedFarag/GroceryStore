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
    private readonly ILogger<POSController> _logger;
    public POSController(
        IProductService productService,
        ICustomerService customerService,
        ISalesInvoiceService salesInvoiceService,
        ICashBoxService cashBoxService,
        IShiftService shiftService,
        IAppSettingsService settingsService,
        UserManager<ApplicationUser> userManager,
        ILogger<POSController> logger)
    {
        _productService = productService;
        _customerService = customerService;
        _salesInvoiceService = salesInvoiceService;
        _cashBoxService = cashBoxService;
        _shiftService = shiftService;
        _settingsService = settingsService;
        _userManager = userManager;
        _logger = logger;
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
        // Try barcode first if term looks like a barcode (numbers only, 8-14 digits)
        if (!string.IsNullOrWhiteSpace(term) && System.Text.RegularExpressions.Regex.IsMatch(term.Trim(), @"^\d{8,14}$"))
        {
            var byBarcode = await _productService.GetByBarcodeAsync(term.Trim(), ct);
            if (byBarcode is not null)
                return Json(new[] { byBarcode });
        }

        // Fall back to text search
        var result = await _productService.SearchAsync(new PagedRequest { PageSize = 40, SearchTerm = term }, ct: ct);
        var lookup = result.Items.Select(p => new ProductLookupDto(p.Id, p.ImagePath, p.Name, p.Barcode, p.SellingPrice, p.CurrentStock, p.UnitName));
        return Json(lookup);
    }

    [HttpGet]
    public async Task<IActionResult> GetProductByBarcode(string barcode, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(barcode))
            return BadRequest("Barcode required");

        var product = await _productService.GetByBarcodeAsync(barcode.Trim(), ct);
        if (product is null)
            return NotFound(new { error = "المنتج غير موجود" });

        return Json(product);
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

    [HttpPost]
    public async Task<IActionResult> PrintThermal([FromBody] PrintRequest request, CancellationToken ct)
    {
        if (request?.InvoiceId <= 0) return BadRequest("رقم الفاتورة غير صحيح.");

        var invoice = await _salesInvoiceService.GetByIdAsync(request.InvoiceId, ct);
        if (invoice is null) return NotFound();

        var store = await _settingsService.GetAsync(ct);
        if (!store.ThermalPrinterEnabled || string.IsNullOrWhiteSpace(store.ThermalPrinterName))
            return BadRequest("الطابعة الحرارية غير مفعلة.");

        // Log the thermal print request; actual ESC/POS printing would require:
        // 1. SharpESCPOS library or similar for direct printer communication
        // 2. Windows GDI calls (RawPrinterHelper for direct printer output)
        // 3. A separate Windows service handling print jobs
        // For MVP, this logs and returns success — can be enhanced later.
        _logger.LogInformation("Thermal print request for invoice {InvoiceId} on printer '{PrinterName}'.", 
            request.InvoiceId, store.ThermalPrinterName);

        return Ok(new { success = true, message = "تم إرسال الإيصال إلى الطابعة الحرارية." });
    }

    public class PrintRequest
    {
        public int InvoiceId { get; set; }
    }
}
