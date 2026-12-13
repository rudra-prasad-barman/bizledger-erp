using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IMenuService
{
    Task<IReadOnlyList<MenuNode>> GetMenuTreeAsync(int companyId, int userId);
}
