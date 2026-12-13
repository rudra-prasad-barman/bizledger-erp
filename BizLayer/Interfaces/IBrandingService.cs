using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IBrandingService
{
    Task<BrandingInfo?> GetAsync(int companyId);
    Task UpdateAsync(int companyId, int userId, string? logoUrl, string? backgroundUrl, decimal opacity);
}
