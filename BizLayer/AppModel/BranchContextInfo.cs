namespace BizLayer.AppModel;

public sealed record BranchOptionInfo(int? Id, string? BCode, string Name);

public sealed record BranchContextInfo(
    bool CanSelectBranch,
    int? BranchId,
    string? BCode,
    string BranchName,
    IReadOnlyList<BranchOptionInfo> Branches);
