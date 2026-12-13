using BizLayer.AppModel.Admin;

namespace BizLayer.Interfaces;

public interface IAdminService
{
    Task<IReadOnlyList<AdminMasterInfo>> BranchesAsync(int companyId);
    Task<IReadOnlyList<AdminMasterInfo>> UserTypesAsync(int companyId);
    Task<IReadOnlyList<AdminMasterInfo>> DesignationsAsync(int companyId);
    Task<IReadOnlyList<AccountGroupInfo>> AccountGroupsAsync(int companyId);
    Task<IReadOnlyList<CodeSequenceInfo>> CodeSequencesAsync(int companyId);
    Task<UserAdminOptions> UserOptionsAsync(
        int companyId,
        int? branchId = null,
        int? userTypeId = null,
        int? designationId = null);
    Task SaveBranchAsync(int companyId, int userId, int? id, string name, string? address, string? phone, bool isActive);
    Task SaveUserTypeAsync(int companyId, int userId, int? id, string name, bool isActive);
    Task SaveDesignationAsync(int companyId, int userId, int? id, string name, bool isActive);
    Task CreateAccountGroupAsync(
        int companyId, int userId, string name, int? parentId, string? parentPrimary,
        string nature, bool affectsGrossProfit);
    Task UpdateCodeSequenceAsync(
        int companyId, int userId, int id, string prefix, int startFrom, int padLength);
}
