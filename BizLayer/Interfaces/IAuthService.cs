using BizLayer.AppModel;
using DBLayer.Entities;

namespace BizLayer.Interfaces;

public interface IAuthService
{
    Task<IReadOnlyList<LoginCompanyInfo>> GetActiveCompaniesAsync();
    Task<LoginResult?> AuthenticateAsync(string userName, string password, int companyId);
}
