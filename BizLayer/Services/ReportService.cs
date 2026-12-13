using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Repositories;

namespace BizLayer.Services;

public sealed class ReportService : IReportService
{
    private readonly ReportRepository _repository;

    public ReportService(ReportRepository repository)
    {
        _repository = repository;
    }

    public async Task<ReportPage> GetPageAsync(
        int companyId,
        string reportType,
        DateTime from,
        DateTime to,
        DateTime financialYearStart,
        int? ledgerId,
        int? itemId,
        int? bankAccountId,
        string hsnDirection,
        string? bcode,
        bool run)
    {
        var options = await _repository.GetOptionsAsync(companyId, bcode);
        if (!run)
        {
            return ToPage(options.Ledgers, options.Items, options.BankAccounts, null);
        }

        if (!SupportedReportTypes.Contains(reportType))
        {
            throw new ArgumentException("Choose a supported report.");
        }

        if ((reportType != "receivable-aging" && from.Date > to.Date) ||
            (reportType == "balance-sheet" && financialYearStart.Date > to.Date))
        {
            throw new ArgumentException("The report start date cannot be after its end date.");
        }

        if (reportType == "ledger" && ledgerId is not > 0)
        {
            throw new ArgumentException("Select a ledger for the ledger statement.");
        }

        if (reportType == "stock-register" && itemId is not > 0)
        {
            throw new ArgumentException("Select an item for the stock register.");
        }

        if (reportType == "bank-book" && bankAccountId is not > 0)
        {
            throw new ArgumentException("Select a bank account for the bank book.");
        }

        if (reportType == "hsn" && hsnDirection is not ("SALE" or "PURCHASE"))
        {
            throw new ArgumentException("Choose sales or purchases for the HSN summary.");
        }

        var result = await _repository.RunAsync(
            companyId, reportType, from, to, financialYearStart,
            ledgerId, itemId, bankAccountId, hsnDirection, bcode);
        return ToPage(options.Ledgers, options.Items, options.BankAccounts,
            new ReportTable(result.Columns, result.Rows));
    }

    private static readonly HashSet<string> SupportedReportTypes = new(
        new[]
        {
            "day-book", "ledger", "trial-balance", "profit-loss", "balance-sheet",
            "cash-book", "bank-book", "gst-summary", "hsn", "gstr1-b2b",
            "receivable-aging", "stock-register", "stock-summary", "sale-register",
            "sales-daily", "partner-investment"
        }, StringComparer.Ordinal);

    private static ReportPage ToPage(
        IReadOnlyList<DBLayer.Entities.ReportOption> ledgers,
        IReadOnlyList<DBLayer.Entities.ReportOption> items,
        IReadOnlyList<DBLayer.Entities.ReportOption> bankAccounts,
        ReportTable? result) =>
        new(ledgers.Select(x => new ReportOption(x.Id, x.Name)).ToArray(),
            items.Select(x => new ReportOption(x.Id, x.Name)).ToArray(),
            bankAccounts.Select(x => new ReportOption(x.Id, x.Name)).ToArray(), result);
}
