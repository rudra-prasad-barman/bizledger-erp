using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IFinancialYearService
{
    Task<IReadOnlyList<FinancialYearInfo>> GetAsync(int companyId);
    Task<int> CreateAsync(
        int companyId, int userId, string label, DateTime startDate, DateTime endDate, bool isCurrent);
    Task SetStateAsync(int companyId, int userId, int financialYearId, bool isCurrent, bool isClosed);
}
