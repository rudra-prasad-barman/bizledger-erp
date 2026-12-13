using System.Text.RegularExpressions;

namespace BizLayer.Validation;

/// <summary>Format checks for Indian GSTIN and PAN values typed into party / vendor forms.</summary>
public static partial class TaxIdValidator
{
    // 2-digit state code + 10-character PAN + entity number + 'Z' + check character.
    [GeneratedRegex("^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$")]
    private static partial Regex GstinPattern();

    [GeneratedRegex("^[A-Z]{5}[0-9]{4}[A-Z]$")]
    private static partial Regex PanPattern();

    /// <summary>Throws when a non-empty GSTIN or PAN does not have the official format.</summary>
    public static void EnsureValid(string? gstin, string? pan)
    {
        var g = gstin?.Trim().ToUpperInvariant();
        if (!string.IsNullOrEmpty(g) && !GstinPattern().IsMatch(g))
            throw new ArgumentException("GSTIN must be 15 characters like 19ABCDE1234F1Z5.", "Gstin");

        var p = pan?.Trim().ToUpperInvariant();
        if (!string.IsNullOrEmpty(p) && !PanPattern().IsMatch(p))
            throw new ArgumentException("PAN must be 10 characters like ABCDE1234F.", "Pan");
    }
}
