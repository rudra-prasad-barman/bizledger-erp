using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IGstConfigurationService
{
    Task<GstConfigurationInfo> GetAsync(int companyId);
    Task SaveAsync(int companyId, int userId, GstConfigurationInfo configuration);
}
