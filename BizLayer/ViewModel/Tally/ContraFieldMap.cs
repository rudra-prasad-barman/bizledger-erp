namespace BizLayer.ViewModel.Tally;

public static class ContraFieldMap
{
    public const string VerificationStatus = "Unverified; verify with Tally screenshot.";

    public static IReadOnlyList<TallyFieldMapEntry> Fields { get; } = Array.AsReadOnly(new TallyFieldMapEntry[]
    {
        new("Date", "Contra", 1, "Date", true, "date", "Mandatory"),
        new("Voucher No.", "Contra", 2, "Readonly", false, "voucher number", ""),
        new("From Account", "Contra", 3, "Dropdown", true, "cash or bank ledger", "Cash or Bank"),
        new("To Account", "Contra", 4, "Dropdown", true, "cash or bank ledger", "Cash or Bank; must differ from From Account"),
        new("Amount", "Contra", 5, "Amount", true, "amount", "Mandatory"),
        new("Narration", "Contra", 6, "MultiLine", false, "narration", "Bank Deposit defaults From = Cash, To = Bank; Bank Withdrawal defaults From = Bank, To = Cash")
    });
}
