namespace BizLayer.ViewModel.Tally;

public static class PaymentFieldMap
{
    public const string VerificationStatus = "Unverified; verify with Tally screenshot.";

    public static IReadOnlyList<TallyFieldMapEntry> Fields { get; } = Array.AsReadOnly(new TallyFieldMapEntry[]
    {
        new("Account", "Account", 1, "Dropdown", true, "cash or bank ledger", "Paying account; Cash or Bank"),
        new("Mode of Payment", "Account", 2, "Dropdown", true, "tbl_payment_mode", "Payment mode from tbl_payment_mode"),
        new("Date", "Account", 3, "Date", true, "date", ""),
        new("Voucher No.", "Account", 4, "Readonly", false, "voucher number", ""),
        new("Particulars", "Paid To", 5, "Dropdown", true, "vendor ledger", "Vendor ledger; Tally label remains Particulars"),
        new("Closing Balance", "Paid To", 6, "Readonly", false, "party balance", "Party; read-only"),
        new("Transaction Type", "Bank Allocation", 7, "Dropdown", false, "transaction type", "Only when Mode is BANK, UPI or CHEQUE; CHEQUE, UPI, NEFT, RTGS, OTHER"),
        new("Instrument No.", "Bank Allocation", 8, "Text", false, "instrument number", "Only when Mode is BANK, UPI or CHEQUE"),
        new("Instrument Date", "Bank Allocation", 9, "Date", false, "instrument date", "Only when Mode is BANK, UPI or CHEQUE"),
        new("Bank Name", "Bank Allocation", 10, "Text", false, "bank name", "Only when Mode is BANK, UPI or CHEQUE"),
        new("Amount", "Amount", 11, "Amount", true, "amount", "Mandatory"),
        new("Narration", "Amount", 12, "MultiLine", false, "narration", "")
    });
}
