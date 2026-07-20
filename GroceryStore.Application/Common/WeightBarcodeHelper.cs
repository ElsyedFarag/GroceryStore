namespace GroceryStore.Application.Common;

/// <summary>
/// Encodes/decodes "weight barcodes": EAN-13 codes that carry an item's short internal code plus
/// the weighed quantity, in the common in-store scale convention (prefix "20" reserved for
/// internal/store use per GS1) — [20][5-digit item code][5-digit weight in grams][check digit].
/// A product sold by weight stores its 5-digit item code in Product.Barcode; the full 13-digit
/// code below is what actually gets printed on the scale label / scanned at the register.
/// </summary>
public static class WeightBarcodeHelper
{
    public const string Prefix = "20";
    public const int ItemCodeLength = 5;
    public const int WeightDigits = 5; // grams; max 99999g = ~100kg, plenty for retail items

    /// <summary>Attempts to decode a scanned barcode into an item code and weight (kg). False if it isn't a weight barcode.</summary>
    public static bool TryParse(string? barcode, out string itemCode, out decimal weightKg)
    {
        itemCode = string.Empty;
        weightKg = 0;
        barcode = barcode?.Trim() ?? string.Empty;

        if (barcode.Length != 13 || !barcode.All(char.IsDigit)) return false;
        if (!barcode.StartsWith(Prefix, StringComparison.Ordinal)) return false;
        if (!Ean13Helper.IsValid(barcode)) return false;

        itemCode = barcode.Substring(Prefix.Length, ItemCodeLength);
        var weightGrams = int.Parse(barcode.Substring(Prefix.Length + ItemCodeLength, WeightDigits));
        weightKg = weightGrams / 1000m;
        return true;
    }

    /// <summary>Builds a full, scannable 13-digit weight barcode for a given item code and weight (kg).</summary>
    public static string Generate(string itemCode, decimal weightKg)
    {
        itemCode = (itemCode ?? string.Empty).Trim().PadLeft(ItemCodeLength, '0');
        if (itemCode.Length != ItemCodeLength || !itemCode.All(char.IsDigit))
            throw new ArgumentException($"كود الصنف يجب أن يتكون من {ItemCodeLength} أرقام.", nameof(itemCode));

        var grams = (int)Math.Round(weightKg * 1000m, MidpointRounding.AwayFromZero);
        var weightStr = grams.ToString().PadLeft(WeightDigits, '0');
        if (weightStr.Length != WeightDigits)
            throw new ArgumentOutOfRangeException(nameof(weightKg), "الوزن كبير جداً بحيث لا يمكن ترميزه.");

        var first12 = Prefix + itemCode + weightStr;
        return first12 + Ean13Helper.ComputeCheckDigit(first12);
    }
}
