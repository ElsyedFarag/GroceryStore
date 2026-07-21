using GroceryStore.Application.Common;
using GroceryStore.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace GroceryStore.Application.Services;

public class InvoiceWhatsAppSender : IInvoiceWhatsAppSender
{
    private readonly ISalesInvoiceService _salesInvoiceService;
    private readonly IAppSettingsService _settingsService;
    private readonly IInvoicePdfService _pdfService;
    private readonly IWhatsAppService _whatsAppService;
    private readonly ILogger<InvoiceWhatsAppSender> _logger;

    public InvoiceWhatsAppSender(
        ISalesInvoiceService salesInvoiceService,
        IAppSettingsService settingsService,
        IInvoicePdfService pdfService,
        IWhatsAppService whatsAppService,
        ILogger<InvoiceWhatsAppSender> logger)
    {
        _salesInvoiceService = salesInvoiceService;
        _settingsService = settingsService;
        _pdfService = pdfService;
        _whatsAppService = whatsAppService;
        _logger = logger;
    }

    public async Task<Result> SendSalesInvoiceAsync(int invoiceId, CancellationToken ct = default)
    {
        if (!_whatsAppService.IsEnabled)
            return Result.Failure("لم يتم تفعيل تكامل واتساب من الإعدادات بعد.");

        var invoice = await _salesInvoiceService.GetByIdAsync(invoiceId, ct);
        if (invoice is null)
            return Result.Failure("الفاتورة غير موجودة.");

        if (string.IsNullOrWhiteSpace(invoice.CustomerPhone))
            return Result.Failure("لا يوجد رقم هاتف مسجّل لعميل هذه الفاتورة.");

        var store = await _settingsService.GetAsync(ct);

        var itemsSummary = string.Join("\n", invoice.Items.Select(i =>
            $"• {i.ProductName} × {i.Quantity:0.##} = {i.Total:N2}"));

        var message =
            $"مرحباً {invoice.CustomerName ?? ""}\n" +
            $"فاتورتك من {store.StoreName} رقم {invoice.InvoiceNumber}\n" +
            $"التاريخ: {invoice.Date.ToLocalTime():yyyy-MM-dd HH:mm}\n\n" +
            $"{itemsSummary}\n\n" +
            $"الإجمالي: {invoice.TotalAmount:N2}\n" +
            $"المدفوع: {invoice.PaidAmount:N2}\n" +
            $"المتبقي: {invoice.RemainingAmount:N2}\n\n" +
            "نُرفق لكم نسخة الفاتورة بصيغة PDF.\n" +
            (string.IsNullOrWhiteSpace(store.InvoiceFooterNote) ? "" : store.InvoiceFooterNote);

        var textResult = await _whatsAppService.SendTextAsync(invoice.CustomerPhone!, message, ct);
        if (!textResult.Succeeded)
        {
            _logger.LogWarning("WhatsApp text message failed for invoice {InvoiceNumber}: {Errors}", invoice.InvoiceNumber, string.Join(" ", textResult.Errors));
            return textResult;
        }

        byte[] pdfBytes;
        try
        {
            pdfBytes = _pdfService.GenerateSalesInvoicePdf(invoice, store);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate invoice PDF for invoice {InvoiceNumber}.", invoice.InvoiceNumber);
            return Result.Failure($"تم إرسال نص الفاتورة، لكن تعذّر توليد ملف PDF: {ex.Message}");
        }

        var fileName = $"{invoice.InvoiceNumber}.pdf";
        var docResult = await _whatsAppService.SendDocumentAsync(invoice.CustomerPhone!, $"فاتورة {invoice.InvoiceNumber}", pdfBytes, fileName, ct);

        if (!docResult.Succeeded)
        {
            _logger.LogWarning("WhatsApp document send failed for invoice {InvoiceNumber}: {Errors}", invoice.InvoiceNumber, string.Join(" ", docResult.Errors));
            return Result.Failure(new[] { "تم إرسال نص الفاتورة، لكن فشل إرسال ملف PDF: " }.Concat(docResult.Errors).ToArray());
        }

        _logger.LogInformation("Invoice {InvoiceNumber} sent to customer over WhatsApp.", invoice.InvoiceNumber);
        return Result.Success();
    }
}
