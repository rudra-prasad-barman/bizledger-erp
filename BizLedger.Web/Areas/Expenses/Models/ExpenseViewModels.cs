using System.ComponentModel.DataAnnotations;

namespace BizLedger.Web.Areas.Expenses.Models;

public sealed class ExpenseOption
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
}

public sealed class ExpensePageViewModel
{
    public DateTime From { get; set; } = DateTime.Today.AddDays(-30);
    public DateTime To { get; set; } = DateTime.Today;
    public IReadOnlyList<ExpenseOption> Types { get; set; } = [];
    public IReadOnlyList<ExpenseOption> Vendors { get; set; } = [];
    public IReadOnlyList<ExpenseOption> PaymentModes { get; set; } = [];
    public IReadOnlyList<ExpenseOption> Banks { get; set; } = [];
    public IReadOnlyList<ExpenseRowViewModel> Rows { get; set; } = [];
    public decimal Total { get; set; }
}

public sealed class ExpenseRowViewModel
{
    public long Id { get; init; }
    public DateTime Date { get; init; }
    public string ExpenseType { get; init; } = "";
    public decimal Amount { get; init; }
    public string? PaidFrom { get; init; }
    public string? Vendor { get; init; }
    public string? Narration { get; init; }
    public string Status { get; init; } = "POSTED";
}

public sealed class ExpenseCreateViewModel
{
    [Required, DataType(DataType.Date)]
    public DateTime Date { get; set; } = DateTime.Today;

    [Required]
    public string ExpenseType { get; set; } = "";

    [Range(typeof(decimal), "0.01", "999999999999.99")]
    public decimal Amount { get; set; }

    public int? PaymentModeId { get; set; }
    public int? BankAccountId { get; set; }
    public int? VendorId { get; set; }

    [StringLength(1000)]
    public string? Narration { get; set; }

    [StringLength(500)]
    public string? ReceiptPath { get; set; }

    public string? BCode { get; set; }
}
