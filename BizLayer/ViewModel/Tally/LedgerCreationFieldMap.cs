namespace BizLayer.ViewModel.Tally;

public static class LedgerCreationFieldMap
{
    public const string VerificationStatus = "Unverified; verify with Tally screenshot.";

    public static IReadOnlyList<TallyFieldMapEntry> Fields { get; } = Array.AsReadOnly(new TallyFieldMapEntry[]
    {
        new("Name", "General", 1, "Text", true, "name", "Mandatory"),
        new("Alias", "General", 2, "Text", false, "alias", ""),
        new("Under", "General", 3, "Dropdown", true, "groups", "Group dropdown"),
        new("Maintain balances bill-by-bill", "General", 4, "Dropdown", false, "maintain_balances_bill_by_bill", "Yes/No"),
        new("Address", "Mailing Details", 5, "MultiLine", false, "address", ""),
        new("Country", "Mailing Details", 6, "Dropdown", false, "country", ""),
        new("State", "Mailing Details", 7, "Dropdown", false, "state", ""),
        new("Pincode", "Mailing Details", 8, "Text", false, "pincode", ""),
        new("PAN/IT No.", "Tax Registration", 9, "Text", false, "pan", "10 characters"),
        new("Registration Type", "Tax Registration", 10, "Dropdown", false, "registration_type", "Regular, Composition, Unregistered, Consumer"),
        new("GSTIN/UIN", "Tax Registration", 11, "Text", false, "gstin", "15 characters"),
        new("Account Holder's Name", "Bank Details", 12, "Text", false, "account_holder_name", ""),
        new("A/c No.", "Bank Details", 13, "Text", false, "account_number", ""),
        new("IFSC Code", "Bank Details", 14, "Text", false, "ifsc_code", "11 characters"),
        new("Bank Name", "Bank Details", 15, "Text", false, "bank_name", ""),
        new("Branch Name", "Bank Details", 16, "Text", false, "branch_name", ""),
        new("Opening Balance", "Opening Balance", 17, "Amount", false, "opening_balance", ""),
        new("Dr / Cr", "Opening Balance", 18, "Dropdown", false, "opening_balance_type", ""),
        new("Phone No.", "Contact", 19, "Text", false, "phone", ""),
        new("Email", "Contact", 20, "Text", false, "email", ""),
        new("Credit Days", "Party Details", 21, "Number", false, "credit_days", "Party ledgers only"),
        new("Credit Limit", "Party Details", 22, "Amount", false, "credit_limit", "Party ledgers only")
    });
}
