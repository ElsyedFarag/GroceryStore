using GroceryStore.Persistence.Identity;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Application.Settings;
using GroceryStore.Domain.Enums;
using GroceryStore.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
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
    private readonly IThermalPrinterService _thermalPrinterService;
    private readonly IInvoiceWhatsAppSender _whatsAppSender;
    private readonly IOutboxService _outboxService;
    private readonly ILoyaltyService _loyaltyService;
    private readonly LoyaltyOptions _loyaltyOptions;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<POSController> _logger;
    public POSController(
        IProductService productService,
        ICustomerService customerService,
        ISalesInvoiceService salesInvoiceService,
        ICashBoxService cashBoxService,
        IShiftService shiftService,
        IAppSettingsService settingsService,
        IThermalPrinterService thermalPrinterService,
        IInvoiceWhatsAppSender whatsAppSender,
        IOutboxService outboxService,
        ILoyaltyService loyaltyService,
        IOptionsSnapshot<LoyaltyOptions> loyaltyOptions,
        UserManager<ApplicationUser> userManager,
        ILogger<POSController> logger)
    {
        _productService = productService;
        _customerService = customerService;
        _salesInvoiceService = salesInvoiceService;
        _cashBoxService = cashBoxService;
        _shiftService = shiftService;
        _settingsService = settingsService;
        _thermalPrinterService = thermalPrinterService;
        _whatsAppSender = whatsAppSender;
        _outboxService = outboxService;
        _loyaltyService = loyaltyService;
        _loyaltyOptions = loyaltyOptions.Value;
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
        var results = await _productService.SearchLookupAsync(term, 40, ct);
        return Json(results);
    }

    [HttpGet]
    public async Task<IActionResult> GetProductByBarcode(string barcode, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(barcode))
            return BadRequest("الباركود مطلوب");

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

    /// <summary>Loyalty snapshot for the customer picked in the POS cart — balance, whether they're
    /// enrolled, and the program's current redemption rules — so the cashier can offer a points
    /// discount at checkout. Called via fetch() whenever the customer dropdown changes.</summary>
    [HttpGet]
    public async Task<IActionResult> GetCustomerLoyalty(int customerId, CancellationToken ct)
    {
        if (!_loyaltyOptions.Enabled)
            return Json(new { enabled = false });

        var account = await _loyaltyService.GetAccountAsync(customerId, ct);
        if (account is null || !account.IsActive)
            return Json(new { enabled = true, isEnrolled = false });

        return Json(new
        {
            enabled = true,
            isEnrolled = true,
            pointsBalance = account.PointsBalance,
            currencyPerPoint = _loyaltyOptions.CurrencyPerPoint,
            minimumPointsToRedeem = _loyaltyOptions.MinimumPointsToRedeem
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("checkout")]
    public async Task<IActionResult> Checkout([FromBody] CreateSalesInvoiceDto dto, CancellationToken ct)
    {
        dto.CashierId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(dto.InvoiceNumber))
            dto.InvoiceNumber = $"SINV-{DateTime.UtcNow:yyyyMMddHHmmssfff}";

        var result = await _salesInvoiceService.CheckoutAsync(dto, ct);

        if (!result.Succeeded)
            return BadRequest(new { errors = result.Errors });

        // Fire the automatic WhatsApp send (Settings → واتساب → إرسال تلقائي بعد كل عملية بيع).
        // Never let a WhatsApp failure roll back or fail an otherwise-successful sale — it's
        // best-effort and can always be retried from the invoice's "إرسال عبر واتساب" button.
        bool? whatsAppSent = null;
        try
        {
            var store = await _settingsService.GetAsync(ct);
            if (store.WhatsAppSendOnCheckout)
            {
                var sendResult = await _whatsAppSender.SendSalesInvoiceAsync(result.Data!.Id, ct);
                whatsAppSent = sendResult.Succeeded;
                if (!sendResult.Succeeded)
                {
                    var errorText = string.Join(" ", sendResult.Errors);
                    _logger.LogWarning("Automatic WhatsApp send failed for invoice {InvoiceId}: {Errors}", result.Data!.Id, errorText);

                    // Queue it for automatic retry (OutboxDispatcherJob) rather than relying on the
                    // cashier to remember to hit "إرسال عبر واتساب" manually once the connection is back —
                    // this is the common case when the failure is simply "no internet at checkout".
                    await _outboxService.EnqueueAsync(OutboxMessageType.WhatsAppInvoice, result.Data!.Id, errorText, ct);
                }
            }
        }
        catch (Exception ex)
        {
            whatsAppSent = false;
            _logger.LogError(ex, "Automatic WhatsApp send threw for invoice {InvoiceId}.", result.Data!.Id);
            await _outboxService.EnqueueAsync(OutboxMessageType.WhatsAppInvoice, result.Data!.Id, ex.Message, ct);
        }

        return Ok(new { invoiceId = result.Data!.Id, receiptUrl = Url.Action(nameof(Receipt), new { id = result.Data.Id }), whatsAppSent });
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
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("checkout")]
    public async Task<IActionResult> PrintThermal([FromBody] PrintRequest request, CancellationToken ct)
    {
        if (request is null || request.InvoiceId <= 0) return BadRequest("رقم الفاتورة غير صحيح.");

        var invoice = await _salesInvoiceService.GetByIdAsync(request.InvoiceId, ct);
        if (invoice is null) return NotFound();

        string? cashierName = null;
        if (!string.IsNullOrWhiteSpace(invoice.CashierId))
        {
            var cashier = await _userManager.FindByIdAsync(invoice.CashierId);
            cashierName = cashier?.FullName;
        }

        var result = await _thermalPrinterService.PrintReceiptAsync(invoice, cashierName, ct);
        if (!result.Succeeded)
            return BadRequest(new { errors = result.Errors });

        return Ok(new { success = true, message = "تم إرسال الإيصال إلى الطابعة الحرارية." });
    }

    /// <summary>Kicks the cash drawer open through the receipt printer's drawer port, without printing
    /// anything — used by a standalone "فتح الدرج" button on the POS screen (e.g. for cash refunds
    /// or opening the till at the start of a shift).</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("checkout")]
    public async Task<IActionResult> OpenCashDrawer(CancellationToken ct)
    {
        var result = await _thermalPrinterService.OpenCashDrawerAsync(ct);
        if (!result.Succeeded)
            return BadRequest(new { errors = result.Errors });

        return Ok(new { success = true });
    }

    public class PrintRequest
    {
        public int InvoiceId { get; set; }
    }
}
