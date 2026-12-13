using BizLayer.AppModel;

namespace BizLayer.Interfaces;

public interface IUserAdminService
{
    Task<(IReadOnlyList<UserAdminInfo> Items, int Total, int Filtered)> SearchAsync(
        int companyId, string? search, int start, int length);
    Task<UserAdminInfo?> GetAsync(int companyId, int userId);
    Task<IReadOnlyList<MenuPermissionInfo>> GetPermissionsAsync(int companyId, int userId);
    Task<IReadOnlyList<MenuPermissionInfo>> GetUserTypePermissionsAsync(int companyId, int userTypeId);
    Task<int> CreateAsync(int companyId, int actorUserId, string userName, string? fullName,
        string role, string password, int rank, int? branchId, int? userTypeId, int? designationId);
    Task UpdateAsync(int companyId, int actorUserId, int userId, string? fullName,
        string role, int rank, bool isActive, bool isLocked, string? password,
        int? branchId, int? userTypeId, int? designationId);
    Task ChangePasswordAsync(int companyId, int actorUserId, int userId, string password);
    Task SetUserTypePermissionsAsync(int companyId, int actorUserId, int userTypeId,
        IReadOnlyList<MenuPermissionInfo> permissions);
}
