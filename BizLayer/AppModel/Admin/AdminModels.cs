namespace BizLayer.AppModel.Admin;

public sealed record AdminOptionInfo(int Id, string Name);

public sealed record AdminMasterInfo(
    int Id,
    string Name,
    string? Address,
    string? Phone,
    bool IsActive);

public sealed record AccountGroupInfo(
    int Id,
    string Name,
    int? ParentId,
    string? ParentName,
    string Nature,
    bool AffectsGrossProfit,
    bool IsSystem);

public sealed record CodeSequenceInfo(
    int Id,
    int FinancialYearId,
    string FinancialYear,
    string SequenceCode,
    bool IsVoucher,
    string Prefix,
    int LastNumber,
    int NextNumber,
    int PadLength);

public sealed record UserAdminOptions(
    IReadOnlyList<AdminOptionInfo> Branches,
    IReadOnlyList<AdminOptionInfo> UserTypes,
    IReadOnlyList<AdminOptionInfo> Designations);
