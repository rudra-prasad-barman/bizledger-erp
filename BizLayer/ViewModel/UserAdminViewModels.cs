using System.ComponentModel.DataAnnotations;
using BizLayer.AppModel.Admin;

namespace BizLayer.ViewModel;

public sealed class CreateUserViewModel
{
    [Required, StringLength(60)]
    public string UserName { get; set; } = string.Empty;

    [StringLength(150)]
    public string? FullName { get; set; }

    [Required, StringLength(30)]
    public string Role { get; set; } = "USER";

    [Required, StringLength(200, MinimumLength = 8)]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Range(0, 100)]
    public int Rank { get; set; }

    public int? BranchId { get; set; }
    public int? UserTypeId { get; set; }
    public int? DesignationId { get; set; }
    public IReadOnlyList<AdminOptionInfo> Branches { get; set; } = Array.Empty<AdminOptionInfo>();
    public IReadOnlyList<AdminOptionInfo> UserTypes { get; set; } = Array.Empty<AdminOptionInfo>();
    public IReadOnlyList<AdminOptionInfo> Designations { get; set; } = Array.Empty<AdminOptionInfo>();
}

public sealed class EditUserViewModel
{
    public int UserId { get; set; }
    public string UserName { get; set; } = string.Empty;

    [StringLength(150)]
    public string? FullName { get; set; }

    [Required, StringLength(30)]
    public string Role { get; set; } = "USER";

    [Range(0, 100)]
    public int Rank { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsLocked { get; set; }
    public int? BranchId { get; set; }
    public int? UserTypeId { get; set; }
    public int? DesignationId { get; set; }
    public IReadOnlyList<AdminOptionInfo> Branches { get; set; } = Array.Empty<AdminOptionInfo>();
    public IReadOnlyList<AdminOptionInfo> UserTypes { get; set; } = Array.Empty<AdminOptionInfo>();
    public IReadOnlyList<AdminOptionInfo> Designations { get; set; } = Array.Empty<AdminOptionInfo>();

    [StringLength(200, MinimumLength = 8)]
    [DataType(DataType.Password)]
    public string? Password { get; set; }
}

public sealed class PasswordMasterViewModel
{
    [Range(1, int.MaxValue)]
    public int UserId { get; set; }

    [Required, StringLength(200, MinimumLength = 4)]
    [DataType(DataType.Password)]
    public string NewPassword { get; set; } = string.Empty;

    [Required, StringLength(200, MinimumLength = 4)]
    [DataType(DataType.Password)]
    [Compare(nameof(NewPassword))]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public sealed class UserTypeMenuPermissionIndexViewModel
{
    public IReadOnlyList<AdminMasterInfo> UserTypes { get; set; } = Array.Empty<AdminMasterInfo>();
}

public sealed class UserTypeMenuPermissionsViewModel
{
    public int UserTypeId { get; set; }
    public string UserTypeName { get; set; } = string.Empty;
    public List<MenuPermissionViewModel> Permissions { get; set; } = [];
}

public sealed class MenuPermissionViewModel
{
    public int MenuId { get; set; }
    public string MenuName { get; set; } = string.Empty;
    public string? MenuCode { get; set; }
    public bool CanView { get; set; }
    public bool CanAdd { get; set; }
    public bool CanUpdate { get; set; }
    public bool CanDelete { get; set; }
    public bool CanExport { get; set; }
    public bool CanApprove { get; set; }
}
