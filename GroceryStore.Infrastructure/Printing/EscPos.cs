namespace GroceryStore.Infrastructure.Printing;

/// <summary>
/// Minimal raw ESC/POS command bytes for 58/80mm thermal receipt printers. Sticks to the small,
/// near-universal subset supported by virtually every Epson-TM-T20-compatible clone (Xprinter,
/// Gprinter, Zjiang, Rongta, etc.): init, raster image, feed, cut, and cash-drawer kick.
///
/// We deliberately do NOT send Arabic text as raw ESC/POS text commands — printer firmwares only
/// understand isolated Arabic letter forms and don't run a real shaping/bidi algorithm, so text
/// sent that way prints as disconnected, wrongly-ordered letters on most hardware. Instead,
/// <see cref="ThermalReceiptRenderer"/> draws the whole receipt with GDI+ (which *does* do correct
/// Arabic shaping/RTL layout) into a monochrome bitmap, and we print that bitmap using the
/// "GS v 0" raster image command below — what you see rendered is exactly what prints.
/// </summary>
internal static class EscPos
{
    private const byte ESC = 0x1B;
    private const byte GS = 0x1D;

    /// <summary>ESC @ — resets the printer to its power-on state before each job.</summary>
    public static byte[] Init() => [ESC, 0x40];

    /// <summary>ESC d n — feeds n lines of blank paper (used after the raster image, before cutting).</summary>
    public static byte[] FeedLines(int n) => [ESC, 0x64, (byte)Math.Clamp(n, 0, 255)];

    /// <summary>GS V 1 — partial cut (leaves a small tab so the receipt doesn't fall), the common choice for POS.</summary>
    public static byte[] CutPartial() => [GS, 0x56, 0x01];

    /// <summary>ESC p m t1 t2 — the standard drawer-kick pulse (pin 2), sent through the printer's
    /// RJ11 drawer-kick port on stores that wire the cash drawer through the printer.</summary>
    public static byte[] OpenCashDrawer() => [ESC, 0x70, 0x00, 0x19, 0xFA];

    /// <summary>
    /// GS v 0 — prints a monochrome raster image. <paramref name="widthBytes"/> is the image width
    /// in bytes (pixels / 8, must already be padded to a multiple of 8 px), <paramref name="heightPx"/>
    /// is the height in pixels, and <paramref name="packedBits"/> is the 1-bpp row-major pixel data
    /// (1 = black dot), already packed 8 pixels/byte.
    /// </summary>
    public static byte[] RasterImage(int widthBytes, int heightPx, byte[] packedBits)
    {
        var header = new byte[]
        {
            GS, 0x76, 0x30, 0x00,                       // GS v 0, m=0 (normal density)
            (byte)(widthBytes & 0xFF), (byte)(widthBytes >> 8 & 0xFF),   // xL, xH (width in bytes)
            (byte)(heightPx & 0xFF), (byte)(heightPx >> 8 & 0xFF)        // yL, yH (height in dots)
        };

        var result = new byte[header.Length + packedBits.Length];
        Buffer.BlockCopy(header, 0, result, 0, header.Length);
        Buffer.BlockCopy(packedBits, 0, result, header.Length, packedBits.Length);
        return result;
    }
}
