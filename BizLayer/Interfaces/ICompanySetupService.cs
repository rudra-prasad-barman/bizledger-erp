using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface ICompanySetupService
{
    Task<CompanyProfileInput?> GetCompanyProfileAsync(int companyId);
    Task<string?> GetCompanyQrPathAsync(int companyId);
    Task UpdateCompanyQrPathAsync(int companyId, int userId, string? qrPath);
    Task<IReadOnlyList<FinancialYearInfo>> GetFinancialYearsAsync(int companyId);
    Task UpdateCompanyProfileAsync(int companyId, int userId, CompanyProfileInput profile);
    Task CreateFinancialYearAsync(int companyId, int userId, string label, DateTime startDate, DateTime endDate);
}
