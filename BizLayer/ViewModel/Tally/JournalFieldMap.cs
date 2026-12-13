namespace BizLayer.ViewModel.Tally;

public static class JournalFieldMap
{
    public const string VerificationStatus = "Unverified; verify with Tally screenshot.";

    public static IReadOnlyList<TallyFieldMapEntry> Fields { get; } = Array.AsReadOnly(new TallyFieldMapEntry[]
    {
        new("Date", "Journal", 1, "Date", true, "date", "Mandatory"),
        new("Voucher No.", "Journal", 2, "Readonly", false, "voucher number", ""),
        new("Particulars", "Accounts", 3, "Dropdown", true, "ledger", "Mandatory; ledger dropdown"),
        new("Dr / Cr", "Accounts", 4, "Dropdown", true, "dr_cr", "Mandatory"),
        new("Amount", "Accounts", 5, "Amount", true, "amount", "Mandatory"),
        new("Cost Centre", "Accounts", 6, "Dropdown", false, "cost centre", "Hidden unless enabled"),
        new("Narration", "Accounts", 7, "Text", false, "narration", ""),
        new("Total Dr", "Footer", 8, "Readonly", false, "calculated", "Totals must match"),
        new("Total Cr", "Footer", 9, "Readonly", false, "calculated", "Totals must match"),
        new("Difference", "Footer", 10, "Readonly", false, "calculated", "")
    });
}
