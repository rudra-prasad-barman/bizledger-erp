namespace DBLayer.Entities;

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
