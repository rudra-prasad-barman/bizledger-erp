using System.ComponentModel.DataAnnotations;
using BizLayer.AppModel;

namespace BizLayer.ViewModel;

public sealed class BankReconciliationViewModel
{
    public string? BCode { get; set; }

    [Range(1, int.MaxValue)]
    public int BankAccountId { get; set; }

    [Required, DataType(DataType.Date)]
    public DateTime AsOn { get; set; } = DateTime.Today;

    [Required, DataType(DataType.Date)]
    public DateTime StatementDate { get; set; } = DateTime.Today;

    [StringLength(80)]
    public string? StatementReference { get; set; }

    [Range(typeof(decimal), "0.01", "999999999999.99")]
    public decimal StatementAmount { get; set; }

    [Required]
    public string StatementSide { get; set; } = "Cr";

    public long? MatchedTransactionId { get; set; }

    [StringLength(2000)]
    public string? Remarks { get; set; }

    public BankReconciliationPage Page { get; set; } = new(
        Array.Empty<BankOption>(), null, DateTime.Today,
        Array.Empty<BankBookEntry>(), Array.Empty<BankStatementLine>());
}

public sealed class BankReconciliationMatchViewModel
{
    public string? BCode { get; set; }

    [Range(1, long.MaxValue)]
    public long ReconciliationId { get; set; }

    [Range(1, int.MaxValue)]
    public int BankAccountId { get; set; }

    [Required, DataType(DataType.Date)]
    public DateTime AsOn { get; set; } = DateTime.Today;

    [Range(1, long.MaxValue)]
    public long TransactionId { get; set; }
}

public sealed class BankReconciliationUnmatchViewModel
{
    public string? BCode { get; set; }

    [Range(1, long.MaxValue)]
    public long ReconciliationId { get; set; }

    [Range(1, int.MaxValue)]
    public int BankAccountId { get; set; }

    [Required, DataType(DataType.Date)]
    public DateTime AsOn { get; set; } = DateTime.Today;
}
