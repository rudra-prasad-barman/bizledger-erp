using System.Security.Claims;
using BizLayer.Interfaces;
using BizLayer.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace BizLedger.Web.Areas.Inventory.Controllers;

[Area("Inventory")]
[Authorize]
public sealed class UnitController : Controller
{
    private readonly IUnitService _service;
    private readonly ILogger<UnitController> _logger;

    public UnitController(IUnitService service, ILogger<UnitController> logger)
    {
        _service = service;
        _logger = logger;
    }

    [HttpGet("/Item/Unit/Index")]
    [RequireMenuAccess("item-master", MenuAccessOperation.View)]
    public async Task<IActionResult> Index()
    {
        if (!TryIdentity(out var companyId))
        {
            return Forbid();
        }

        return View(new UnitPageViewModel { Units = await _service.GetAsync(companyId) });
    }

    [HttpGet("/Item/Unit/Data")]
    [RequireMenuAccess("item-master", MenuAccessOperation.View)]
    public async Task<IActionResult> Data()
    {
        if (!TryIdentity(out var companyId))
        {
            return Forbid();
        }

        return Json(new UnitPageViewModel { Units = await _service.GetAsync(companyId) });
    }

    [HttpPost("/Inventory/Unit/QuickCreate")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("item-master", MenuAccessOperation.Add)]
    public async Task<IActionResult> QuickCreate(string name, string symbol, short decimalPlaces = 3)
    {
        if (!TryIdentity(out var companyId))
        {
            return Forbid();
        }
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(symbol))
        {
            return BadRequest(new { success=false, message="Unit name and symbol are required.", code="VALIDATION_ERROR" });
        }
        var existing = await _service.GetAsync(companyId);
        var match = existing.FirstOrDefault(unit =>
            string.Equals(unit.Symbol, symbol.Trim(), StringComparison.OrdinalIgnoreCase));
        if (match is not null)
        {
            return Conflict(new
            {
                success=false,
                data=new { id=match.UnitId,name=match.Name,symbol=match.Symbol,decimalPlaces=match.DecimalPlaces },
                message=$"Unit already exists: {match.Symbol}",
                code="DUPLICATE_UNIT"
            });
        }
        try
        {
            var unit = new BizLayer.AppModel.UnitInfo(
                0, name.Trim(), symbol.Trim(), null,
                decimalPlaces is <0 or >3 ? (short)3 : decimalPlaces, true);
            await _service.SaveAsync(companyId, unit);
            var created = (await _service.GetAsync(companyId))
                .First(unit => string.Equals(unit.Symbol, symbol.Trim(), StringComparison.OrdinalIgnoreCase));
            return Json(new
            {
                success=true,
                data=new { id=created.UnitId,name=created.Name,symbol=created.Symbol,decimalPlaces=created.DecimalPlaces },
                message="Unit created.",
                code="OK"
            });
        }
        catch (PostgresException)
        {
            return Conflict(new { success=false, message="The unit symbol is already in use.", code="DUPLICATE_UNIT" });
        }
    }

    [HttpPost("/Item/Unit/Save")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("item-master", MenuAccessOperation.AddOrUpdate)]
    public async Task<IActionResult> Save(UnitSaveViewModel model)
    {
        if (!TryIdentity(out var companyId))
        {
            return Forbid();
        }
        if (!ModelState.IsValid)
        {
            return BadRequest(new
            {
                success = false,
                message = ModelState.Values.SelectMany(value => value.Errors)
                    .Select(error => error.ErrorMessage).FirstOrDefault() ?? "Check the unit details."
            });
        }

        try
        {
            await _service.SaveAsync(companyId, new BizLayer.AppModel.UnitInfo(
                model.UnitId, model.Name, model.Symbol, model.UqcCode, model.DecimalPlaces, model.IsActive));
            return Json(new { success = true });
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { success = false, message = exception.Message });
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { success = false, message = "Unit not found." });
        }
        catch (PostgresException exception)
        {
            _logger.LogWarning(exception, "Unit write rejected for company {CompanyId}", companyId);
            return Conflict(new { success = false, message = "The unit symbol is already in use for this company." });
        }
    }

    private bool TryIdentity(out int companyId) =>
        int.TryParse(User.FindFirstValue("companyId"), out companyId);
}
