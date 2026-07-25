using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.Versioning;
using GroceryStore.Application.DTOs;
using GroceryStore.Domain.Enums;

namespace GroceryStore.Infrastructure.Printing;

/// <summary>
/// Renders a sales receipt to a monochrome bitmap with GDI+ instead of sending raw ESC/POS text
/// commands. Reason: thermal printer firmwares only understand isolated Arabic letter forms and
/// don't run a real shaping/bidi algorithm, so Arabic sent as raw text prints as disconnected,
/// wrongly-ordered letters on most hardware — a very common complaint with Arabic POS systems.
/// GDI+'s text layout (Uniscribe under the hood) shapes and orders Arabic correctly for us, so we
/// draw the receipt exactly like <c>Views/POS/Receipt.cshtml</c> does in the browser, then send the
/// result to the printer as a single raster image (ESC/POS "GS v 0"). What's drawn is what prints.
///
/// Windows-only (System.Drawing.Common), matching this project's win-x64 packaging target.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class ThermalReceiptRenderer
{
    private const int Dpi = 203; // standard thermal-printer resolution (dots per inch)
    private const float BlackThreshold = 190f; // luminance below this = printed black dot

    private sealed class Fonts : IDisposable
    {
        public required PrivateFontCollection? Collection;
        public required Font Header;
        public required Font Title;
        public required Font Label;
        public required Font LabelBold;
        public required Font ItemName;
        public required Font ItemDetail;
        public required Font Small;

        public void Dispose()
        {
            Header.Dispose(); Title.Dispose(); Label.Dispose(); LabelBold.Dispose();
            ItemName.Dispose(); ItemDetail.Dispose(); Small.Dispose();
            Collection?.Dispose();
        }
    }

    public static byte[] RenderReceipt(SalesInvoiceDto invoice, StoreSettingsDto store, string? cashierName, string webRootPath)
    {
        int widthPx = MmToPx(store.PrinterPageWidthMm) / 8 * 8; // must be a multiple of 8 for 1bpp packing
        if (widthPx < 64) widthPx = 64;
        int marginPx = MmToPx(Math.Max(store.PrinterLeftMarginMm, store.PrinterRightMarginMm));
        int contentX = marginPx;
        int contentWidth = widthPx - marginPx * 2;

        using var fonts = LoadFonts(webRootPath);

        // Oversized working canvas — trimmed to the actual content height once we know it.
        int workingHeight = 700 + invoice.Items.Count * 100;
        using var working = new Bitmap(widthPx, workingHeight, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(working);
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Color.White);

        float y = 14;

        if (!string.IsNullOrWhiteSpace(store.StoreName))
            y = DrawCentered(g, fonts.Header, store.StoreName, widthPx, y);
        if (!string.IsNullOrWhiteSpace(store.StoreAddress))
            y = DrawCentered(g, fonts.Small, store.StoreAddress!, widthPx, y);
        var contactParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(store.StorePhone)) contactParts.Add("هاتف: " + store.StorePhone);
        if (!string.IsNullOrWhiteSpace(store.StoreEmail)) contactParts.Add(store.StoreEmail!);
        if (contactParts.Count > 0)
            y = DrawCentered(g, fonts.Small, string.Join(" | ", contactParts), widthPx, y);
        if (!string.IsNullOrWhiteSpace(store.TaxNumber))
            y = DrawCentered(g, fonts.Small, "الرقم الضريبي: " + store.TaxNumber, widthPx, y);

        y += 6;
        y = DrawDivider(g, widthPx, y, solid: true);
        y = DrawCentered(g, fonts.Title, "فاتورة مبيعات", widthPx, y);
        y += 6;

        y = DrawKeyValue(g, fonts.Label, fonts.LabelBold, "رقم الفاتورة", invoice.InvoiceNumber, contentX, contentWidth, y);
        y = DrawKeyValue(g, fonts.Label, fonts.LabelBold, "التاريخ", invoice.Date.ToLocalTime().ToString("yyyy-MM-dd HH:mm"), contentX, contentWidth, y);
        y = DrawKeyValue(g, fonts.Label, fonts.LabelBold, "العميل", invoice.CustomerName ?? "عميل نقدي", contentX, contentWidth, y);
        if (!string.IsNullOrWhiteSpace(cashierName))
            y = DrawKeyValue(g, fonts.Label, fonts.LabelBold, "الكاشير", cashierName!, contentX, contentWidth, y);
        y = DrawKeyValue(g, fonts.Label, fonts.LabelBold, "طريقة الدفع", PaymentMethodArabic(invoice.PaymentMethod), contentX, contentWidth, y);

        y = DrawDivider(g, widthPx, y, solid: false);

        foreach (var item in invoice.Items)
        {
            y = DrawRtl(g, fonts.ItemName, Brushes.Black, item.ProductName, contentX, contentWidth, y, StringAlignment.Near);
            var detail = $"{item.Quantity:0.##} × {item.Price:0.00}";
            y = DrawItemDetailRow(g, fonts.ItemDetail, detail, item.Total.ToString("0.00"), contentX, contentWidth, y);
            y += 4;
        }

        y = DrawDivider(g, widthPx, y, solid: false);

        y = DrawTotalRow(g, fonts.Label, fonts.LabelBold, "المجموع الفرعي", invoice.SubTotal.ToString("0.00"), contentX, contentWidth, y, big: false);
        if (invoice.Discount > 0)
            y = DrawTotalRow(g, fonts.Label, fonts.LabelBold, "الخصم", "-" + invoice.Discount.ToString("0.00"), contentX, contentWidth, y, big: false);
        if (invoice.TaxAmount > 0)
            y = DrawTotalRow(g, fonts.Label, fonts.LabelBold, "شامل ضريبة ق.م.", invoice.TaxAmount.ToString("0.00"), contentX, contentWidth, y, big: false);

        y += 4;
        y = DrawDivider(g, widthPx, y, solid: true);
        y = DrawTotalRow(g, fonts.LabelBold, fonts.Title, "الإجمالي المستحق", invoice.TotalAmount.ToString("0.00"), contentX, contentWidth, y, big: true);
        y = DrawDivider(g, widthPx, y, solid: true);
        y += 2;

        y = DrawTotalRow(g, fonts.Label, fonts.LabelBold, "المدفوع", invoice.PaidAmount.ToString("0.00"), contentX, contentWidth, y, big: false);
        if (invoice.RemainingAmount > 0)
            y = DrawTotalRow(g, fonts.Label, fonts.LabelBold, "المتبقي", invoice.RemainingAmount.ToString("0.00"), contentX, contentWidth, y, big: false);

        y += 8;
        y = DrawCentered(g, fonts.Small, invoice.RemainingAmount > 0 ? "غير مسدد بالكامل" : "مسدد بالكامل", widthPx, y);

        y = DrawDivider(g, widthPx, y, solid: false);

        if (!string.IsNullOrWhiteSpace(store.InvoiceFooterNote))
            y = DrawCentered(g, fonts.LabelBold, store.InvoiceFooterNote!, widthPx, y);

        y = DrawCentered(g, fonts.Small, $"تمت الطباعة: {DateTime.Now:yyyy-MM-dd HH:mm}", widthPx, y);
        y = DrawCentered(g, fonts.Small, "Powered by Elsayed Farag", widthPx, y);
        y += 24;

        int finalHeight = Math.Min((int)Math.Ceiling(y), workingHeight);
        using var final = new Bitmap(widthPx, finalHeight, PixelFormat.Format32bppArgb);
        using (var fg = Graphics.FromImage(final))
        {
            fg.Clear(Color.White);
            fg.DrawImage(working, new Rectangle(0, 0, widthPx, finalHeight), new Rectangle(0, 0, widthPx, finalHeight), GraphicsUnit.Pixel);
        }

        return PackMonochrome(final);
    }

    /// <summary>Renders a short test slip used by the Settings screen's "طباعة تجريبية" button, so a
    /// cashier can confirm the printer connection/margins are correct without needing a real sale.</summary>
    public static byte[] RenderTestSlip(StoreSettingsDto store, string webRootPath)
    {
        int widthPx = MmToPx(store.PrinterPageWidthMm) / 8 * 8;
        if (widthPx < 64) widthPx = 64;

        using var fonts = LoadFonts(webRootPath);
        using var working = new Bitmap(widthPx, 400, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(working);
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Color.White);

        float y = 14;
        y = DrawCentered(g, fonts.Header, store.StoreName, widthPx, y);
        y += 6;
        y = DrawDivider(g, widthPx, y, solid: true);
        y = DrawCentered(g, fonts.Title, "طباعة تجريبية", widthPx, y);
        y = DrawDivider(g, widthPx, y, solid: false);
        y = DrawCentered(g, fonts.Label, $"عرض الورق: {store.PrinterPageWidthMm} مم", widthPx, y);
        y = DrawCentered(g, fonts.Label, $"نوع الاتصال: {(store.PrinterConnectionType == "Network" ? "شبكة (" + store.PrinterIpAddress + ":" + store.PrinterPort + ")" : "Windows (" + store.ThermalPrinterName + ")")}", widthPx, y);
        y = DrawCentered(g, fonts.Label, $"التاريخ: {DateTime.Now:yyyy-MM-dd HH:mm:ss}", widthPx, y);
        y = DrawDivider(g, widthPx, y, solid: false);
        y = DrawCentered(g, fonts.LabelBold, "إذا وصلك هذا الإيصال بشكل صحيح", widthPx, y);
        y = DrawCentered(g, fonts.LabelBold, "فإعدادات الطابعة تعمل بنجاح ✓", widthPx, y);
        y += 20;

        int finalHeight = Math.Min((int)Math.Ceiling(y), working.Height);
        using var final = new Bitmap(widthPx, finalHeight, PixelFormat.Format32bppArgb);
        using (var fg = Graphics.FromImage(final))
        {
            fg.Clear(Color.White);
            fg.DrawImage(working, new Rectangle(0, 0, widthPx, finalHeight), new Rectangle(0, 0, widthPx, finalHeight), GraphicsUnit.Pixel);
        }

        return PackMonochrome(final);
    }

    // ---- layout helpers -------------------------------------------------

    private static float DrawCentered(Graphics g, Font font, string text, int widthPx, float y)
    {
        using var format = RtlFormat(StringAlignment.Center);
        var size = g.MeasureString(text, font, widthPx, format);
        g.DrawString(text, font, Brushes.Black, new RectangleF(0, y, widthPx, size.Height + 4), format);
        return y + size.Height + 2;
    }

    /// <summary>Right-aligned Arabic label on the right, bold Arabic value on the left of the same line
    /// (mirrors the receipt's HTML `meta-table`: label right, value left).</summary>
    private static float DrawKeyValue(Graphics g, Font labelFont, Font valueFont, string label, string value, int x, int width, float y)
    {
        using var rightFmt = RtlFormat(StringAlignment.Far);   // Far = left edge, when RTL
        using var leftFmt = RtlFormat(StringAlignment.Near);   // Near = right edge, when RTL
        var labelSize = g.MeasureString(label, labelFont);
        var valueSize = g.MeasureString(value, valueFont);
        float lineHeight = Math.Max(labelSize.Height, valueSize.Height);

        g.DrawString(label, labelFont, Brushes.DimGray, new RectangleF(x, y, width, lineHeight + 4), leftFmt);
        g.DrawString(value, valueFont, Brushes.Black, new RectangleF(x, y, width, lineHeight + 4), rightFmt);
        return y + lineHeight + 3;
    }

    private static float DrawItemDetailRow(Graphics g, Font font, string qtyPrice, string total, int x, int width, float y)
    {
        using var rightFmt = RtlFormat(StringAlignment.Far);
        using var leftFmt = RtlFormat(StringAlignment.Near);
        var h = g.MeasureString(qtyPrice, font).Height;

        g.DrawString(qtyPrice, font, Brushes.DimGray, new RectangleF(x, y, width, h + 4), leftFmt);
        g.DrawString(total, font, Brushes.Black, new RectangleF(x, y, width, h + 4), rightFmt);
        return y + h + 2;
    }

    private static float DrawTotalRow(Graphics g, Font labelFont, Font valueFont, string label, string value, int x, int width, float y, bool big)
    {
        using var rightFmt = RtlFormat(StringAlignment.Far);
        using var leftFmt = RtlFormat(StringAlignment.Near);
        var h = Math.Max(g.MeasureString(label, labelFont).Height, g.MeasureString(value, valueFont).Height);

        g.DrawString(label, labelFont, Brushes.Black, new RectangleF(x, y, width, h + 6), leftFmt);
        g.DrawString(value, valueFont, Brushes.Black, new RectangleF(x, y, width, h + 6), rightFmt);
        return y + h + (big ? 8 : 3);
    }

    private static float DrawRtl(Graphics g, Font font, Brush brush, string text, int x, int width, float y, StringAlignment align)
    {
        using var fmt = RtlFormat(align);
        var size = g.MeasureString(text, font, width, fmt);
        g.DrawString(text, font, brush, new RectangleF(x, y, width, size.Height + 4), fmt);
        return y + size.Height + 2;
    }

    private static float DrawDivider(Graphics g, int widthPx, float y, bool solid)
    {
        y += 4;
        using var pen = new Pen(Color.Black, solid ? 2f : 1f);
        if (solid)
        {
            g.DrawLine(pen, 4, y, widthPx - 4, y);
        }
        else
        {
            const int dash = 6, gap = 5;
            for (float dx = 4; dx < widthPx - 4; dx += dash + gap)
                g.DrawLine(pen, dx, y, Math.Min(dx + dash, widthPx - 4), y);
        }
        return y + 8;
    }

    private static StringFormat RtlFormat(StringAlignment align) => new(StringFormatFlags.DirectionRightToLeft)
    {
        Alignment = align,
        Trimming = StringTrimming.None,
        FormatFlags = StringFormatFlags.DirectionRightToLeft | StringFormatFlags.NoWrap
    };

    private static string PaymentMethodArabic(PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => "نقدي",
        PaymentMethod.Credit => "آجل",
        PaymentMethod.Partial => "دفع جزئي",
        _ => method.ToString()
    };

    private static int MmToPx(int mm) => (int)Math.Round(mm / 25.4 * Dpi);

    // ---- fonts ------------------------------------------------------------

    private static Fonts LoadFonts(string webRootPath)
    {
        PrivateFontCollection? collection = null;
        FontFamily? family = null;

        try
        {
            var cairoDir = Path.Combine(webRootPath, "fonts", "Cairo");
            var regular = Path.Combine(cairoDir, "Cairo-Regular.ttf");
            var bold = Path.Combine(cairoDir, "Cairo-Bold.ttf");
            if (File.Exists(regular) && File.Exists(bold))
            {
                collection = new PrivateFontCollection();
                collection.AddFontFile(regular);
                collection.AddFontFile(bold);
                family = collection.Families[0];
            }
        }
        catch
        {
            // Fall through to a system font — a missing/unreadable custom font file must never
            // break receipt printing.
            collection?.Dispose();
            collection = null;
            family = null;
        }

        // "Tahoma" ships with every Windows install and reads Arabic correctly — same safe
        // fallback already used by ReportExportService for PDF exports.
        family ??= new FontFamily("Tahoma");

        return new Fonts
        {
            Collection = collection,
            Header = new Font(family, 15f, FontStyle.Bold),
            Title = new Font(family, 12.5f, FontStyle.Bold),
            Label = new Font(family, 9.5f, FontStyle.Regular),
            LabelBold = new Font(family, 9.5f, FontStyle.Bold),
            ItemName = new Font(family, 10.5f, FontStyle.Bold),
            ItemDetail = new Font(family, 9f, FontStyle.Regular),
            Small = new Font(family, 8.5f, FontStyle.Regular)
        };
    }

    // ---- 1bpp packing -------------------------------------------------

    private static byte[] PackMonochrome(Bitmap bmp)
    {
        int width = bmp.Width, height = bmp.Height;
        int widthBytes = width / 8;
        var packed = new byte[widthBytes * height];

        var data = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            unsafe
            {
                for (int row = 0; row < height; row++)
                {
                    byte* rowPtr = (byte*)data.Scan0 + row * data.Stride;
                    for (int col = 0; col < width; col++)
                    {
                        byte b = rowPtr[col * 4 + 0];
                        byte gr = rowPtr[col * 4 + 1];
                        byte r = rowPtr[col * 4 + 2];
                        float luminance = 0.299f * r + 0.587f * gr + 0.114f * b;
                        if (luminance < BlackThreshold)
                            packed[row * widthBytes + col / 8] |= (byte)(0x80 >> (col % 8));
                    }
                }
            }
        }
        finally
        {
            bmp.UnlockBits(data);
        }

        return EscPos.RasterImage(widthBytes, height, packed);
    }
}
