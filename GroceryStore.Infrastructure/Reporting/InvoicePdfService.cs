using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GroceryStore.Infrastructure.Reporting;

/// <summary>
/// Renders a single sales invoice as a one-page A4 PDF — used as the WhatsApp attachment, and
/// available for direct download from the invoice details page. Kept separate from
/// ReportExportService (which renders the multi-section Reports/Index PDF) since this only ever
/// deals with one invoice's worth of data.
/// </summary>
public class InvoicePdfService : IInvoicePdfService
{
    private const string PdfFontFamily = "Tahoma";

    static InvoicePdfService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] GenerateSalesInvoicePdf(SalesInvoiceDto invoice, StoreSettingsDto store)
    {
        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(30);
                page.ContentFromRightToLeft();
                page.DefaultTextStyle(x => x.FontFamily(PdfFontFamily).FontSize(9));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text(store.StoreName).FontSize(16).Bold();
                            if (!string.IsNullOrWhiteSpace(store.StoreAddress))
                                c.Item().Text(store.StoreAddress).FontSize(8).FontColor(Colors.Grey.Darken1);
                            if (!string.IsNullOrWhiteSpace(store.StorePhone))
                                c.Item().Text($"هاتف: {store.StorePhone}").FontSize(8).FontColor(Colors.Grey.Darken1);
                        });

                        row.ConstantItem(180).Column(c =>
                        {
                            c.Item().AlignLeft().Text("فاتورة مبيعات").FontSize(14).Bold();
                            c.Item().AlignLeft().Text($"رقم: {invoice.InvoiceNumber}").FontSize(9);
                            c.Item().AlignLeft().Text($"التاريخ: {invoice.Date.ToLocalTime():yyyy-MM-dd HH:mm}").FontSize(9);
                        });
                    });

                    col.Item().PaddingTop(8).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                });

                page.Content().PaddingTop(12).Column(col =>
                {
                    col.Spacing(12);

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(8).Column(c =>
                        {
                            c.Item().Text("العميل").FontSize(8).FontColor(Colors.Grey.Darken1);
                            c.Item().Text(invoice.CustomerName ?? "عميل نقدي").FontSize(11).Bold();
                        });
                        row.ConstantItem(10);
                        row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(8).Column(c =>
                        {
                            c.Item().Text("طريقة الدفع").FontSize(8).FontColor(Colors.Grey.Darken1);
                            c.Item().Text(invoice.PaymentMethod.ToString()).FontSize(11).Bold();
                        });
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(1);
                        });

                        table.Header(header =>
                        {
                            foreach (var h in new[] { "المنتج", "الكمية", "السعر", "الخصم", "الإجمالي" })
                                header.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text(h).Bold().FontSize(9);
                        });

                        foreach (var item in invoice.Items)
                        {
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(item.ProductName).FontSize(9);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(item.Quantity.ToString("0.##")).FontSize(9);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(item.Price.ToString("N2")).FontSize(9);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(item.Discount.ToString("N2")).FontSize(9);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(item.Total.ToString("N2")).FontSize(9);
                        }
                    });

                    col.Item().AlignLeft().Width(240).Column(c =>
                    {
                        TotalsRow(c, "المجموع الفرعي", invoice.SubTotal);
                        TotalsRow(c, "الخصم", invoice.Discount);
                        TotalsRow(c, "الإجمالي", invoice.TotalAmount, bold: true);
                        TotalsRow(c, "المدفوع", invoice.PaidAmount);
                        TotalsRow(c, "المتبقي", invoice.RemainingAmount, color: invoice.RemainingAmount > 0 ? Colors.Red.Darken1 : Colors.Green.Darken1);
                    });

                    if (!string.IsNullOrWhiteSpace(store.InvoiceFooterNote))
                    {
                        col.Item().PaddingTop(10).AlignCenter().Text(store.InvoiceFooterNote).FontSize(9).FontColor(Colors.Grey.Darken2);
                    }
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("تم الإصدار في ");
                    x.Span(DateTime.Now.ToString("yyyy-MM-dd HH:mm")).FontColor(Colors.Grey.Darken1);
                    x.Span("   -   Powered by Elsayed Farag").FontSize(8).FontColor(Colors.Grey.Lighten1);
                });
            });
        });

        return document.GeneratePdf();
    }

    public byte[] GenerateCustomerStatementPdf(CustomerStatementDto statement, StoreSettingsDto store)
    {
        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(30);
                page.ContentFromRightToLeft();
                page.DefaultTextStyle(x => x.FontFamily(PdfFontFamily).FontSize(9));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text(store.StoreName).FontSize(16).Bold();
                            if (!string.IsNullOrWhiteSpace(store.StoreAddress))
                                c.Item().Text(store.StoreAddress).FontSize(8).FontColor(Colors.Grey.Darken1);
                            if (!string.IsNullOrWhiteSpace(store.StorePhone))
                                c.Item().Text($"هاتف: {store.StorePhone}").FontSize(8).FontColor(Colors.Grey.Darken1);
                        });

                        row.ConstantItem(220).Column(c =>
                        {
                            c.Item().AlignLeft().Text("كشف حساب عميل").FontSize(14).Bold();
                            c.Item().AlignLeft().Text($"العميل: {statement.CustomerName}").FontSize(9);
                            c.Item().AlignLeft().Text($"التاريخ: {DateTime.Now:yyyy-MM-dd}").FontSize(9);
                        });
                    });

                    col.Item().PaddingTop(8).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                });

                page.Content().PaddingTop(12).Column(col =>
                {
                    col.Spacing(12);

                    col.Item().AlignLeft().Width(240).Border(1).BorderColor(Colors.Grey.Lighten2).Padding(8).Column(c =>
                    {
                        c.Item().Text("الرصيد المستحق حالياً").FontSize(8).FontColor(Colors.Grey.Darken1);
                        c.Item().Text(statement.CurrentBalance.ToString("N2"))
                            .FontSize(14).Bold()
                            .FontColor(statement.CurrentBalance > 0 ? Colors.Red.Darken1 : Colors.Green.Darken1);
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(1);
                        });

                        table.Header(header =>
                        {
                            foreach (var h in new[] { "التاريخ", "النوع", "المرجع", "مدين", "دائن", "الرصيد" })
                                header.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text(h).Bold().FontSize(9);
                        });

                        foreach (var line in statement.Lines)
                        {
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(line.Date.ToString("yyyy-MM-dd")).FontSize(9);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(line.TransactionType).FontSize(9);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(line.Reference ?? "-").FontSize(9);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(line.Debit > 0 ? line.Debit.ToString("N2") : "").FontSize(9);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(line.Credit > 0 ? line.Credit.ToString("N2") : "").FontSize(9);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(line.RunningBalance.ToString("N2")).FontSize(9).Bold();
                        }
                    });

                    if (!string.IsNullOrWhiteSpace(store.InvoiceFooterNote))
                    {
                        col.Item().PaddingTop(10).AlignCenter().Text(store.InvoiceFooterNote).FontSize(9).FontColor(Colors.Grey.Darken2);
                    }
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("تم الإصدار في ");
                    x.Span(DateTime.Now.ToString("yyyy-MM-dd HH:mm")).FontColor(Colors.Grey.Darken1);
                    x.Span("   -   Powered by Elsayed Farag").FontSize(8).FontColor(Colors.Grey.Lighten1);
                });
            });
        });

        return document.GeneratePdf();
    }

    private static void TotalsRow(QuestPDF.Fluent.ColumnDescriptor col, string label, decimal value, bool bold = false, string? color = null)
    {
        col.Item().Row(row =>
        {
            var fontSize = bold ? 11 : 9;

            if (bold)
            {
                row.RelativeItem().AlignLeft().Text(label).FontSize(fontSize).Bold();
                var valueText = row.ConstantItem(100).AlignLeft().Text(value.ToString("N2")).FontSize(fontSize).Bold();
                if (color is not null) valueText.FontColor(color);
            }
            else
            {
                row.RelativeItem().AlignLeft().Text(label).FontSize(fontSize);
                var valueText = row.ConstantItem(100).AlignLeft().Text(value.ToString("N2")).FontSize(fontSize);
                if (color is not null) valueText.FontColor(color);
            }
        });
    }
}
