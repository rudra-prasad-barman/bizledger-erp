namespace DBLayer.Entities;

public sealed record GstInvoiceRecord(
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

public sealed record GstHsnRecord(
    string GstNature,
    string HsnCode,
    string ItemName,
    string Unit,
    decimal Quantity,
    decimal Taxable,
    decimal Cgst,
    decimal Sgst,
    decimal Igst);

public sealed record GstSummaryRecord(
    decimal OutwardTaxable,
    decimal OutwardCgst,
    decimal OutwardSgst,
    decimal OutwardIgst,
    decimal InputTaxable,
    decimal InputCgst,
    decimal InputSgst,
    decimal InputIgst);

public sealed record GstSupplyRecord(
    string GstNature,
    decimal TaxableValue,
    decimal Cgst,
    decimal Sgst,
    decimal Igst);
