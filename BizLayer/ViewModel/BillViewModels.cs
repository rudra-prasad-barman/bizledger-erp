using System.ComponentModel.DataAnnotations;
using BizLayer.AppModel;

namespace BizLayer.ViewModel;

public sealed class BillCreateViewModel
{
    public string? BCode { get; set; }

    [Required]
    public string BillType { get; set; } = "SALE";

    [Required]
    [DataType(DataType.Date)]
    public DateTime Date { get; set; } = DateTime.Today;

    [Range(1, int.MaxValue, ErrorMessage = "Select a party.")]
    public int PartyId { get; set; }

    public long? OriginalVoucherId { get; set; }

    [Required]
    public string SubType { get; set; } = "TAX_INVOICE";

    public int? PaymentModeId { get; set; }

    public int? BankAccountId { get; set; }

    public int? VehicleId { get; set; }

    [StringLength(100)]
    public string? ReferenceNo { get; set; }

    [DataType(DataType.Date)]
    public DateTime? ReferenceDate { get; set; }

    [StringLength(1000)]
    public string? Narration { get; set; }

    [StringLength(60)]
    public string? PlaceOfSupply { get; set; }
    [StringLength(200)]
    public string? ConsigneeName { get; set; }
    public string? ConsigneeAddress { get; set; }
    [StringLength(15)]
    public string? ConsigneeGstin { get; set; }
    [StringLength(60)]
    public string? ConsigneeState { get; set; }
    [StringLength(100)]
    public string? TermsOfPayment { get; set; }
    [StringLength(200)]
    public string? TermsOfDelivery { get; set; }
    [StringLength(30)]
    public string? InstrumentNo { get; set; }
    [DataType(DataType.Date)]
    public DateTime? InstrumentDate { get; set; }

    public BillDispatchViewModel Dispatch { get; set; } = new();

    [MinLength(1, ErrorMessage = "Add at least one item.")]
    public List<BillCreateLineViewModel> Lines { get; set; } = new() { new() };

    public List<BillPaymentSplitViewModel> PaymentSplits { get; set; } = new();
    public decimal? BrowserGrandTotal { get; set; }

    public IReadOnlyList<BillPartyOption> Parties { get; set; } = Array.Empty<BillPartyOption>();
    public IReadOnlyList<BillItemOption> Items { get; set; } = Array.Empty<BillItemOption>();
    public IReadOnlyList<BillLookupOption> PaymentModes { get; set; } = Array.Empty<BillLookupOption>();
    public IReadOnlyList<BillLookupOption> Banks { get; set; } = Array.Empty<BillLookupOption>();
    public IReadOnlyList<BillLookupOption> Vehicles { get; set; } = Array.Empty<BillLookupOption>();
    public string? CompanyStateCode { get; set; }
    public string? CompanyGstin { get; set; }
    public string? CompanyAddress { get; set; }
    public string? CompanyQrPath { get; set; }
}

public sealed class BillPaymentSplitViewModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Select a payment mode.")]
    public int PaymentModeId { get; set; }

    public int? BankAccountId { get; set; }

    [Range(typeof(decimal), "0.01", "999999999")]
    public decimal Amount { get; set; }

    [StringLength(80)]
    public string? ReferenceNo { get; set; }
}

public sealed class BillDispatchViewModel
{
    [StringLength(40)]
    public string? BuyersOrderNo { get; set; }
    [DataType(DataType.Date)]
    public DateTime? BuyersOrderDate { get; set; }
    [StringLength(40)]
    public string? DeliveryNoteNo { get; set; }
    [DataType(DataType.Date)]
    public DateTime? DeliveryNoteDate { get; set; }
    [StringLength(40)]
    public string? DispatchDocNo { get; set; }
    [StringLength(40)]
    public string? DispatchedThrough { get; set; }
    [StringLength(40)]
    public string? LrRrNo { get; set; }
    [DataType(DataType.Date)]
    public DateTime? LrRrDate { get; set; }
    [StringLength(100)]
    public string? Destination { get; set; }
    [StringLength(20)]
    public string? MotorVehicleNo { get; set; }
    public string? DispatchRemarks { get; set; }
    [StringLength(100)]
    public string? BillDetailsText { get; set; }
    [StringLength(12)]
    public string? EwayBillNo { get; set; }
    [StringLength(80)]
    public string? EwayDocNo { get; set; }
    [Range(1, 4)]
    public short? EwayModeCode { get; set; }
    [DataType(DataType.DateTime)]
    public DateTime? EwayGeneratedAt { get; set; }
    [RegularExpression(@"^$|^[A-Za-z0-9]{15}$", ErrorMessage = "Generated-by GSTIN must be 15 letters or digits.")]
    public string? EwayGeneratedByGstin { get; set; }
    [Range(0, 100000)]
    public int? ApproxDistanceKm { get; set; }
    [DataType(DataType.DateTime)]
    public DateTime? EwayValidUpto { get; set; }
    [RegularExpression(@"^$|^(Outward-Supply|Inward-Supply)$")]
    public string? SupplyType { get; set; }
    [StringLength(20)]
    public string TransactionType { get; set; } = "Regular";
    public string? DispatchFromAddress { get; set; }
    [StringLength(200)]
    public string? ShipToName { get; set; }
    public string? ShipToAddress { get; set; }
    [StringLength(15)]
    [RegularExpression(@"^$|^[A-Za-z0-9]{15}$", ErrorMessage = "Ship-to GSTIN must be 15 letters or digits.")]
    public string? ShipToGstin { get; set; }
    [StringLength(10)]
    [RegularExpression(@"^$|^[A-Za-z]{5}[0-9]{4}[A-Za-z]$", ErrorMessage = "Ship-to PAN must be 10 characters.")]
    public string? ShipToPan { get; set; }
    [StringLength(60)]
    public string? ShipToState { get; set; }
    [StringLength(20)]
    public string? TransporterId { get; set; }
    [StringLength(150)]
    public string? TransporterName { get; set; }
    [StringLength(40)]
    public string? TransporterDocNo { get; set; }
    [DataType(DataType.Date)]
    public DateTime? TransporterDocDate { get; set; }
    [StringLength(20)]
    public string? EwayVehicleNo { get; set; }
    [StringLength(100)]
    public string? FromPlace { get; set; }
    [StringLength(40)]
    public string? CewbNo { get; set; }
}

public sealed class BillDispatchEntryViewModel
{
    public long VoucherId { get; set; }
    public string BillType { get; set; } = "SALE";
    public string VoucherNumber { get; set; } = string.Empty;
    public BillDispatchViewModel Dispatch { get; set; } = new();
}

public sealed class BillCreateLineViewModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Select an item.")]
    public int ItemId { get; set; }

    [Range(typeof(decimal), "0.001", "999999999")]
    public decimal Quantity { get; set; }

    [Range(typeof(decimal), "0", "999999999")]
    public decimal? SecondaryQuantity { get; set; }

    [Range(typeof(decimal), "0", "999999999")]
    public decimal Rate { get; set; }

    [Range(typeof(decimal), "0", "999999999")]
    public decimal DiscountAmount { get; set; }

    [Range(typeof(decimal), "0", "100")]
    public decimal? DiscountPercent { get; set; }

    public int? RateUnitId { get; set; }

    [StringLength(2000)]
    public string? UnitQuantitiesJson { get; set; }

    public decimal? BrowserBaseQuantity { get; set; }
}
