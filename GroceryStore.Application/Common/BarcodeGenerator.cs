namespace GroceryStore.Application.Common;

/// <summary>
/// Generates candidate codes for products that don't already have a manufacturer barcode.
/// Uniqueness against existing products is the caller's job (retry with a new candidate on collision).
/// </summary>
public static class BarcodeGenerator
{
    // GS1 reserves the 200-299 prefix range for internal/in-store use, so generated codes can
    // never collide with a real manufacturer's EAN-13. We use "29" specifically so it can't
    // collide with "20" weight barcodes (WeightBarcodeHelper.Prefix) either.
    private const string InternalPrefix = "29";

    /// <summary>A full 13-digit EAN-13 barcode for a normal (non-weight) product.</summary>
    public static string GenerateEan13()
    {
        var body = InternalPrefix + Random.Shared.NextInt64(0, 10_000_000_000).ToString("D10");
        return body + Ean13Helper.ComputeCheckDigit(body);
    }
    /// <summary>A short 5-digit item code, used as Product.Barcode for weight-sold products (see WeightBarcodeHelper).</summary>
    public static string GenerateItemCode()
        => Random.Shared.Next(0, 100_000).ToString("D5");
}
