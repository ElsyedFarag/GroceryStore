namespace GroceryStore.Application.Common;

/// <summary>Standard EAN-13 check-digit math, shared by barcode generation and weight-barcode parsing.</summary>
public static class Ean13Helper
{
    /// <summary>Computes the EAN-13 check digit for the first 12 digits of a barcode.</summary>
    public static int ComputeCheckDigit(string first12Digits)
    {
        if (first12Digits.Length != 12 || !first12Digits.All(char.IsDigit))
            throw new ArgumentException("Expected exactly 12 digits.", nameof(first12Digits));

        var sum = 0;
        for (var i = 0; i < 12; i++)
        {
            var digit = first12Digits[i] - '0';
            sum += (i % 2 == 0) ? digit : digit * 3;
        }

        return (10 - (sum % 10)) % 10;
    }

    /// <summary>True if a 13-digit barcode's trailing check digit matches its first 12 digits.</summary>
    public static bool IsValid(string barcode13)
    {
        if (string.IsNullOrEmpty(barcode13) || barcode13.Length != 13 || !barcode13.All(char.IsDigit))
            return false;

        return ComputeCheckDigit(barcode13[..12]) == barcode13[12] - '0';
    }
}
