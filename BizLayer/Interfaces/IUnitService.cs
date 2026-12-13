using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IUnitService
{
    Task<IReadOnlyList<UnitInfo>> GetAsync(int companyId);
    Task SaveAsync(int companyId, UnitInfo unit);
}
