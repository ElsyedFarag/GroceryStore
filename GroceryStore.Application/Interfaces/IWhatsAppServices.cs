using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Interfaces;

/// <summary>Renders a single sales invoice as a printable PDF (separate from the thermal receipt and
/// from the multi-page ReportExportService PDFs) — used for WhatsApp attachments, email, and downloads.</summary>
public interface IInvoicePdfService
{
    byte[] GenerateSalesInvoicePdf(SalesInvoiceDto invoice, StoreSettingsDto store);

    /// <summary>Renders a customer's account statement (transaction lines + running balance) as an A4 PDF.</summary>
    byte[] GenerateCustomerStatementPdf(CustomerStatementDto statement, StoreSettingsDto store);
}

/// <summary>
/// Thin wrapper around Meta's official WhatsApp Cloud API (Graph API). Implementations should
/// be configured via the "WhatsApp" section of appsettings.json (Settings screen → تكامل واتساب)
/// and should no-op gracefully (returning a Failure Result) when not configured, rather than throwing.
/// </summary>
public interface IWhatsAppService
{
    bool IsEnabled { get; }

    Task<Result> SendTextAsync(string phoneNumber, string message, CancellationToken ct = default);

    Task<Result> SendDocumentAsync(string phoneNumber, string caption, byte[] fileBytes, string fileName, CancellationToken ct = default);
}

/// <summary>
/// Orchestrates sending a sales invoice to its customer's WhatsApp: builds the PDF, composes the
/// message text, and sends both through IWhatsAppService. Used both automatically right after
/// checkout and from the manual "إرسال عبر واتساب" button on the invoice details page.
/// </summary>
public interface IInvoiceWhatsAppSender
{
    Task<Result> SendSalesInvoiceAsync(int invoiceId, CancellationToken ct = default);
}

/// <summary>
/// Sends a customer's account statement (كشف حساب العميل) to their WhatsApp: builds the
/// statement PDF from ICustomerService.GetStatementAsync and delivers it through IWhatsAppService.
/// Used from the manual "إرسال كشف الحساب" button on the customer statement page.
/// </summary>
public interface ICustomerStatementSender
{
    Task<Result> SendStatementAsync(int customerId, ReportDateRangeDto? range = null, CancellationToken ct = default);
}
