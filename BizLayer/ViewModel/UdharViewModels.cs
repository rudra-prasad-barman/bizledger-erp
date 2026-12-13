using System.ComponentModel.DataAnnotations;
using BizLayer.AppModel;

namespace BizLayer.ViewModel;

public sealed class UdharPageViewModel
{
    public string Title { get; set; } = string.Empty;
    public string PartyLabel { get; set; } = string.Empty;
    public string SettlementLabel { get; set; } = string.Empty;
    public string SettlementType { get; set; } = string.Empty;
    public string BillsUrl { get; set; } = string.Empty;
    public string PartyQueryName { get; set; } = string.Empty;
    public string SubmitUrl { get; set; } = string.Empty;
    public string SubmitButtonText { get; set; } = string.Empty;
    public DateTime PaymentDate { get; set; } = DateTime.Today;
    public IReadOnlyList<UdharPartyInfo> Parties { get; set; } = Array.Empty<UdharPartyInfo>();
    public IReadOnlyList<UdharPaymentOptionViewModel> PaymentModes { get; set; }
        = Array.Empty<UdharPaymentOptionViewModel>();
    public IReadOnlyList<UdharBankOptionViewModel> Banks { get; set; }
        = Array.Empty<UdharBankOptionViewModel>();
}

public sealed record UdharPaymentOptionViewModel(int Id, string Name, string? Kind = null);
public sealed record UdharBankOptionViewModel(int Id, string Name, bool IsDefault);

public sealed class UdharSettlementViewModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Select a party.")]
    public int PartyId { get; set; }

    [Required]
    [DataType(DataType.Date)]
    public DateTime Date { get; set; } = DateTime.Today;

    [MinLength(1, ErrorMessage = "Allocate the payment to at least one bill.")]
    public List<UdharAllocationViewModel> Allocations { get; set; } = new();

    [MinLength(1, ErrorMessage = "Add at least one payment mode.")]
    public List<UdharPaymentSplitViewModel> PaymentSplits { get; set; } = new();

    [StringLength(1000)]
    public string? Narration { get; set; }
}

public sealed class UdharAllocationViewModel
{
    [Range(1, long.MaxValue)]
    public long BillVoucherId { get; set; }

    [Range(typeof(decimal), "0.01", "999999999")]
    public decimal Amount { get; set; }
}

public sealed class UdharPaymentSplitViewModel
{
    [Range(1, int.MaxValue)]
    public int PaymentModeId { get; set; }

    public int? BankAccountId { get; set; }

    [Range(typeof(decimal), "0.01", "999999999")]
    public decimal Amount { get; set; }

    [StringLength(80)]
    public string? ReferenceNo { get; set; }
}
