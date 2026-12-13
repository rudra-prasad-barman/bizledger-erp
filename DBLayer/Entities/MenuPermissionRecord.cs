namespace DBLayer.Entities;

public sealed record MenuPermissionRecord(
    int MenuId,
    string MenuName,
    string? MenuCode,
    bool CanView,
    bool CanAdd,
    bool CanUpdate,
    bool CanDelete,
    bool CanExport,
    bool CanApprove,
    string? Endpoint = null);
