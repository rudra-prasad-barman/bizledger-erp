using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IBranchContextService
{
    Task<BranchContextInfo> GetAsync(int companyId, int userId, string? requestedBCode);
}
