namespace BizLayer.ViewModel.Tally;

public static class GroupCreationFieldMap
{
    public const string VerificationStatus = "Unverified; verify with Tally screenshot.";

    public static IReadOnlyList<TallyFieldMapEntry> Fields { get; } = Array.AsReadOnly(new TallyFieldMapEntry[]
    {
        new("Name", "General", 1, "Text", true, "name", "Mandatory"),
        new("Under", "General", 2, "Dropdown", true, "parent group", "Groups; primary groups first"),
        new("Nature of Group", "General", 3, "Readonly", false, "parent group", "From parent"),
        new("Affects Gross Profit", "General", 4, "Dropdown", false, "affects_gross_profit", "Yes/No")
    });
}
