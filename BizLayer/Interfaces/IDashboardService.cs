using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IDashboardService
{
    Task<DashboardPermissions> GetPermissionsAsync(int companyId, int userId);

    Task<DashboardData> GetDataAsync(
        int companyId,
        DashboardPermissions permissions,
        string range,
        DateOnly? from,
        DateOnly? to,
        string? bcode);
}
