using DBLayer.Entities;

namespace DBLayer.Data.Distributor;

public interface IAdoDistributor
{
    Task<IReadOnlyList<DistributorRecord>> SearchAsync(int companyId, string? search);
    Task<DistributorRecord?> GetAsync(int companyId, int customerId);
    Task<int> UpsertAsync(int companyId, int userId, DistributorRecord distributor);
}
