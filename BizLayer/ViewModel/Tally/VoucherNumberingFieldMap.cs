namespace BizLayer.ViewModel.Tally;

public static class VoucherNumberingFieldMap
{
    public const string VerificationStatus = "Unverified; verify with Tally screenshot.";

    public static IReadOnlyList<TallyFieldMapEntry> Fields { get; } = Array.AsReadOnly(new TallyFieldMapEntry[]
    {
        new("Voucher Type", "Voucher Numbering", 1, "Readonly", false, "voucher type", "Voucher types only"),
        new("Prefix", "Voucher Numbering", 2, "Text", false, "prefix", ""),
        new("Next Number", "Voucher Numbering", 3, "Number", false, "next number", ""),
        new("Width (digits)", "Voucher Numbering", 4, "Number", false, "width", "Digits")
    });
}
