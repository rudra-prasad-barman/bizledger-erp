using System.Security.Claims;
using BizLayer.Interfaces;
using BizLayer.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize]
public sealed class FinancialYearController : Controller
{
    private readonly IFinancialYearService _service;
    private readonly ILogger<FinancialYearController> _logger;

    public FinancialYearController(
        IFinancialYearService service, ILogger<FinancialYearController> logger)
    {
        _service = service;
        _logger = logger;
    }

    [HttpGet("/Admin/FinancialYear/Index")]
    [RequireMenuAccess("admin", MenuAccessOperation.View)]
    public async Task<IActionResult> Index()
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        return View(new FinancialYearPageViewModel
        {
            FinancialYears = await _service.GetAsync(companyId)
        });
    }

    [HttpGet("/Admin/FinancialYear/Data")]
    [RequireMenuAccess("admin", MenuAccessOperation.View)]
    public async Task<IActionResult> Data()
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        return Json(new FinancialYearPageViewModel
        {
            FinancialYears = await _service.GetAsync(companyId)
        });
    }

    [HttpPost("/Admin/FinancialYear/Create")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("admin", MenuAccessOperation.Add)]
    public async Task<IActionResult> Create(CreateFinancialYearViewModel model)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }
        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        try
        {
            var id = await _service.CreateAsync(
                companyId, userId, model.Label, model.StartDate!.Value,
                model.EndDate!.Value, model.IsCurrent);
            return Json(new { success = true, financialYearId = id });
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { success = false, message = exception.Message });
        }
        catch (Exception exception) when (exception is Npgsql.PostgresException or InvalidOperationException)
        {
            _logger.LogWarning(exception, "Financial year creation failed for company {CompanyId}", companyId);
            return Conflict(new { success = false, message = "The financial year overlaps or conflicts with an existing year." });
        }
    }

    [HttpPost("/Admin/FinancialYear/State")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("admin", MenuAccessOperation.Update)]
    public async Task<IActionResult> State(FinancialYearStateViewModel model)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }
        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        try
        {
            await _service.SetStateAsync(
                companyId, userId, model.FinancialYearId, model.IsCurrent, model.IsClosed);
            return Json(new { success = true });
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { success = false, message = exception.Message });
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { success = false, message = "Financial year not found." });
        }
        catch (Npgsql.PostgresException exception)
        {
            _logger.LogWarning(exception, "Financial year update failed for company {CompanyId}", companyId);
            return Conflict(new { success = false, message = "The financial year could not be updated." });
        }
    }

    private IActionResult ValidationFailure() => BadRequest(new
    {
        success = false,
        message = ModelState.Values.SelectMany(value => value.Errors)
            .Select(error => error.ErrorMessage).FirstOrDefault() ?? "Check the financial year details."
    });

    private bool TryIdentity(out int companyId, out int userId)
    {
        companyId = 0;
        userId = 0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId)
            && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }
}
