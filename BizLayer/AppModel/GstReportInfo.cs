namespace BizLayer.AppModel;

public sealed record Gstr1ReportInfo(
    IReadOnlyList<GstInvoiceInfo> B2BInvoices,
    IReadOnlyList<GstInvoiceInfo> B2CInvoices,
    IReadOnlyList<GstHsnInfo> HsnSummary)
{
    public IReadOnlyList<GstSupplyInfo> SupplyBreakdown { get; init; } = Array.Empty<GstSupplyInfo>();
}

public sealed record Gstr2ReportInfo(IReadOnlyList<GstInvoiceInfo> Purchases)
{
    public IReadOnlyList<GstSupplyInfo> SupplyBreakdown { get; init; } = Array.Empty<GstSupplyInfo>();
}

public sealed record Gstr3BReportInfo(
    decimal OutwardTaxable,
    decimal OutwardCgst,
    decimal OutwardSgst,
    decimal OutwardIgst,
    decimal InputTaxable,
    decimal InputCgst,
    decimal InputSgst,
    decimal InputIgst)
{
    public decimal OutwardTax => OutwardCgst + OutwardSgst + OutwardIgst;
    public decimal InputTaxCredit => InputCgst + InputSgst + InputIgst;
    public decimal NetTaxPayable => OutwardTax - InputTaxCredit;
    public IReadOnlyList<GstSupplyInfo> OutwardSupplies { get; init; } = Array.Empty<GstSupplyInfo>();
    public IReadOnlyList<GstSupplyInfo> InputSupplies { get; init; } = Array.Empty<GstSupplyInfo>();
}

public sealed record GstInvoiceInfo(
    string VoucherNumber,
    DateTime VoucherDate,
    string PartyName,
    string? Gstin,
    string? PlaceOfSupply,
    string VoucherType,
    decimal Taxable,
    decimal Cgst,
    decimal Sgst,
    decimal Igst,
    decimal Total);

public sealed record GstHsnInfo(
    string GstNature,
    string HsnCode,
    string ItemName,
    string Unit,
    decimal Quantity,
    decimal Taxable,
    decimal Cgst,
    decimal Sgst,
    decimal Igst);

public sealed record GstSupplyInfo(
    string GstNature,
    decimal TaxableValue,
    decimal Cgst,
    decimal Sgst,
    decimal Igst);
