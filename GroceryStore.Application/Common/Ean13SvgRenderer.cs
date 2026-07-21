using System.Text;

namespace GroceryStore.Application.Common;

/// <summary>
/// Renders a standard EAN-13 barcode as inline SVG markup using the standard GS1 left-odd (L),
/// left-even (G), and right (R) module patterns. Deliberately has no dependency on
/// System.Drawing or any imaging/barcode NuGet package, so — unlike ThermalReceiptRenderer —
/// it works on any OS. Intended for the browser-based barcode label print page: the browser's
/// own print dialog does the actual printing, so any printer the OS knows about (label printer,
/// thermal printer, or plain paper) works without server-side ESC/POS or driver code.
/// </summary>
public static class Ean13SvgRenderer
{
    // Each pattern is 7 modules wide: '1' = black bar, '0' = white space.
    private static readonly string[] LPatterns =
    {
        "0001101", "0011001", "0010011", "0111101", "0100011",
        "0110001", "0101111", "0111011", "0110111", "0001011"
    };

    private static readonly string[] GPatterns =
    {
        "0100111", "0110011", "0011011", "0100001", "0011101",
        "0111001", "0000101", "0010001", "0001001", "0010111"
    };

    private static readonly string[] RPatterns =
    {
        "1110010", "1100110", "1101100", "1000010", "1011100",
        "1001110", "1010000", "1000100", "1001000", "1110100"
    };

    // Which pattern (L or G) each of the 6 left-hand digits uses, keyed by the first digit.
    private static readonly string[] ParityPatterns =
    {
        "LLLLLL", "LLGLGG", "LLGGLG", "LLGGGL", "LGLLGG",
        "LGGLLG", "LGGGLL", "LGLGLG", "LGLGGL", "LGGLGL"
    };

    /// <summary>
    /// Returns SVG markup for a valid 13-digit EAN-13 barcode (correct checksum), or null if the
    /// input isn't one — a 12-digit UPC-A code is accepted too (left-padded with a zero, which is
    /// how EAN-13 scanners already treat UPC-A). Callers should fall back to a text-only label
    /// when this returns null rather than risk printing an unscannable barcode.
    /// </summary>
    public static string? RenderSvg(string? barcode, int moduleWidth = 2, int barHeight = 60)
    {
        barcode = (barcode ?? string.Empty).Trim();

        // UPC-A is EAN-13 with an implicit leading zero.
        if (barcode.Length == 12 && barcode.All(char.IsDigit))
            barcode = "0" + barcode;

        if (!Ean13Helper.IsValid(barcode)) return null;

        var digits = barcode.Select(c => c - '0').ToArray();
        var parity = ParityPatterns[digits[0]];

        var bits = new StringBuilder();
        bits.Append("101"); // start guard

        for (var i = 0; i < 6; i++)
        {
            var digit = digits[i + 1];
            bits.Append(parity[i] == 'L' ? LPatterns[digit] : GPatterns[digit]);
        }

        bits.Append("01010"); // middle guard

        for (var i = 0; i < 6; i++)
            bits.Append(RPatterns[digits[i + 7]]);

        bits.Append("101"); // end guard

        var pattern = bits.ToString();
        var barsWidth = pattern.Length * moduleWidth;
        var textHeight = 16;
        var totalHeight = barHeight + textHeight;

        var sb = new StringBuilder();
        sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {barsWidth} {totalHeight}\" width=\"{barsWidth}\" height=\"{totalHeight}\">");
        sb.Append($"<rect x=\"0\" y=\"0\" width=\"{barsWidth}\" height=\"{totalHeight}\" fill=\"white\"/>");

        for (var i = 0; i < pattern.Length; i++)
        {
            if (pattern[i] != '1') continue;
            sb.Append($"<rect x=\"{i * moduleWidth}\" y=\"0\" width=\"{moduleWidth}\" height=\"{barHeight}\" fill=\"black\"/>");
        }

        sb.Append($"<text x=\"{barsWidth / 2}\" y=\"{barHeight + 12}\" font-family=\"monospace,Consolas,Arial\" font-size=\"12\" text-anchor=\"middle\" letter-spacing=\"1\">{barcode}</text>");
        sb.Append("</svg>");

        return sb.ToString();
    }
}
