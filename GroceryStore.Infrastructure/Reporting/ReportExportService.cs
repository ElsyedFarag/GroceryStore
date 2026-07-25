using ClosedXML.Excel;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GroceryStore.Infrastructure.Reporting;

/// <summary>
/// Turns a ReportsExportDto (the same data shown on Reports/Index) into a PDF or an Excel
/// workbook. QuestPDF is used for PDF, ClosedXML for Excel — both are MIT/community-licensed
/// and need no external services.
///
/// Arabic text: PDF rendering defaults to "Tahoma", which ships with every Windows install
/// and has solid Arabic glyph coverage. If you want a nicer typeface (e.g. Cairo, the one
/// used in the web UI), drop the .ttf files into wwwroot/fonts and register them once at
/// startup — see the comment in GroceryStore.Infrastructure.DependencyInjection.
/// </summary>
public class ReportExportService : IReportExportService
{
    private const string PdfFontFamily = "Tahoma";

    static ReportExportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] ExportToPdf(ReportsExportDto data)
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
                col.Item().Text(data.StoreName).FontSize(18).Bold();
                    col.Item().Text($"الفترة من {data.From:yyyy-MM-dd} إلى {data.To:yyyy-MM-dd}").FontSize(10).FontColor(Colors.Grey.Darken1);
                    col.Item().PaddingTop(2).Text($"تاريخ الطباعة: {DateTime.Now:yyyy-MM-dd HH:mm}").FontSize(8).FontColor(Colors.Grey.Medium);
                    col.Item().PaddingTop(6).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                });

                page.Content().PaddingTop(10).Column(col =>
                {
                    col.Spacing(14);

                    col.Item().Element(c => FinancialSummarySection(c, data.FinancialSummary));

                    col.Item().Element(c => Table(c, "المبيعات اليومية",
                        new[] { "التاريخ", "عدد الفواتير", "الإجمالي", "الخصم" },
                        data.DailySales.Select(r => new[] { r.Date.ToString("yyyy-MM-dd"), r.InvoiceCount.ToString(), r.TotalSales.ToString("N2"), r.TotalDiscount.ToString("N2") })));

                    col.Item().Element(c => Table(c, "المبيعات حسب المنتج (أعلى 20)",
                        new[] { "المنتج", "الكمية المباعة", "الإيراد" },
                        data.SalesByProduct.Take(20).Select(r => new[] { r.ProductName, r.QuantitySold.ToString("N2"), r.TotalRevenue.ToString("N2") })));

                    col.Item().Element(c => Table(c, "المبيعات حسب العميل",
                        new[] { "العميل", "عدد الفواتير", "الإجمالي" },
                        data.SalesByCustomer.Select(r => new[] { r.CustomerName, r.InvoiceCount.ToString(), r.TotalPurchased.ToString("N2") })));

                    if (data.CashierPerformance is { Count: > 0 })
                    {
                        col.Item().Element(c => Table(c, "أداء الكاشيرات",
                            new[] { "الكاشير", "عدد الفواتير", "إجمالي المبيعات", "متوسط الفاتورة", "إجمالي الخصومات" },
                            data.CashierPerformance.Select(r => new[]
                            {
                                r.CashierName, r.InvoiceCount.ToString(), r.TotalSales.ToString("N2"),
                                r.AverageInvoiceValue.ToString("N2"), r.TotalDiscountGiven.ToString("N2")
                            })));
                    }

                    col.Item().Element(c => Table(c, "المشتريات حسب المورد",
                        new[] { "المورد", "عدد الفواتير", "الإجمالي" },
                        data.PurchasesBySupplier.Select(r => new[] { r.SupplierName, r.InvoiceCount.ToString(), r.TotalPurchased.ToString("N2") })));

                    col.Item().Element(c => Table(c, "المشتريات حسب التاريخ",
                        new[] { "التاريخ", "عدد الفواتير", "الإجمالي" },
                        data.PurchasesByDate.Select(r => new[] { r.Date.ToString("yyyy-MM-dd"), r.InvoiceCount.ToString(), r.TotalAmount.ToString("N2") })));

                    col.Item().Element(c => Table(c, "المخزون الحالي",
                        new[] { "المنتج", "الصنف", "الكمية", "قيمة المخزون" },
                        data.CurrentStock.Select(r => new[] { r.ProductName, r.CategoryName, r.CurrentStock.ToString("N2"), r.StockValue.ToString("N2") })));

                    col.Item().Element(c => Table(c, "مخزون منخفض",
                        new[] { "المنتج", "الكمية الحالية", "الحد الأدنى" },
                        data.LowStock.Select(r => new[] { r.ProductName, r.CurrentStock.ToString("N2"), r.MinimumStock.ToString("N2") })));
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("صفحة ");
                    x.CurrentPageNumber();
                    x.Span(" من ");
                    x.TotalPages();
                });
            });
        });

        return document.GeneratePdf();
    }

    private static void FinancialSummarySection(QuestPDF.Infrastructure.IContainer container, FinancialSummaryDto s)
    {
        container.Column(col =>
        {
            col.Item().Text("الملخص المالي").FontSize(13).Bold();
            col.Item().PaddingTop(4).Row(row =>
            {
                SummaryBox(row, "إيرادات المبيعات", s.TotalSalesRevenue, Colors.Green.Darken1);
                SummaryBox(row, "تكلفة المشتريات", s.TotalPurchaseCost, Colors.Blue.Darken1);
                SummaryBox(row, "المصروفات", s.TotalExpenses, Colors.Red.Darken1);
                SummaryBox(row, "صافي الربح", s.NetProfit, s.NetProfit >= 0 ? Colors.Green.Darken2 : Colors.Red.Darken2);
            });
        });
    }

    private static void SummaryBox(RowDescriptor row, string label, decimal value, string color)
    {
        row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(8).Column(c =>
        {
            c.Item().Text(label).FontSize(8).FontColor(Colors.Grey.Darken1);
            c.Item().PaddingTop(2).Text(value.ToString("N2")).FontSize(13).Bold().FontColor(color);
        });
    }

    private static void Table(QuestPDF.Infrastructure.IContainer container, string title, string[] headers, IEnumerable<string[]> rows)
    {
        var rowsList = rows.ToList();

        container.Column(col =>
        {
            col.Item().Text(title).FontSize(12).Bold();
            col.Item().PaddingTop(3).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    foreach (var _ in headers) columns.RelativeColumn();
                });

                table.Header(header =>
                {
                    foreach (var h in headers)
                    {
                        header.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text(h).Bold().FontSize(8.5f);
                    }
                });

                if (rowsList.Count == 0)
                {
                    table.Cell().ColumnSpan((uint)headers.Length).Padding(6).AlignCenter()
                        .Text("لا توجد بيانات لهذه الفترة").FontColor(Colors.Grey.Medium).FontSize(8.5f);
                }
                else
                {
                    foreach (var r in rowsList)
                    {
                        foreach (var cell in r)
                        {
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(4).Text(cell).FontSize(8.5f);
                        }
                    }
                }
            });
        });
    }

    public byte[] ExportToExcel(ReportsExportDto data)
    {
        using var workbook = new XLWorkbook();

        AddSummarySheet(workbook, data);
        AddSheet(workbook, "المبيعات اليومية", new[] { "التاريخ", "عدد الفواتير", "الإجمالي", "الخصم" },
            data.DailySales.Select(r => new object[] { r.Date, r.InvoiceCount, r.TotalSales, r.TotalDiscount }));
        AddSheet(workbook, "المبيعات حسب المنتج", new[] { "المنتج", "الكمية المباعة", "الإيراد" },
            data.SalesByProduct.Select(r => new object[] { r.ProductName, r.QuantitySold, r.TotalRevenue }));
        AddSheet(workbook, "المبيعات حسب العميل", new[] { "العميل", "عدد الفواتير", "الإجمالي" },
            data.SalesByCustomer.Select(r => new object[] { r.CustomerName, r.InvoiceCount, r.TotalPurchased }));
        if (data.CashierPerformance is { Count: > 0 })
        {
            AddSheet(workbook, "أداء الكاشيرات", new[] { "الكاشير", "عدد الفواتير", "إجمالي المبيعات", "متوسط الفاتورة", "إجمالي الخصومات" },
                data.CashierPerformance.Select(r => new object[] { r.CashierName, r.InvoiceCount, r.TotalSales, r.AverageInvoiceValue, r.TotalDiscountGiven }));
        }
        AddSheet(workbook, "المشتريات حسب المورد", new[] { "المورد", "عدد الفواتير", "الإجمالي" },
            data.PurchasesBySupplier.Select(r => new object[] { r.SupplierName, r.InvoiceCount, r.TotalPurchased }));
        AddSheet(workbook, "المشتريات حسب التاريخ", new[] { "التاريخ", "عدد الفواتير", "الإجمالي" },
            data.PurchasesByDate.Select(r => new object[] { r.Date, r.InvoiceCount, r.TotalAmount }));
        AddSheet(workbook, "المخزون الحالي", new[] { "المنتج", "الصنف", "الكمية", "قيمة المخزون" },
            data.CurrentStock.Select(r => new object[] { r.ProductName, r.CategoryName, r.CurrentStock, r.StockValue }));
        AddSheet(workbook, "مخزون منخفض", new[] { "المنتج", "الكمية الحالية", "الحد الأدنى" },
            data.LowStock.Select(r => new object[] { r.ProductName, r.CurrentStock, r.MinimumStock }));

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void AddSummarySheet(XLWorkbook workbook, ReportsExportDto data)
    {
        var ws = workbook.Worksheets.Add("الملخص");
        ws.RightToLeft = true;

        ws.Cell(1, 1).Value = data.StoreName;
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 16;

        ws.Cell(2, 1).Value = $"الفترة من {data.From:yyyy-MM-dd} إلى {data.To:yyyy-MM-dd}";
        ws.Cell(3, 1).Value = $"تاريخ الطباعة: {DateTime.Now:yyyy-MM-dd HH:mm}";

        var s = data.FinancialSummary;
        var rows = new (string Label, decimal Value)[]
        {
            ("إيرادات المبيعات", s.TotalSalesRevenue),
            ("تكلفة المشتريات", s.TotalPurchaseCost),
            ("إجمالي الدخل", s.TotalIncome),
            ("المصروفات", s.TotalExpenses),
            ("صافي الربح", s.NetProfit),
        };

        int r = 5;
        ws.Cell(r, 1).Value = "البند";
        ws.Cell(r, 2).Value = "القيمة";
        ws.Range(r, 1, r, 2).Style.Font.Bold = true;
        ws.Range(r, 1, r, 2).Style.Fill.BackgroundColor = XLColor.FromHtml("#E5E9EE");
        r++;

        foreach (var (label, value) in rows)
        {
            ws.Cell(r, 1).Value = label;
            ws.Cell(r, 2).Value = value;
            ws.Cell(r, 2).Style.NumberFormat.Format = "#,##0.00";
            r++;
        }

        ws.Columns().AdjustToContents();
    }

    private static void AddSheet(XLWorkbook workbook, string sheetName, string[] headers, IEnumerable<object[]> rows)
    {
        var ws = workbook.Worksheets.Add(SanitizeSheetName(sheetName));
        ws.RightToLeft = true;

        for (int c = 0; c < headers.Length; c++)
        {
            ws.Cell(1, c + 1).Value = headers[c];
        }
        ws.Range(1, 1, 1, headers.Length).Style.Font.Bold = true;
        ws.Range(1, 1, 1, headers.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#E5E9EE");

        int r = 2;
        foreach (var row in rows)
        {
            for (int c = 0; c < row.Length; c++)
            {
                var cell = ws.Cell(r, c + 1);
                switch (row[c])
                {
                    case DateTime dt:
                        cell.Value = dt;
                        cell.Style.DateFormat.Format = "yyyy-mm-dd";
                        break;
                    case decimal or double or int:
                        cell.Value = Convert.ToDouble(row[c]);
                        cell.Style.NumberFormat.Format = "#,##0.00";
                        break;
                    default:
                        cell.Value = row[c]?.ToString() ?? string.Empty;
                        break;
                }
            }
            r++;
        }

        if (r == 2)
        {
            ws.Cell(2, 1).Value = "لا توجد بيانات لهذه الفترة";
        }

        ws.Columns().AdjustToContents();
        ws.SheetView.FreezeRows(1);
    }

    private static string SanitizeSheetName(string name)
    {
        // Excel sheet names: max 31 chars, no : \ / ? * [ ]
        var invalid = new[] { ':', '\\', '/', '?', '*', '[', ']' };
        var clean = new string(name.Where(c => !invalid.Contains(c)).ToArray());
        return clean.Length > 31 ? clean[..31] : clean;
    }
}
