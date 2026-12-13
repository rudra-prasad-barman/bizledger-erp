namespace DBLayer.Data.Vendor;

public interface IAdoVendor
{
    Task<IReadOnlyList<DBLayer.Entities.VendorRecord>> SearchAsync(int companyId, string? search);
    Task<DBLayer.Entities.VendorRecord?> GetAsync(int companyId, int vendorId);
    Task<int> UpsertAsync(int companyId, int userId, DBLayer.Entities.VendorRecord vendor);
}
