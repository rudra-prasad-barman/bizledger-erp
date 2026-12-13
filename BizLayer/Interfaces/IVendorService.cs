using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IVendorService
{
    Task<IReadOnlyList<VendorInfo>> SearchAsync(int companyId, string? search);
    Task<VendorInfo?> GetAsync(int companyId, int vendorId);
    Task<int> UpsertAsync(int companyId, int userId, VendorInfo vendor);
    Task DeactivateAsync(int companyId, int userId, int vendorId);
}
