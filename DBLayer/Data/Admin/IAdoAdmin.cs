using DBLayer.Entities;

namespace DBLayer.Data.Admin;

public interface IAdoAdmin
{
    Task<IReadOnlyList<AdminMasterRecord>> BranchesAsync(int companyId);
    Task<IReadOnlyList<AdminMasterRecord>> UserTypesAsync(int companyId);
    Task<IReadOnlyList<AdminMasterRecord>> DesignationsAsync(int companyId);
    Task<IReadOnlyList<AccountGroupRecord>> AccountGroupsAsync(int companyId);
    Task<IReadOnlyList<CodeSequenceRecord>> CodeSequencesAsync(int companyId);
    Task<IReadOnlyList<AdminOptionRecord>> BranchOptionsAsync(int companyId, int? selectedId);
    Task<IReadOnlyList<AdminOptionRecord>> UserTypeOptionsAsync(int companyId, int? selectedId);
    Task<IReadOnlyList<AdminOptionRecord>> DesignationOptionsAsync(int companyId, int? selectedId);
    Task SaveBranchAsync(int companyId, int userId, int? id, string name, string? address, string? phone, bool isActive);
    Task SaveUserTypeAsync(int companyId, int userId, int? id, string name, bool isActive);
    Task SaveDesignationAsync(int companyId, int userId, int? id, string name, bool isActive);
    Task CreateAccountGroupAsync(
        int companyId, int userId, string name, int? parentId, string? parentPrimary,
        string nature, bool affectsGrossProfit);
    Task UpdateCodeSequenceAsync(
        int companyId, int userId, int id, string prefix, int startFrom, int padLength);
}
