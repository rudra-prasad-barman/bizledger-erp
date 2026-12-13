using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IGstReportService
{
    Task<Gstr1ReportInfo> GetGstr1Async(int companyId, DateTime from, DateTime to);
    Task<Gstr2ReportInfo> GetGstr2Async(int companyId, DateTime from, DateTime to);
    Task<Gstr3BReportInfo> GetGstr3BAsync(int companyId, DateTime from, DateTime to);
}
