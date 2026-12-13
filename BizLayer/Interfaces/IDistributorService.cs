using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IDistributorService
{
    Task<IReadOnlyList<DistributorInfo>> SearchAsync(int companyId, string? search);
    Task<DistributorInfo?> GetAsync(int companyId, int customerId);
    Task<int> UpsertAsync(int companyId, int userId, DistributorInfo distributor);
    Task DeactivateAsync(int companyId, int userId, int customerId);
}
