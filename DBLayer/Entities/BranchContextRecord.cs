namespace DBLayer.Entities;

public sealed record BranchOptionRecord(int? Id, string? BCode, string Name);

public sealed record BranchContextRecord(
    bool CanSelectBranch,
    int? BranchId,
    string? BCode,
    string BranchName,
    IReadOnlyList<BranchOptionRecord> Branches);
