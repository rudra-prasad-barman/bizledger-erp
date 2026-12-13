namespace BizLayer.AppModel;

public sealed record MenuPermissionInfo(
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
