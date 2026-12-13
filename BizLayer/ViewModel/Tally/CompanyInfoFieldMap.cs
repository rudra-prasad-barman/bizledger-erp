namespace BizLayer.ViewModel.Tally;

public static class CompanyInfoFieldMap
{
    public const string VerificationStatus = "Unverified; verify with Tally screenshot.";

    public static IReadOnlyList<TallyFieldMapEntry> Fields { get; } = Array.AsReadOnly(new TallyFieldMapEntry[]
    {
        new("Name", "General", 1, "Text", true, "company name", "Mandatory"),
        new("Mailing Name", "General", 2, "Text", false, "mailing name", ""),
        new("Address", "General", 3, "MultiLine", false, "address", ""),
        new("Country", "General", 4, "Dropdown", false, "country", ""),
        new("State", "General", 5, "Dropdown", false, "state", ""),
        new("Pincode", "General", 6, "Text", false, "pincode", ""),
        new("Telephone No.", "Contact", 7, "Text", false, "telephone number", ""),
        new("Mobile No.", "Contact", 8, "Text", false, "mobile number", ""),
        new("Fax No.", "Contact", 9, "Text", false, "fax number", ""),
        new("E-mail", "Contact", 10, "Text", false, "email", ""),
        new("Website", "Contact", 11, "Text", false, "website", ""),
        new("PAN/IT No.", "Tax Registration", 12, "Text", false, "pan", ""),
        new("GSTIN/UIN", "Tax Registration", 13, "Text", false, "gstin", ""),
        new("Financial Year From", "Financial Year", 14, "Date", true, "financial year from", "Mandatory"),
        new("Books Beginning From", "Financial Year", 15, "Date", true, "books beginning from", "Mandatory"),
        new("Maintain Accounts", "Features", 16, "Dropdown", false, "maintain accounts", "Yes/No"),
        new("Maintain Inventory", "Features", 17, "Dropdown", false, "maintain inventory", "Yes/No"),
        new("Maintain Godowns", "Features", 18, "Dropdown", false, "maintain godowns", "Yes/No")
    });
}
