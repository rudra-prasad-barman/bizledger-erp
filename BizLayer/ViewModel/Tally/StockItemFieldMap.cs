namespace BizLayer.ViewModel.Tally;

public static class StockItemFieldMap
{
    public const string VerificationStatus = "Unverified; verify with Tally screenshot.";

    public static IReadOnlyList<TallyFieldMapEntry> Fields { get; } = Array.AsReadOnly(new TallyFieldMapEntry[]
    {
        new("Name", "General", 1, "Text", true, "name", "Mandatory"),
        new("Alias", "General", 2, "Text", false, "alias", ""),
        new("Under", "General", 3, "Dropdown", true, "stock group", "Mandatory"),
        new("Stock Unit", "General", 4, "Dropdown", true, "primary unit", "The unit used to track inventory"),
        new("Alternate Unit", "General", 5, "Dropdown", false, "secondary unit", "Optional pack or loose-sale unit"),
        new("Alternate Units per Stock Unit", "Unit Conversion", 6, "Number", false, "conversion", "For example, 1 Basta = 100 kg"),
        new("HSN/SAC", "GST Details", 7, "Text", true, "hsn_sac", "Mandatory"),
        new("Taxability", "GST Details", 8, "Dropdown", true, "taxability", "GST or No GST"),
        new("GST Rate", "GST Details", 9, "Dropdown", false, "tax slab", "Required for GST items only"),
        new("Quantity", "Purchase Price", 10, "Quantity", false, "opening_quantity", "Opening stock quantity in the selected purchase unit"),
        new("Purchase Unit", "Purchase Price", 11, "Dropdown", true, "purchase_rate_unit", "Unit used for the purchase price"),
        new("Purchase Price per Unit", "Purchase Price", 12, "Rate", false, "purchase_rate", ""),
        new("Purchase Value", "Purchase Price", 13, "Readonly", false, "calculated", "Quantity x purchase price"),
        new("Quantity", "Selling Price", 14, "Quantity", false, "sale_preview_quantity", "Quantity used to preview the selling value"),
        new("Selling Unit", "Selling Price", 15, "Dropdown", true, "sale_rate_unit", "Unit used for the selling price"),
        new("Selling Price per Unit", "Selling Price", 16, "Rate", false, "sale_rate", ""),
        new("Selling Value", "Selling Price", 17, "Readonly", false, "calculated", "Quantity x selling price"),
        new("Reorder Level", "Other", 18, "Quantity", false, "reorder_level", "")
    });
}
