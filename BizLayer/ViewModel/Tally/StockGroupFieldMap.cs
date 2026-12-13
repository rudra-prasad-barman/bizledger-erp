namespace BizLayer.ViewModel.Tally;

public static class StockGroupFieldMap
{
    public const string VerificationStatus = "Unverified; verify with Tally screenshot.";

    public static IReadOnlyList<TallyFieldMapEntry> Fields { get; } = Array.AsReadOnly(new TallyFieldMapEntry[]
    {
        new("Name", "General", 1, "Text", true, "name", "Mandatory"),
        new("Under", "General", 2, "Dropdown", false, "parent stock group", "Primary or another Stock Group")
    });
}
