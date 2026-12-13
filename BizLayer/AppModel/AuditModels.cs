namespace BizLayer.AppModel;

public sealed record AuditFilterOption(int Id, string Name);

public sealed record AuditRecord(
    long Id,
    string TableName,
    string RecordId,
    string Operation,
    int? UserId,
    string? UserName,
    string? IpAddress,
    DateTime ChangedAt,
    string? OldData,
    string? NewData);

public sealed record AuditFilterOptions(
    IReadOnlyList<string> Tables,
    IReadOnlyList<AuditFilterOption> Users);

public sealed record AuditSearchFilter(
    string? TableName,
    string? RecordId,
    int? UserId,
    string? Operation,
    DateTime? From,
    DateTime? To,
    int Page,
    string? BCode = null);

public sealed record AuditSearchResult(
    IReadOnlyList<AuditRecord> Rows,
    int Total,
    int Page,
    int PageSize);
