namespace BizLayer.ViewModel.Tally;

public static class StockJournalFieldMap
{
    public const string VerificationStatus = "Unverified; verify with Tally screenshot.";

    public static IReadOnlyList<TallyFieldMapEntry> Fields { get; } = Array.AsReadOnly(new TallyFieldMapEntry[]
    {
        new("Date", "Stock Journal", 1, "Date", true, "date", "Mandatory"),
        new("Voucher No.", "Stock Journal", 2, "Readonly", false, "voucher number", ""),
        new("Type", "Stock Journal", 3, "Readonly", false, "source or destination", "Source / Destination"),
        new("Particulars", "Source (items going out)", 4, "Dropdown", true, "stock item", "Mandatory"),
        new("Quantity", "Source (items going out)", 5, "Quantity", true, "quantity", "Mandatory"),
        new("Rate", "Source (items going out)", 6, "Rate", false, "rate", ""),
        new("Amount", "Source (items going out)", 7, "Amount", false, "amount", ""),
        new("Particulars", "Destination (items coming in)", 8, "Dropdown", true, "stock item", "Mandatory"),
        new("Quantity", "Destination (items coming in)", 9, "Quantity", true, "quantity", "Mandatory"),
        new("Rate", "Destination (items coming in)", 10, "Rate", false, "rate", ""),
        new("Amount", "Destination (items coming in)", 11, "Amount", false, "amount", ""),
        new("Godown", "Stock Journal", 12, "Dropdown", false, "godown", "Only when Maintain Godowns is enabled"),
        new("Narration", "Stock Journal", 13, "MultiLine", false, "narration", "")
    });
}
