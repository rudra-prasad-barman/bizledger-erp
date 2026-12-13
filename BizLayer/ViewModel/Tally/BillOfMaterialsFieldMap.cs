namespace BizLayer.ViewModel.Tally;

public static class BillOfMaterialsFieldMap
{
    public const string VerificationStatus = "Unverified; verify with Tally screenshot.";

    public static IReadOnlyList<TallyFieldMapEntry> Fields { get; } = Array.AsReadOnly(new TallyFieldMapEntry[]
    {
        new("Finished Stock Item", "Bill of Materials", 1, "Dropdown", true, "product", "Product; mandatory"),
        new("Raw Material", "Bill of Materials", 2, "Dropdown", true, "raw material item", "Mandatory"),
        new("Quantity per Unit", "Bill of Materials", 3, "Quantity", true, "quantity per unit", "Mandatory"),
        new("Unit", "Bill of Materials", 4, "Readonly", false, "from raw material", "")
    });
}
