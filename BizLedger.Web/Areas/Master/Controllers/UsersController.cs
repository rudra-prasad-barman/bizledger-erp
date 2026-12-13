using System.Security.Claims;
using BizLayer.Interfaces;
using BizLayer.AppModel;
using BizLayer.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
namespace BizLedger.Web.Areas.Master.Controllers;

[Area("Master")]
[Authorize]
public sealed class UsersController : Controller
{
    private readonly IUserAdminService _userAdminService;
    private readonly IAdminService _adminService;
    private readonly ILogger<UsersController> _logger;

    public UsersController(
        IUserAdminService userAdminService,
        IAdminService adminService,
        ILogger<UsersController> logger)
    {
        _userAdminService = userAdminService;
        _adminService = adminService;
        _logger = logger;
    }

    [HttpGet]
    [RequireMenuAccess("users", MenuAccessOperation.View)]
    public IActionResult Index()
    {
        return View();
    }

    [HttpGet]
    [RequireMenuAccess("users", MenuAccessOperation.View)]
    public async Task<IActionResult> MenuPermissions()
    {
        if (!TryGetIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        return View(new UserTypeMenuPermissionIndexViewModel
        {
            UserTypes = await _adminService.UserTypesAsync(companyId)
        });
    }

    [HttpPost]
    [RequireMenuAccess("users", MenuAccessOperation.View)]
    public async Task<IActionResult> Data(int draw, int start, int length)
    {
        if (!TryGetIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        var search = Request.Query["search[value]"].FirstOrDefault()
            ?? Request.Form["search[value]"].FirstOrDefault();
        var result = await _userAdminService.SearchAsync(
            companyId,
            search,
            start,
            length);

        var data = result.Items.Select(user => new
        {
            userId = user.UserId,
            userName = user.UserName,
            fullName = user.FullName,
            role = user.Role,
            rank = user.Rank,
            isActive = user.IsActive,
            status = user.IsLocked ? "Locked" : user.IsActive ? "Active" : "Inactive"
        });

        return Json(new
        {
            draw,
            recordsTotal = result.Total,
            recordsFiltered = result.Filtered,
            data
        });
    }

    [HttpGet]
    [RequireMenuAccess("users", MenuAccessOperation.Add)]
    public async Task<IActionResult> Create()
    {
        if (!TryGetIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        var options = await _adminService.UserOptionsAsync(companyId);
        return View(new CreateUserViewModel
        {
            Branches = options.Branches,
            UserTypes = options.UserTypes,
            Designations = options.Designations
        });
    }

    [HttpPost]
    [RequireMenuAccess("users", MenuAccessOperation.Add)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateUserViewModel model)
    {
        if (!TryGetIdentity(out var companyId, out var actorUserId))
        {
            return Forbid();
        }
        if (!ModelState.IsValid)
        {
            return Failure(GetModelErrors(), "VALIDATION_ERROR");
        }

        try
        {
            var userId = await _userAdminService.CreateAsync(
                companyId, actorUserId, model.UserName, model.FullName,
                model.Role, model.Password, model.Rank,
                model.BranchId, model.UserTypeId, model.DesignationId);
            return Json(new
            {
                success = true,
                data = new { userId, redirectUrl = Url.Action(nameof(Index)) },
                message = "User created.",
                code = "OK"
            });
        }
        catch (ArgumentException exception)
        {
            return Failure(exception.Message, "VALIDATION_ERROR");
        }
        catch (PostgresException exception)
        {
            _logger.LogWarning(exception, "User creation rejected for company {CompanyId}", companyId);
            return Failure("User could not be created. Check the user name and password.", "USER_CREATE_FAILED");
        }
    }

    [HttpGet]
    [RequireMenuAccess("users", MenuAccessOperation.Update)]
    public async Task<IActionResult> Edit(int id)
    {
        if (!TryGetIdentity(out var companyId, out _))
        {
            return Forbid();
        }
        var user = await _userAdminService.GetAsync(companyId, id);
        if (user is null)
        {
            return NotFound();
        }

        var options = await _adminService.UserOptionsAsync(
            companyId, user.BranchId, user.UserTypeId, user.DesignationId);
        var model = new EditUserViewModel
        {
            UserId = user.UserId,
            UserName = user.UserName,
            FullName = user.FullName,
            Role = user.Role,
            Rank = user.Rank,
            IsActive = user.IsActive,
            IsLocked = user.IsLocked,
            BranchId = user.BranchId,
            UserTypeId = user.UserTypeId,
            DesignationId = user.DesignationId,
            Branches = options.Branches,
            UserTypes = options.UserTypes,
            Designations = options.Designations
        };
        return View(model);
    }

    [HttpPost]
    [RequireMenuAccess("users", MenuAccessOperation.Update)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(EditUserViewModel model)
    {
        if (!TryGetIdentity(out var companyId, out var actorUserId))
        {
            return Forbid();
        }
        if (!ModelState.IsValid)
        {
            return Failure(GetModelErrors(), "VALIDATION_ERROR");
        }

        try
        {
            await _userAdminService.UpdateAsync(
                companyId, actorUserId, model.UserId, model.FullName,
                model.Role, model.Rank, model.IsActive, model.IsLocked, model.Password,
                model.BranchId, model.UserTypeId, model.DesignationId);
            return Json(new
            {
                success = true,
                data = new { redirectUrl = Url.Action(nameof(Index)) },
                message = "User updated.",
                code = "OK"
            });
        }
        catch (ArgumentException exception)
        {
            return Failure(exception.Message, "VALIDATION_ERROR");
        }
        catch (PostgresException exception)
        {
            _logger.LogWarning(exception, "User update rejected for company {CompanyId}", companyId);
            return Failure("User could not be updated.", "USER_UPDATE_FAILED");
        }
    }

    [HttpGet]
    [RequireMenuAccess("users", MenuAccessOperation.View)]
    public async Task<IActionResult> Details(int id)
    {
        if (!TryGetIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        var user = await _userAdminService.GetAsync(companyId, id);
        return user is null ? NotFound() : View(user);
    }

    [HttpPost]
    [RequireMenuAccess("users", MenuAccessOperation.Delete)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        if (!TryGetIdentity(out var companyId, out var actorUserId))
        {
            return Forbid();
        }

        if (id == actorUserId)
        {
            return Failure("You cannot deactivate your own account.", "SELF_DEACTIVATION_BLOCKED");
        }

        var user = await _userAdminService.GetAsync(companyId, id);
        if (user is null)
        {
            return NotFound();
        }

        if (!user.IsActive)
        {
            return Json(new
            {
                success = true,
                data = new { redirectUrl = Url.Action(nameof(Index)) },
                message = "User is already inactive.",
                code = "OK"
            });
        }

        try
        {
            await _userAdminService.UpdateAsync(
                companyId, actorUserId, user.UserId, user.FullName,
                user.Role, user.Rank, false, user.IsLocked, null,
                user.BranchId, user.UserTypeId, user.DesignationId);
            return Json(new
            {
                success = true,
                data = new { redirectUrl = Url.Action(nameof(Index)) },
                message = "User deactivated.",
                code = "OK"
            });
        }
        catch (ArgumentException exception)
        {
            return Failure(exception.Message, "VALIDATION_ERROR");
        }
        catch (PostgresException exception)
        {
            _logger.LogWarning(exception, "User deactivation rejected for company {CompanyId}", companyId);
            return Failure("User could not be deactivated.", "USER_DELETE_FAILED");
        }
    }

    [HttpGet]
    [RequireMenuAccess("users", MenuAccessOperation.Update)]
    public async Task<IActionResult> TypePermissions(int? id)
    {
        if (!TryGetIdentity(out var companyId, out _))
        {
            return Forbid();
        }
        if (id is null or <= 0)
        {
            // Opened from the menu without a user type: show the user-type list to pick one.
            return RedirectToAction(nameof(MenuPermissions));
        }

        var userType = (await _adminService.UserTypesAsync(companyId))
            .FirstOrDefault(item => item.Id == id);
        if (userType is null)
        {
            return NotFound();
        }

        var permissions = await _userAdminService.GetUserTypePermissionsAsync(companyId, id.Value);
        return View(new UserTypeMenuPermissionsViewModel
        {
            UserTypeId = id.Value,
            UserTypeName = userType.Name,
            Permissions = permissions.Select(permission => new MenuPermissionViewModel
            {
                MenuId = permission.MenuId,
                MenuName = permission.MenuName,
                MenuCode = permission.MenuCode,
                CanView = permission.CanView,
                CanAdd = permission.CanAdd,
                CanUpdate = permission.CanUpdate,
                CanDelete = permission.CanDelete,
                CanExport = permission.CanExport,
                CanApprove = permission.CanApprove
            }).ToList()
        });
    }

    [HttpPost]
    [RequireMenuAccess("users", MenuAccessOperation.Update)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TypePermissions(UserTypeMenuPermissionsViewModel model)
    {
        if (!TryGetIdentity(out var companyId, out var actorUserId))
        {
            return Forbid();
        }
        if (!ModelState.IsValid || model.Permissions is null)
        {
            return Failure(GetModelErrors(), "VALIDATION_ERROR");
        }

        try
        {
            await _userAdminService.SetUserTypePermissionsAsync(
                companyId,
                actorUserId,
                model.UserTypeId,
                model.Permissions.Select(permission => new MenuPermissionInfo(
                    permission.MenuId, permission.MenuName, permission.MenuCode,
                    permission.CanView, permission.CanAdd, permission.CanUpdate,
                    permission.CanDelete, permission.CanExport, permission.CanApprove)).ToArray());
            return Json(new
            {
                success = true,
                data = new { redirectUrl = Url.Action(nameof(MenuPermissions)) },
                message = "User type menu permissions updated.",
                code = "OK"
            });
        }
        catch (InvalidOperationException exception)
        {
            return Failure(exception.Message, "USER_TYPE_PERMISSION_INVALID");
        }
        catch (PostgresException exception)
        {
            _logger.LogWarning(exception, "Permission update rejected for company {CompanyId}", companyId);
            return Failure("Permissions could not be updated.", "PERMISSION_UPDATE_FAILED");
        }
    }

    [HttpGet]
    [RequireMenuAccess("passwords", MenuAccessOperation.AddOrUpdate)]
    public async Task<IActionResult> Passwords()
    {
        if (!TryGetIdentity(out var companyId, out _))
        {
            return Forbid();
        }
        var users = await _userAdminService.SearchAsync(companyId, null, 0, 1000);
        ViewBag.Users = users.Items;
        return View(new PasswordMasterViewModel());
    }

    [HttpPost]
    [RequireMenuAccess("passwords", MenuAccessOperation.AddOrUpdate)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Passwords(PasswordMasterViewModel model)
    {
        if (!TryGetIdentity(out var companyId, out var actorUserId))
        {
            return Forbid();
        }
        if (!ModelState.IsValid)
        {
            return Failure(GetModelErrors(), "VALIDATION_ERROR");
        }

        try
        {
            await _userAdminService.ChangePasswordAsync(
                companyId, actorUserId, model.UserId, model.NewPassword);
            return Json(new
            {
                success = true,
                data = new { },
                message = "Password updated.",
                code = "OK"
            });
        }
        catch (ArgumentException exception)
        {
            return Failure(exception.Message, "VALIDATION_ERROR");
        }
        catch (PostgresException exception)
        {
            _logger.LogWarning(exception, "Password update rejected for company {CompanyId}", companyId);
            return Failure("Password could not be updated.", "PASSWORD_UPDATE_FAILED");
        }
    }

    private bool TryGetIdentity(out int companyId, out int userId)
    {
        companyId = 0;
        userId = 0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId)
            && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }

    private string GetModelErrors()
    {
        return string.Join(" ", ModelState.Values.SelectMany(value => value.Errors)
            .Select(error => error.ErrorMessage));
    }

    private JsonResult Failure(string message, string code) => Json(new
    {
        success = false,
        data = (object?)null,
        message,
        code
    });
}
