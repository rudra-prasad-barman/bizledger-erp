using System.ComponentModel.DataAnnotations;
using BizLayer.AppModel;

namespace BizLayer.ViewModel;

public sealed class ReportViewModel
{
    public static IReadOnlyDictionary<string, string> ReportNames { get; } =
        new Dictionary<string, string>
        {
            ["day-book"] = "Day Book",
            ["ledger"] = "Ledger Report",
            ["trial-balance"] = "Trial Balance",
            ["profit-loss"] = "Profit And Loss",
            ["balance-sheet"] = "Balance Sheet",
            ["cash-book"] = "Cash Book",
            ["bank-book"] = "Bank Book",
            ["gst-summary"] = "GST summary",
            ["hsn"] = "HSN summary",
            ["gstr1-b2b"] = "GSTR-1 B2B",
            ["receivable-aging"] = "Receivable aging",
            ["stock-register"] = "Stock register",
            ["stock-summary"] = "Stock Availability Report",
            ["sale-register"] = "Sale Entry Report",
            ["sales-daily"] = "Sales Daily Report",
            ["partner-investment"] = "Partner Investment Report"
        };

    [Required]
    public string ReportType { get; set; } = "day-book";

    [Required, DataType(DataType.Date)]
    public DateTime From { get; set; } = new(DateTime.Today.Year, DateTime.Today.Month, 1);

    [Required, DataType(DataType.Date)]
    public DateTime To { get; set; } = DateTime.Today;

    [Required, DataType(DataType.Date)]
    public DateTime FinancialYearStart { get; set; } =
        new(DateTime.Today.Month >= 4 ? DateTime.Today.Year : DateTime.Today.Year - 1, 4, 1);

    public int? LedgerId { get; set; }
    public int? ItemId { get; set; }
    public int? BankAccountId { get; set; }
    public string HsnDirection { get; set; } = "SALE";
    public string? BCode { get; set; }
    public IReadOnlyList<BranchOptionInfo> Branches { get; set; } = Array.Empty<BranchOptionInfo>();
    public bool Run { get; set; }
    public string? Error { get; set; }
    public string CompanyName { get; set; } = "Company";
    public string? CompanyQrPath { get; set; }
    public ReportPage Page { get; set; } = new(
        Array.Empty<ReportOption>(), Array.Empty<ReportOption>(),
        Array.Empty<ReportOption>(), null);

    public string Title => ReportNames.TryGetValue(ReportType, out var name) ? name : "Reports";
}
