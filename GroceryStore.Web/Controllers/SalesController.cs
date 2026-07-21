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
    private readonly IInvoiceWhatsAppSender _whatsAppSender;
    private readonly IInvoicePdfService _invoicePdfService;
    private readonly IAppSettingsService _settingsService;

    public SalesController(
        ISalesInvoiceService salesInvoiceService,
        IInvoiceWhatsAppSender whatsAppSender,
        IInvoicePdfService invoicePdfService,
        IAppSettingsService settingsService)
    {
        _salesInvoiceService = salesInvoiceService;
        _whatsAppSender = whatsAppSender;
        _invoicePdfService = invoicePdfService;
        _settingsService = settingsService;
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

    /// <summary>Manual "إرسال عبر واتساب" button on the invoice details page — reuses the exact
    /// same sender used automatically at checkout, so behavior (and failure messages) match.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendWhatsApp(int id, CancellationToken ct)
    {
        var result = await _whatsAppSender.SendSalesInvoiceAsync(id, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم إرسال الفاتورة إلى واتساب العميل بنجاح."
            : $"فشل إرسال الفاتورة عبر واتساب: {string.Join(" ", result.Errors)}";

        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> DownloadPdf(int id, CancellationToken ct)
    {
        var invoice = await _salesInvoiceService.GetByIdAsync(id, ct);
        if (invoice is null) return NotFound();

        var store = await _settingsService.GetAsync(ct);
        var pdfBytes = _invoicePdfService.GenerateSalesInvoicePdf(invoice, store);

        return File(pdfBytes, "application/pdf", $"{invoice.InvoiceNumber}.pdf");
    }
}

