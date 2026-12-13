using BizLayer.AppModel.Admin;
using BizLayer.Interfaces;
using DBLayer.Data.Admin;
using DBLayer.Entities;

namespace BizLayer.Services.Admin;

public sealed class AdminService : IAdminService
{
    private readonly IAdoAdmin _ado;

    public AdminService(IAdoAdmin ado)
    {
        _ado = ado;
    }

    public async Task<IReadOnlyList<AdminMasterInfo>> BranchesAsync(int companyId) =>
        (await _ado.BranchesAsync(companyId)).Select(Map).ToArray();

    public async Task<IReadOnlyList<AdminMasterInfo>> UserTypesAsync(int companyId) =>
        (await _ado.UserTypesAsync(companyId)).Select(Map).ToArray();

    public async Task<IReadOnlyList<AdminMasterInfo>> DesignationsAsync(int companyId) =>
        (await _ado.DesignationsAsync(companyId)).Select(Map).ToArray();

    public async Task<IReadOnlyList<AccountGroupInfo>> AccountGroupsAsync(int companyId) =>
        (await _ado.AccountGroupsAsync(companyId)).Select(Map).ToArray();

    public async Task<IReadOnlyList<CodeSequenceInfo>> CodeSequencesAsync(int companyId) =>
        (await _ado.CodeSequencesAsync(companyId)).Select(Map).ToArray();

    public async Task<UserAdminOptions> UserOptionsAsync(
        int companyId, int? branchId = null, int? userTypeId = null, int? designationId = null)
    {
        var branches = await _ado.BranchOptionsAsync(companyId, branchId);
        var userTypes = await _ado.UserTypeOptionsAsync(companyId, userTypeId);
        var designations = await _ado.DesignationOptionsAsync(companyId, designationId);
        return new UserAdminOptions(
            branches.Select(option => new AdminOptionInfo(option.Id, option.Name)).ToArray(),
            userTypes.Select(option => new AdminOptionInfo(option.Id, option.Name)).ToArray(),
            designations.Select(option => new AdminOptionInfo(option.Id, option.Name)).ToArray());
    }

    public Task SaveBranchAsync(
        int companyId, int userId, int? id, string name, string? address, string? phone, bool isActive)
    {
        if (id is <= 0)
        {
            throw new ArgumentException("Select a valid branch to update.", nameof(id));
        }

        var normalizedName = RequiredName(name, 120, nameof(name));
        return _ado.SaveBranchAsync(companyId, userId, id, normalizedName,
            NormalizeOptional(address), NormalizeOptional(phone), isActive);
    }

    public Task SaveUserTypeAsync(int companyId, int userId, int? id, string name, bool isActive)
    {
        if (id is <= 0)
        {
            throw new ArgumentException("Select a valid user type to update.", nameof(id));
        }

        return _ado.SaveUserTypeAsync(companyId, userId, id,
            RequiredName(name, 80, nameof(name)), isActive);
    }

    public Task SaveDesignationAsync(int companyId, int userId, int? id, string name, bool isActive)
    {
        if (id is <= 0)
        {
            throw new ArgumentException("Select a valid designation to update.", nameof(id));
        }

        return _ado.SaveDesignationAsync(companyId, userId, id,
            RequiredName(name, 100, nameof(name)), isActive);
    }

    public Task CreateAccountGroupAsync(
        int companyId, int userId, string name, int? parentId, string? parentPrimary,
        string nature, bool affectsGrossProfit)
    {
        var normalizedNature = nature?.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalizedNature))
        {
            normalizedNature = parentPrimary switch
            {
                "Capital Account" or "Current Liabilities" or "Loans (Liability)" or "Suspense A/c" => "LIABILITY",
                "Direct Incomes" or "Indirect Incomes" or "Sales Accounts" => "INCOME",
                "Direct Expenses" or "Indirect Expenses" or "Purchase Accounts" or "Misc. Expenses (ASSET)" => "EXPENSE",
                _ => "ASSET"
            };
        }
        return _ado.CreateAccountGroupAsync(
            companyId, userId, RequiredName(name, 100, nameof(name)),
            parentId, parentPrimary, normalizedNature, affectsGrossProfit);
    }

    public Task UpdateCodeSequenceAsync(
        int companyId, int userId, int id, string prefix, int startFrom, int padLength)
    {
        if (id <= 0)
        {
            throw new ArgumentException("Select a valid code sequence.", nameof(id));
        }
        if (startFrom <= 0)
        {
            throw new ArgumentException("Start From must be a positive number.", nameof(startFrom));
        }
        if (padLength is < 1 or > 10)
        {
            throw new ArgumentException("No Of Digit must be between 1 and 10.", nameof(padLength));
        }
        if (prefix is null || prefix.Length > 20)
        {
            throw new ArgumentException("Prefix cannot exceed 20 characters.", nameof(prefix));
        }

        return _ado.UpdateCodeSequenceAsync(companyId, userId, id, prefix.Trim(), startFrom, padLength);
    }

    private static string RequiredName(string? value, int maxLength, string parameterName)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrEmpty(normalized))
        {
            throw new ArgumentException("A name is required.", parameterName);
        }
        if (normalized.Length > maxLength)
        {
            throw new ArgumentException($"The name cannot exceed {maxLength} characters.", parameterName);
        }
        return normalized;
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static AdminMasterInfo Map(AdminMasterRecord record) =>
        new(record.Id, record.Name, record.Address, record.Phone, record.IsActive);

    private static AccountGroupInfo Map(AccountGroupRecord record) =>
        new(record.Id, record.Name, record.ParentId, record.ParentName, record.Nature,
            record.AffectsGrossProfit, record.IsSystem);

    private static CodeSequenceInfo Map(CodeSequenceRecord record) =>
        new(record.Id, record.FinancialYearId, record.FinancialYear,
            record.SequenceCode, record.IsVoucher,
            record.Prefix, record.LastNumber, record.NextNumber, record.PadLength);
}
