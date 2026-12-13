namespace DBLayer.Entities;

public sealed record UserAdminRecord(
    int UserId,
    string UserName,
    string FullName,
    string Role,
    int Rank,
    bool IsActive,
    bool IsLocked,
    DateTime CreatedAt,
    int? BranchId,
    int? UserTypeId,
    int? DesignationId);
