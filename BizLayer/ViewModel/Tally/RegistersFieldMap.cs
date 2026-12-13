namespace BizLayer.ViewModel.Tally;

public static class RegistersFieldMap
{
    public const string VerificationStatus = "Unverified; verify with Tally screenshot.";

    public static IReadOnlyList<TallyFieldMapEntry> Fields { get; } = Array.AsReadOnly(new TallyFieldMapEntry[]
    {
        new("Date", "Register", 1, "Readonly", false, "voucher date", ""),
        new("Particulars", "Register", 2, "Readonly", false, "ledger or stock item", ""),
        new("Voucher Type", "Register", 3, "Readonly", false, "voucher type", ""),
        new("Voucher No.", "Register", 4, "Readonly", false, "voucher number", ""),
        new("Amount (Debit)", "Register", 5, "Readonly", false, "debit amount", "Totals at bottom"),
        new("Amount (Credit)", "Register", 6, "Readonly", false, "credit amount", "Totals at bottom")
    });
}
