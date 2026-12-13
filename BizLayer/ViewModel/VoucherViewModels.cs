using System.ComponentModel.DataAnnotations;
using BizLayer.AppModel;

namespace BizLayer.ViewModel;

public sealed class VoucherCreateViewModel
{
    public string? BCode { get; set; }

    [Required]
    public string VoucherType { get; set; } = "RECEIPT";

    [Required]
    [DataType(DataType.Date)]
    public DateTime Date { get; set; } = DateTime.Today;

    public int PartyId { get; set; }
    public decimal Amount { get; set; }
    public int? BankAccountId { get; set; }
    public int? PaymentModeId { get; set; }
    [StringLength(100)]
    public string? Reference { get; set; }
    public List<VoucherPaymentSplitViewModel> PaymentSplits { get; set; } = new();
    [StringLength(1000)]
    public string? Narration { get; set; }
    [StringLength(20)]
    public string? TransactionType { get; set; }
    [StringLength(30)]
    public string? InstrumentNo { get; set; }
    [DataType(DataType.Date)]
    public DateTime? InstrumentDate { get; set; }
    [StringLength(100)]
    public string? BankName { get; set; }
    public int FromLedgerId { get; set; }
    public int ToLedgerId { get; set; }
    public List<JournalLineViewModel> Lines { get; set; } = new()
    {
        new() { Side = "Dr" },
        new() { Side = "Cr" }
    };

    public VoucherOptions Options { get; set; } = new(
        Array.Empty<VoucherPartyOption>(),
        Array.Empty<VoucherLedgerOption>(),
        Array.Empty<VoucherLedgerOption>(),
        Array.Empty<VoucherModeOption>(),
        Array.Empty<VoucherBankOption>());
}

public sealed class VoucherPaymentSplitViewModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Select a payment mode.")]
    public int PaymentModeId { get; set; }

    public int? BankAccountId { get; set; }

    [Range(typeof(decimal), "0.01", "999999999")]
    public decimal Amount { get; set; }

    [StringLength(80)]
    public string? ReferenceNo { get; set; }
}

public sealed class QuickVoucherViewModel
{
    public string? BCode { get; set; }

    [DataType(DataType.Date)]
    public DateTime Date { get; set; } = DateTime.Today;

    [Range(1, int.MaxValue, ErrorMessage = "Select a ledger.")]
    public int LedgerId { get; set; }

    [Range(typeof(decimal), "0.01", "999999999")]
    public decimal Amount { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Select a payment mode.")]
    public int PaymentModeId { get; set; }

    public int? BankAccountId { get; set; }

    [StringLength(100)]
    public string? Reference { get; set; }

    [StringLength(1000)]
    public string? Narration { get; set; }
}

public sealed class JournalLineViewModel
{
    public int LedgerId { get; set; }
    public string Side { get; set; } = "Dr";
    public decimal Amount { get; set; }
    [StringLength(100)]
    public string? CategoryTag { get; set; }
    public int? CostCenterId { get; set; }
    public int? VehicleId { get; set; }
    [StringLength(500)]
    public string? Narration { get; set; }
}
