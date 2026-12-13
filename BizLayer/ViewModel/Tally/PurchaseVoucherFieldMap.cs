namespace BizLayer.ViewModel.Tally;

public static class PurchaseVoucherFieldMap
{
    public const string VerificationStatus = "Unverified; verify with Tally screenshot.";

    public static IReadOnlyList<TallyFieldMapEntry> Fields { get; } = Array.AsReadOnly(new TallyFieldMapEntry[]
    {
        new("Party A/c Name", "Party Details", 1, "Dropdown", true, "supplier", "Vendor ledger"),
        new("Address", "Party Details", 2, "MultiLine", false, "from ledger", "Read-only; from ledger"),
        new("GSTIN/UIN", "Party Details", 3, "Readonly", false, "from ledger", "From ledger"),
        new("State", "Party Details", 4, "Readonly", false, "from ledger", "From ledger"),
        new("Country", "Party Details", 5, "Readonly", false, "from ledger", "From ledger"),
        new("Place of Supply", "Party Details", 6, "Dropdown", false, "voucher", "State dropdown; defaults to State"),
        new("Voucher No.", "Voucher Details", 7, "Readonly", true, "voucher_no", "Auto-generated"),
        new("Date", "Voucher Details", 8, "Date", true, "voucher_date", "F2"),
        new("Supplier Invoice No.", "Voucher Details", 9, "Text", true, "supplier_invoice_no", "Mandatory"),
        new("Supplier Invoice Date", "Voucher Details", 10, "Date", false, "supplier_invoice_date", ""),
        new("Order No.", "Voucher Details", 11, "Text", false, "buyers_order_no", ""),
        new("Order Date", "Voucher Details", 12, "Date", false, "order_date", ""),
        new("Terms of Payment", "Voucher Details", 13, "Text", false, "terms_of_payment", ""),
        new("Terms of Delivery", "Voucher Details", 14, "Text", false, "terms_of_delivery", ""),
        new("Dispatch Doc No.", "Dispatch Details", 15, "Text", false, "dispatch_doc_no", ""),
        new("Dispatch Date", "Dispatch Details", 16, "Date", false, "dispatch_date", ""),
        new("Dispatched Through", "Dispatch Details", 17, "Text", false, "dispatched_through", ""),
        new("Destination", "Dispatch Details", 18, "Text", false, "destination", ""),
        new("Carrier Agent", "Dispatch Details", 19, "Text", false, "carrier_agent", ""),
        new("Bill of Lading No.", "Dispatch Details", 20, "Text", false, "bill_of_lading_no", ""),
        new("Bill of Lading Date", "Dispatch Details", 21, "Date", false, "bill_of_lading_date", ""),
        new("Motor Vehicle No.", "Dispatch Details", 22, "Dropdown", false, "vehicle_id", "Vehicle dropdown"),
        new("Mode of Payment", "Payment", 23, "Dropdown", true, "tbl_payment_mode", "Payment mode from tbl_payment_mode only"),
        new("Bank Account", "Payment", 24, "Dropdown", false, "bank_account_id", "Only when mode is BANK"),
        new("Bank Name", "Payment", 25, "Readonly", false, "bank_account_id", "From account; only when mode is BANK"),
        new("Instrument No.", "Payment", 26, "Text", false, "cheque_no / upi_transaction_ref", "Required only for CHEQUE or UPI"),
        new("Instrument Date", "Payment", 27, "Date", false, "cheque_date", "Required only for CHEQUE"),
        new("Particulars", "Items", 28, "Dropdown", true, "item_id", "Stock item"),
        new("HSN/SAC", "Items", 29, "Readonly", false, "from item", "From item"),
        new("Godown", "Items", 30, "Dropdown", false, "godown_id", "Only when Maintain Godowns is enabled"),
        new("Quantity", "Items", 31, "Quantity", true, "qty_primary", "Must be above zero"),
        new("Alt. Quantity", "Items", 32, "Quantity", false, "alt_quantity", "Only when item has alternate unit"),
        new("Rate", "Items", 33, "Rate", true, "rate", ""),
        new("Per", "Items", 34, "Readonly", false, "per_unit", "Unit"),
        new("Disc %", "Items", 35, "Percent", false, "discount_percent", ""),
        new("Amount", "Items", 36, "Readonly", false, "taxable value", "Calculated"),
        new("GST Rate", "Items", 37, "Readonly", false, "from tax slab", "From tax slab"),
        new("Particulars (ledger)", "Ledger Accounts", 38, "Readonly", false, "system", "Sales ledger, Round Off"),
        new("Amount", "Ledger Accounts", 39, "Readonly", false, "system", "Calculated"),
        new("Taxable Value", "Footer", 40, "Readonly", false, "calculated", "Calculated"),
        new("CGST", "Footer", 41, "Readonly", false, "calculated", "Calculated"),
        new("SGST", "Footer", 42, "Readonly", false, "calculated", "Calculated"),
        new("IGST", "Footer", 43, "Readonly", false, "calculated", "Only when applicable; calculated"),
        new("Round Off", "Footer", 44, "Readonly", false, "calculated", "Calculated"),
        new("Total", "Footer", 45, "Readonly", false, "calculated", "Calculated"),
        new("Amount in Words", "Footer", 46, "Readonly", false, "calculated", "Read-only"),
        new("Narration", "Narration", 47, "MultiLine", false, "narration", "Bottom left")
    });
}
