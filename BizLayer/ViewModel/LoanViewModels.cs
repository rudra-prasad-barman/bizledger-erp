using System.ComponentModel.DataAnnotations;
using BizLayer.AppModel;

namespace BizLayer.ViewModel;

public sealed class LoanViewModel
{
    public int Id { get; set; }
    [Required, StringLength(150)]
    public string Name { get; set; } = "";
    [Required]
    public string Type { get; set; } = "CAR_LOAN";
    [StringLength(150)]
    public string? Lender { get; set; }
    [StringLength(40)]
    public string? AccountNo { get; set; }
    public int? VehicleId { get; set; }
    [Range(typeof(decimal), "0.01", "999999999")]
    public decimal Principal { get; set; }
    [Range(typeof(decimal), "0", "999.999")]
    public decimal InterestRate { get; set; }
    [Range(typeof(decimal), "0.01", "999999999")]
    public decimal Emi { get; set; }
    [Range(1, int.MaxValue)]
    public int TotalInstallments { get; set; }
    [Required, DataType(DataType.Date)]
    public DateTime StartDate { get; set; } = DateTime.Today;
    [DataType(DataType.Date)]
    public DateTime? NextEmiDate { get; set; }
    [Range(1, int.MaxValue)]
    public int PrincipalLedgerId { get; set; }
    [Range(1, int.MaxValue)]
    public int InterestLedgerId { get; set; }
    public LoanOptions Options { get; set; } = LoanViewModel.EmptyOptions;

    public static LoanOptions EmptyOptions { get; } = new(
        Array.Empty<LoanOption>(), Array.Empty<LoanOption>(), Array.Empty<LoanOption>(),
        Array.Empty<LoanOption>(), Array.Empty<LoanOption>());
}

public sealed class LoanDisbursementViewModel
{
    [Range(1, int.MaxValue)]
    public int LoanId { get; set; }
    [Required, DataType(DataType.Date)]
    public DateTime Date { get; set; } = DateTime.Today;
    [Range(1, int.MaxValue)]
    public int BankLedgerId { get; set; }
    [StringLength(500)]
    public string? Narration { get; set; }
    public string LoanName { get; set; } = "";
    public decimal Principal { get; set; }
    public IReadOnlyList<LoanOption> BankLedgers { get; set; } = Array.Empty<LoanOption>();
}

public sealed class LoanEmiViewModel
{
    [Range(1, int.MaxValue)]
    public int LoanId { get; set; }
    [Required, DataType(DataType.Date)]
    public DateTime Date { get; set; } = DateTime.Today;
    [Range(1, int.MaxValue)]
    public int PaymentLedgerId { get; set; }
    [Range(typeof(decimal), "0", "999999999")]
    public decimal Penalty { get; set; }
    public int? PaymentModeId { get; set; }
    [StringLength(60)]
    public string? Reference { get; set; }
    [StringLength(500)]
    public string? Remarks { get; set; }
    public string LoanName { get; set; } = "";
    public decimal Outstanding { get; set; }
    public decimal ScheduledEmi { get; set; }
    public IReadOnlyList<LoanOption> BankLedgers { get; set; } = Array.Empty<LoanOption>();
    public IReadOnlyList<LoanOption> PaymentModes { get; set; } = Array.Empty<LoanOption>();
}

public sealed class LoanOutstandingViewModel
{
    [Required, DataType(DataType.Date)]
    public DateTime AsOn { get; set; } = DateTime.Today;
    public IReadOnlyList<LoanOutstandingRow> Rows { get; set; } = Array.Empty<LoanOutstandingRow>();
}
