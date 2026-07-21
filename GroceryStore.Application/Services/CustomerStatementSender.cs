using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace GroceryStore.Application.Services;

/// <summary>
/// Builds a customer's account statement PDF (كشف حساب العميل) and sends it to their WhatsApp:
/// a short text summary followed by the full statement as a document attachment. Mirrors
/// InvoiceWhatsAppSender's send-text-then-send-document flow.
/// </summary>
public class CustomerStatementSender : ICustomerStatementSender
{
    private readonly ICustomerService _customerService;
    private readonly IAppSettingsService _settingsService;
    private readonly IInvoicePdfService _pdfService;
    private readonly IWhatsAppService _whatsAppService;
    private readonly ILogger<CustomerStatementSender> _logger;

    public CustomerStatementSender(
        ICustomerService customerService,
        IAppSettingsService settingsService,
        IInvoicePdfService pdfService,
        IWhatsAppService whatsAppService,
        ILogger<CustomerStatementSender> logger)
    {
        _customerService = customerService;
        _settingsService = settingsService;
        _pdfService = pdfService;
        _whatsAppService = whatsAppService;
        _logger = logger;
    }

    public async Task<Result> SendStatementAsync(int customerId, ReportDateRangeDto? range = null, CancellationToken ct = default)
    {
        if (!_whatsAppService.IsEnabled)
            return Result.Failure("لم يتم تفعيل تكامل واتساب من الإعدادات بعد.");

        var customer = await _customerService.GetByIdAsync(customerId, ct);
        if (customer is null)
            return Result.Failure("العميل غير موجود.");

        if (string.IsNullOrWhiteSpace(customer.Phone))
            return Result.Failure("لا يوجد رقم هاتف مسجّل لهذا العميل.");

        var statement = await _customerService.GetStatementAsync(customerId, range, ct);
        var store = await _settingsService.GetAsync(ct);

        var message =
            $"مرحباً {customer.Name}\n" +
            $"كشف حسابك لدى {store.StoreName}\n" +
            $"التاريخ: {DateTime.Now:yyyy-MM-dd}\n\n" +
            $"الرصيد المستحق حالياً: {statement.CurrentBalance:N2}\n\n" +
            "نُرفق لكم كشف الحساب التفصيلي بصيغة PDF.\n" +
            (string.IsNullOrWhiteSpace(store.InvoiceFooterNote) ? "" : store.InvoiceFooterNote);

        var textResult = await _whatsAppService.SendTextAsync(customer.Phone!, message, ct);
        if (!textResult.Succeeded)
        {
            _logger.LogWarning("WhatsApp text message failed for customer statement {CustomerId}: {Errors}", customerId, string.Join(" ", textResult.Errors));
            return textResult;
        }

        byte[] pdfBytes;
        try
        {
            pdfBytes = _pdfService.GenerateCustomerStatementPdf(statement, store);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate statement PDF for customer {CustomerId}.", customerId);
            return Result.Failure($"تم إرسال نص الرسالة، لكن تعذّر توليد ملف PDF: {ex.Message}");
        }

        var fileName = $"كشف-حساب-{customer.Name}.pdf";
        var docResult = await _whatsAppService.SendDocumentAsync(customer.Phone!, $"كشف حساب {customer.Name}", pdfBytes, fileName, ct);

        if (!docResult.Succeeded)
        {
            _logger.LogWarning("WhatsApp document send failed for customer statement {CustomerId}: {Errors}", customerId, string.Join(" ", docResult.Errors));
            return Result.Failure(new[] { "تم إرسال نص الرسالة، لكن فشل إرسال ملف PDF: " }.Concat(docResult.Errors).ToArray());
        }

        _logger.LogInformation("Statement for customer {CustomerId} sent over WhatsApp.", customerId);
        return Result.Success();
    }
}
