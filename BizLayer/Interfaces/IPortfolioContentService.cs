using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IPortfolioContentService
{
    Task<PortfolioContentInfo> GetAsync(int companyId);
    Task SaveAsync(int companyId, int userId, PortfolioContentInfo content);
}
