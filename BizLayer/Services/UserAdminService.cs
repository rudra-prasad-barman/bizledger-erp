using BizLayer.Interfaces;
using BizLayer.AppModel;
using DBLayer.Entities;
using DBLayer.Repositories;

namespace BizLayer.Services;

public sealed class UserAdminService : IUserAdminService
{
    private readonly UserAdminRepository _repository;
    private readonly MenuAccessCache? _cache;

    public UserAdminService(UserAdminRepository repository, MenuAccessCache? cache = null)
    {
        _repository = repository;
        _cache = cache;
    }

    public async Task<(IReadOnlyList<UserAdminInfo> Items, int Total, int Filtered)> SearchAsync(
        int companyId, string? search, int start, int length)
    {
        var result = await _repository.SearchAsync(companyId, search, start, length);
        var items = result.Items.Select(item => new UserAdminInfo(
            item.UserId, item.UserName, item.FullName, item.Role, item.Rank,
            item.IsActive, item.IsLocked, item.CreatedAt,
            item.BranchId, item.UserTypeId, item.DesignationId)).ToArray();
        return (items, result.Total, result.Filtered);
    }

    public async Task<UserAdminInfo?> GetAsync(int companyId, int userId)
    {
        var item = await _repository.GetAsync(companyId, userId);
        return item is null ? null : new UserAdminInfo(
            item.UserId, item.UserName, item.FullName, item.Role, item.Rank,
            item.IsActive, item.IsLocked, item.CreatedAt,
            item.BranchId, item.UserTypeId, item.DesignationId);
    }

    public Task<IReadOnlyList<MenuPermissionInfo>> GetPermissionsAsync(int companyId, int userId) =>
        _cache is null
            ? LoadPermissionsAsync(companyId, userId)
            : _cache.GetOrLoadAsync("permissions", companyId, userId, () => LoadPermissionsAsync(companyId, userId));

    private async Task<IReadOnlyList<MenuPermissionInfo>> LoadPermissionsAsync(int companyId, int userId)
    {
        var items = await _repository.GetMenusAsync(companyId, userId);
        return items.Select(item => new MenuPermissionInfo(
            item.MenuId, item.MenuName, item.MenuCode, item.CanView, item.CanAdd,
            item.CanUpdate, item.CanDelete, item.CanExport, item.CanApprove, item.Endpoint)).ToArray();
    }

    public async Task<IReadOnlyList<MenuPermissionInfo>> GetUserTypePermissionsAsync(
        int companyId, int userTypeId)
    {
        var items = await _repository.GetUserTypeMenusAsync(companyId, userTypeId);
        return items.Select(item => new MenuPermissionInfo(
            item.MenuId, item.MenuName, item.MenuCode, item.CanView, item.CanAdd,
            item.CanUpdate, item.CanDelete, item.CanExport, item.CanApprove, item.Endpoint)).ToArray();
    }

    public async Task<int> CreateAsync(
        int companyId, int actorUserId, string userName, string? fullName,
        string role, string password, int rank, int? branchId, int? userTypeId, int? designationId)
    {
        ValidateNameAndPassword(userName, password);
        ValidateBranch(role, branchId);
        var newUserId = await _repository.CreateAsync(
            companyId, actorUserId, userName.Trim(), fullName?.Trim(), role.Trim(), password, rank,
            branchId, userTypeId, designationId);
        _cache?.Clear();
        return newUserId;
    }

    public async Task UpdateAsync(
        int companyId, int actorUserId, int userId, string? fullName,
        string role, int rank, bool isActive, bool isLocked, string? password,
        int? branchId, int? userTypeId, int? designationId)
    {
        if (string.IsNullOrWhiteSpace(role))
        {
            throw new ArgumentException("Role is required.", nameof(role));
        }
        ValidateBranch(role, branchId);
        if (!string.IsNullOrWhiteSpace(password) && password.Length < 8)
        {
            throw new ArgumentException("Password must contain at least 8 characters.", nameof(password));
        }
        await _repository.UpdateAsync(
            companyId, actorUserId, userId, fullName?.Trim(), role.Trim(), rank,
            isActive, isLocked, password, branchId, userTypeId, designationId);
        _cache?.Clear();
    }

    public Task ChangePasswordAsync(
        int companyId, int actorUserId, int userId, string password)
    {
        if (userId <=         0)
        {
            throw new ArgumentException("Select a valid user.", nameof(userId));
        }
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
        {
            throw new ArgumentException("Password must contain at least 8 characters.", nameof(password));
        }
        return _repository.ChangePasswordAsync(companyId, actorUserId, userId, password);
    }

    public async Task SetUserTypePermissionsAsync(
        int companyId, int actorUserId, int userTypeId,
        IReadOnlyList<MenuPermissionInfo> permissions)
    {
        if (userTypeId <= 0)
        {
            throw new ArgumentException("Select a valid user type.", nameof(userTypeId));
        }

        var normalizedPermissions = permissions.Select(permission => permission with
        {
            CanAdd = permission.CanView && permission.CanAdd,
            CanUpdate = permission.CanView && permission.CanUpdate,
            CanDelete = permission.CanView && permission.CanDelete,
            CanExport = permission.CanView && permission.CanExport,
            CanApprove = permission.CanView && permission.CanApprove
        }).ToArray();

        await _repository.SetUserTypePermissionsAsync(
            companyId,
            actorUserId,
            userTypeId,
            normalizedPermissions.Select(permission => new MenuPermissionRecord(
                permission.MenuId, permission.MenuName, permission.MenuCode,
                permission.CanView, permission.CanAdd, permission.CanUpdate,
                permission.CanDelete, permission.CanExport, permission.CanApprove)).ToArray());
        _cache?.Clear();
    }

    // Only ADMIN and HEAD OFFICE work across branches. Any other role without a branch cannot open
    // the dashboard or post anything ("The user does not have an active assigned branch").
    private static void ValidateBranch(string? role, int? branchId)
    {
        var normalized = role?.Trim().ToUpperInvariant();
        if (normalized is not ("ADMIN" or "HEAD OFFICE") && branchId is null or <= 0)
        {
            throw new ArgumentException("Select a branch for this user. Only ADMIN and HEAD OFFICE users work without a branch.", "branchId");
        }
    }

    private static void ValidateNameAndPassword(string userName, string password)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            throw new ArgumentException("User name is required.", nameof(userName));
        }
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
        {
            throw new ArgumentException("Password must contain at least 8 characters.", nameof(password));
        }
    }
}
