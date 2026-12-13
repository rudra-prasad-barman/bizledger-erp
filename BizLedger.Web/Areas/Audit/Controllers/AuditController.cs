using System.Security.Claims;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using BizLayer.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.Areas.Audit.Controllers;

[Area("Audit")]
[Authorize]
public sealed class AuditController : Controller
{
    private readonly IAuditService _service;
    private readonly IBranchContextService _branchContextService;

    public AuditController(IAuditService service, IBranchContextService branchContextService)
    {
        _service = service;
        _branchContextService = branchContextService;
    }

    [HttpGet]
    [RequireMenuAccess("audit", MenuAccessOperation.View)]
    public async Task<IActionResult> Index(AuditSearchViewModel model)
    {
        if (!int.TryParse(User.FindFirstValue("companyId"), out var companyId))
        {
            return Forbid();
        }

        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return Forbid();
        }

        BranchContextInfo branchContext;
        try
        {
            branchContext = await _branchContextService.GetAsync(companyId, userId, model.BCode);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        model.BCode = branchContext.BCode;
        model.Branches = branchContext.Branches;
        ViewBag.BranchContext = branchContext;
        var options = await _service.GetFilterOptionsAsync(companyId);
        model.Tables = options.Tables;
        model.Users = options.Users;

        if (!ModelState.IsValid)
        {
            model.Error = ModelState.Values.SelectMany(x => x.Errors)
                .Select(x => x.ErrorMessage).FirstOrDefault() ?? "Check the audit search filters.";
            return View(model);
        }

        try
        {
            var result = await _service.SearchAsync(companyId, new AuditSearchFilter(
                model.TableName, model.RecordId, model.UserId, model.Operation,
                model.From, model.To, model.Page, model.BCode), branchContext.BCode);
            model.Rows = result.Rows;
            model.Total = result.Total;
            model.Page = result.Page;
        }
        catch (ArgumentException ex)
        {
            model.Error = ex.Message;
        }

        return View(model);
    }
}
