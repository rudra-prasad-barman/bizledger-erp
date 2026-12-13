namespace DBLayer.Entities;

public sealed record BillParty(int Id, string Name, string? StateCode, string? ShippingAddress = null);
public sealed record BillItem(
    int Id,
    string Name,
    string Unit,
    string? SecondaryUnit,
    decimal? ConversionFactor,
    decimal SaleRate,
    decimal PurchaseRate,
    decimal Stock,
    decimal CgstRate,
    decimal SgstRate,
    decimal IgstRate,
    string? SaleRateUnit = null,
    string? PurchaseRateUnit = null,
    int? PrimaryUnitId = null,
    int? SecondaryUnitId = null,
    decimal PrimaryBaseQuantity = 1m,
    decimal? SecondaryBaseQuantity = null,
    decimal SaleRateUnitBaseQuantity = 1m,
    decimal PurchaseRateUnitBaseQuantity = 1m);
public sealed record BillRow(long Id, string Number, DateTime Date, string PartyName,
    string Status, decimal Taxable, decimal Cgst, decimal Sgst, decimal Igst, decimal Total);
public sealed record BillReturnSourceRow(
    long VoucherId, string VoucherNumber, DateTime VoucherDate, string PartyName, decimal Total,
    decimal BalanceDue, bool IsInterstate);
public sealed record BillReturnLineRow(
    int ItemId, string ItemName, decimal RemainingQuantity, decimal OriginalQuantity,
    decimal Rate, decimal DiscountAmount, decimal CgstRate, decimal SgstRate, decimal IgstRate,
    decimal PrimaryBaseQuantity);
public sealed record BillLookup(int Id, string Name, bool IsDefault = false, string? Kind = null);
public sealed record BillOptions(
    IReadOnlyList<BillLookup> PaymentModes,
    IReadOnlyList<BillLookup> Banks,
    IReadOnlyList<BillLookup> Vehicles,
    string? CompanyStateCode,
    string? CompanyGstin,
    string? CompanyAddress);
public sealed record BillPostResult(long VoucherId, string Number);

public sealed record BillItemUnitPack(
    int UnitId,
    string UnitSymbol,
    decimal BaseQty,
    short DecimalPlaces);

public sealed record BillInvoice(
    long VoucherId, string VoucherNumber, DateTime VoucherDate, string BillType, string SubType,
    string SellerName, string? SellerAddress, string? SellerGstin, string? SellerPan, string? SellerCin,
    string? SellerFssai, string? SellerState, string? SellerMobile, string? SellerEmail,
    string? SellerBankName, string? SellerBankAccount, string? SellerIfsc, string? SellerBankBranch, string? SellerUpi,
    string PartyName, string? PartyAddress, string? PartyGstin, string? PartyPan, string? PartyState,
    string? PartyStateCode, string? ConsigneeName, string? ConsigneeAddress, string? ConsigneeGstin,
    string? ConsigneeState, string PlaceOfSupply, string? ReferenceNo, DateTime? ReferenceDate,
    string? TermsOfPayment, string? TermsOfDelivery, string? ChequeNo, DateTime? ChequeDate, string? UpiRef,
    string? BuyersOrderNo, DateTime? BuyersOrderDate, string? DeliveryNoteNo, DateTime? DeliveryNoteDate,
    string? DispatchDocNo, string? DispatchedThrough, string? Destination, string? MotorVehicleNo,
    string? EwayBillNo, DateTime? EwayGeneratedAt, DateTime? EwayValidUpto, int? ApproxDistance,
    string? SupplyType, string? TransactionType, string? DispatchFromAddress, string? ShipToAddress,
    string? TransporterName, string? TransporterDocNo,
    decimal Taxable, decimal Cgst, decimal Sgst, decimal Igst, decimal RoundOff, decimal GrandTotal,
    string AmountInWords, string? Remarks, IReadOnlyList<BillInvoiceLine> Lines,
    string? SellerOwnerName = null, string? SellerStateCode = null,
    string? LrRrNo = null, DateTime? LrRrDate = null, short? EwayModeCode = null,
    string? EwayGeneratedByGstin = null, string? TransporterId = null, DateTime? TransporterDocDate = null,
    string? EwayVehicleNo = null, string? FromPlace = null, string? CewbNo = null,
    string? DispatchRemarks = null, string? BillDetailsText = null, byte[]? EwayQrImage = null,
    string? TaxAmountInWords = null, string? EwayDocNo = null, string? ConsigneePan = null);

public sealed record BillInvoiceLine(
    int SortOrder, string ItemName, string? Description, string? HsnSac, decimal Quantity, string? Unit,
    decimal? SecondaryQuantity, string? SecondaryUnit, decimal Rate, decimal Discount,
    decimal Taxable, decimal GstRate, decimal Cgst, decimal Sgst,
    decimal Igst, decimal LineTotal);
