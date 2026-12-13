using System.Security.Claims;
using BizLayer.AppModel;
using BizLayer.AppModel.Admin;
using BizLayer.Interfaces;
using BizLayer.ViewModel.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace BizLedger.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize]
public sealed class AdminController : Controller
{
    private readonly IAdminService _service;
    private readonly IMenuService _menuService;
    private readonly ILogger<AdminController> _logger;

    public AdminController(
        IAdminService service, IMenuService menuService, ILogger<AdminController> logger)
    {
        _service = service;
        _menuService = menuService;
        _logger = logger;
    }

    [HttpGet("/Admin/Branch/Index")]
    [RequireMenuAccess("admin", MenuAccessOperation.View)]
    public async Task<IActionResult> Branch()
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        return NamedMasterPage(
            "Branch Master", "Branch name", "/Admin/Branch/Save", true,
            await _service.BranchesAsync(companyId));
    }

    [HttpPost("/Admin/Branch/Save")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("admin", MenuAccessOperation.AddOrUpdate)]
    public async Task<IActionResult> SaveBranch(
        int? id, string name, string? address, string? phone, bool isActive = true)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        return await SaveAsync(
            () => _service.SaveBranchAsync(companyId, userId, id, name, address, phone, isActive),
            "/Admin/Branch/Index", "Branch saved.");
    }

    [HttpGet("/Admin/UserType/Index")]
    [RequireMenuAccess("admin", MenuAccessOperation.View)]
    public async Task<IActionResult> UserType()
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        return NamedMasterPage(
            "User Type Master", "User type", "/Admin/UserType/Save", false,
            await _service.UserTypesAsync(companyId));
    }

    [HttpPost("/Admin/UserType/Save")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("admin", MenuAccessOperation.AddOrUpdate)]
    public async Task<IActionResult> SaveUserType(int? id, string name, bool isActive = true)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        return await SaveAsync(
            () => _service.SaveUserTypeAsync(companyId, userId, id, name, isActive),
            "/Admin/UserType/Index", "User type saved.");
    }

    [HttpGet("/Admin/Designation/Index")]
    [RequireMenuAccess("admin", MenuAccessOperation.View)]
    public async Task<IActionResult> Designation()
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        return NamedMasterPage(
            "Designation Master", "Designation", "/Admin/Designation/Save", false,
            await _service.DesignationsAsync(companyId));
    }

    [HttpPost("/Admin/Designation/Save")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("admin", MenuAccessOperation.AddOrUpdate)]
    public async Task<IActionResult> SaveDesignation(int? id, string name, bool isActive = true)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        return await SaveAsync(
            () => _service.SaveDesignationAsync(companyId, userId, id, name, isActive),
            "/Admin/Designation/Index", "Designation saved.");
    }

    [HttpGet("/Admin/AccountsGroup/Index")]
    [RequireMenuAccess("admin", MenuAccessOperation.View)]
    public async Task<IActionResult> AccountsGroup()
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        var groups = await _service.AccountGroupsAsync(companyId);
        return View("~/Areas/Admin/Views/Admin/AccountsGroup.cshtml", new AccountsGroupViewModel
        {
            Items = groups,
            ParentGroups = groups.Select(group => new AdminOptionInfo(group.Id, group.Name)).ToArray()
        });
    }

    [HttpPost("/Admin/AccountsGroup/Save")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("admin", MenuAccessOperation.Add)]
    public async Task<IActionResult> SaveAccountsGroup(
        string name, int? parentId, string? parentPrimary, string? nature, bool affectsGrossProfit)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        var primaryNames = new HashSet<string>(new[] {
            "Capital Account","Current Assets","Current Liabilities","Direct Expenses","Direct Incomes",
            "Fixed Assets","Indirect Expenses","Indirect Incomes","Investments","Loans (Liability)",
            "Misc. Expenses (ASSET)","Purchase Accounts","Sales Accounts","Suspense A/c","Branch / Divisions"
        }, StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(parentPrimary) && !primaryNames.Contains(parentPrimary))
        {
            var parent = (await _service.AccountGroupsAsync(companyId))
                .FirstOrDefault(group => string.Equals(group.Name, parentPrimary, StringComparison.OrdinalIgnoreCase));
            parentId = parent?.Id;
            parentPrimary = null;
        }

        return await SaveAsync(
            () => _service.CreateAccountGroupAsync(
                companyId, userId, name, parentId, parentPrimary, nature ?? "", affectsGrossProfit),
            "/Admin/AccountsGroup/Index", "Account group created.");
    }

    [HttpGet("/Admin/CodeSequence/Index")]
    [RequireMenuAccess("admin", MenuAccessOperation.View)]
    public async Task<IActionResult> CodeSequence()
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        var visibleMenuNames = GetVisibleMenuNames(
            await _menuService.GetMenuTreeAsync(companyId, userId));
        return View("~/Areas/Admin/Views/Admin/CodeSequence.cshtml", new CodeSequencePageViewModel
        {
            Items = (await _service.CodeSequencesAsync(companyId))
                .Where(item => IsSequenceVisible(item, visibleMenuNames))
                .ToArray()
        });
    }

    [HttpPost("/Admin/CodeSequence/Save")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("admin", MenuAccessOperation.Update)]
    public async Task<IActionResult> SaveCodeSequence(UpdateCodeSequenceViewModel model)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }
        var sequence = (await _service.CodeSequencesAsync(companyId))
            .FirstOrDefault(item => item.Id == model.Id);
        var visibleMenuNames = GetVisibleMenuNames(
            await _menuService.GetMenuTreeAsync(companyId, userId));
        if (sequence is null || !IsSequenceVisible(sequence, visibleMenuNames))
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            var errors = ModelState
                .Where(entry => entry.Value?.Errors.Count > 0)
                .ToDictionary(
                    entry => entry.Key,
                    entry => entry.Value!.Errors.Select(error =>
                        string.IsNullOrWhiteSpace(error.ErrorMessage) ? "Invalid value." : error.ErrorMessage).ToArray());
            return Failure("Check the highlighted code sequence fields.", "VALIDATION_ERROR", errors);
        }

        try
        {
            await _service.UpdateCodeSequenceAsync(
                companyId, userId, model.Id, model.Prefix, model.StartFrom, model.PadLength);
            return Json(new
            {
                success = true,
                data = new { redirectUrl = "/Admin/CodeSequence/Index" },
                message = "Code sequence saved.",
                code = "OK"
            });
        }
        catch (ArgumentException exception)
        {
            var field = exception.ParamName switch
            {
                "prefix" => "Prefix",
                "startFrom" => "StartFrom",
                "padLength" => "PadLength",
                _ => string.Empty
            };
            var errors = string.IsNullOrEmpty(field)
                ? null
                : new Dictionary<string, string[]> { [field] = new[] { exception.Message } };
            return Failure(exception.Message, "VALIDATION_ERROR", errors);
        }
        catch (InvalidOperationException exception)
        {
            return Failure(exception.Message, "CODE_SEQUENCE_UPDATE_REJECTED");
        }
        catch (PostgresException exception)
        {
            _logger.LogWarning(exception, "Code sequence update rejected for company {CompanyId}", companyId);
            return Failure("The code sequence could not be saved.", "CODE_SEQUENCE_UPDATE_FAILED");
        }
    }

    private IActionResult NamedMasterPage(
        string title, string nameLabel, string saveUrl, bool hasBranchDetails,
        IReadOnlyList<AdminMasterInfo> items) =>
        View("~/Areas/Admin/Views/Admin/NamedMaster.cshtml", new NamedMasterViewModel
        {
            Title = title,
            NameLabel = nameLabel,
            SaveUrl = saveUrl,
            HasBranchDetails = hasBranchDetails,
            Items = items
        });

    private async Task<IActionResult> SaveAsync(
        Func<Task> save, string redirectUrl, string successMessage)
    {
        try
        {
            await save();
            return Json(new
            {
                success = true,
                data = new { redirectUrl },
                message = successMessage,
                code = "OK"
            });
        }
        catch (ArgumentException ex)
        {
            return Failure(ex.Message, "VALIDATION_ERROR");
        }
        catch (InvalidOperationException ex)
        {
            return Failure(ex.Message, "ADMIN_RECORD_NOT_FOUND");
        }
        catch (PostgresException ex)
        {
            _logger.LogWarning(ex, "Admin master write rejected for company {CompanyId}", User.FindFirstValue("companyId"));
            return Failure("The record could not be saved. Check for duplicate names or invalid references.", "ADMIN_SAVE_FAILED");
        }
    }

    private JsonResult Failure(string message, string code, object? errors = null) => Json(new
    {
        success = false,
        data = (object?)null,
        message,
        code,
        errors
    });

    private bool TryIdentity(out int companyId, out int userId)
    {
        companyId = 0;
        userId = 0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId)
            && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }

    private static HashSet<string> GetVisibleMenuNames(IReadOnlyList<MenuNode> menus)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pending = new Stack<MenuNode>(menus);
        while (pending.TryPop(out var menu))
        {
            names.Add(menu.Name);
            foreach (var child in menu.Children)
            {
                pending.Push(child);
            }
        }

        return names;
    }

    private static bool IsSequenceVisible(
        CodeSequenceInfo sequence, IReadOnlySet<string> visibleMenuNames)
    {
        var menuName = sequence.SequenceCode switch
        {
            "PTR" => "Add Partner",
            "DST" => "Add Distributor",
            "VND" => "Add Vendor",
            "EMP" => "Employee Registration",
            "STK" => "Stock Entry",
            "SALE" => "Sale Entry",
            "PURCHASE" => "Purchase Entry",
            _ => null
        };
        return menuName is not null && visibleMenuNames.Contains(menuName);
    }
}
