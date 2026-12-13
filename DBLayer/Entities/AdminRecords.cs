namespace DBLayer.Entities;

public sealed record AdminOptionRecord(int Id, string Name);

public sealed record AdminMasterRecord(
    int Id,
    string Name,
    string? Address,
    string? Phone,
    bool IsActive);

public sealed record AccountGroupRecord(
    int Id,
    string Name,
    int? ParentId,
    string? ParentName,
    string Nature,
    bool AffectsGrossProfit,
    bool IsSystem);

public sealed record CodeSequenceRecord(
    int Id,
    int FinancialYearId,
    string FinancialYear,
    string SequenceCode,
    bool IsVoucher,
    string Prefix,
    int LastNumber,
    int NextNumber,
    int PadLength);
