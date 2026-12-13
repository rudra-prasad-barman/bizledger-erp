using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IReportService
{
    Task<ReportPage> GetPageAsync(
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
        bool run);
}
