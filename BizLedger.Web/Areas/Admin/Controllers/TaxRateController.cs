using System.Security.Claims;
using BizLayer.Interfaces;
using BizLayer.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize]
public sealed class TaxRateController : Controller
{
    private readonly IMasterService _service;
    private readonly ILogger<TaxRateController> _logger;

    public TaxRateController(IMasterService service, ILogger<TaxRateController> logger)
    {
        _service = service;
        _logger = logger;
    }

    [HttpGet("/Admin/TaxRate/Index")]
    [RequireMenuAccess("tax-rate", MenuAccessOperation.View)]
    public async Task<IActionResult> Index()
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        return View(await _service.TaxRatesAsync(companyId));
    }

    [HttpGet("/Admin/TaxRate/Data")]
    [RequireMenuAccess("tax-rate", MenuAccessOperation.View)]
    public async Task<IActionResult> Data()
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        return Json(await _service.TaxRatesAsync(companyId));
    }

    [HttpPost("/Admin/TaxRate/Save")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("tax-rate", MenuAccessOperation.AddOrUpdate)]
    public async Task<IActionResult> Save(TaxRateViewModel model)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            return BadRequest(new
            {
                success = false,
                message = ModelState.Values.SelectMany(value => value.Errors)
                    .Select(error => error.ErrorMessage).FirstOrDefault() ?? "Check the tax slab."
            });
        }
        if (model.GstRate != decimal.Round(model.GstRate, 2))
        {
            return BadRequest(new
            {
                success = false,
                message = "GST rate can have at most two decimal places."
            });
        }

        try
        {
            var label = string.IsNullOrWhiteSpace(model.Label)
                ? $"GST {model.GstRate:0.##}%"
                : model.Label.Trim();
            var componentRate = decimal.Round(model.GstRate / 2m, 2);
            await _service.SaveTaxAsync(
                companyId, userId, model.Id, label, model.GstRate,
                componentRate, componentRate, model.GstRate, model.IsActive);
            return Json(new { success = true, message = "GST tax slab saved.", code = "OK" });
        }
        catch (Exception exception) when (exception is ArgumentException or Npgsql.PostgresException)
        {
            _logger.LogWarning(exception, "GST tax slab save failed for company {CompanyId}", companyId);
            return BadRequest(new
            {
                success = false,
                message = exception is Npgsql.PostgresException postgres
                    ? postgres.MessageText
                    : exception.Message
            });
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to save GST tax slab for company {CompanyId}", companyId);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { success = false, message = "The GST tax slab could not be saved." });
        }
    }

    private bool TryIdentity(out int companyId, out int userId)
    {
        companyId = 0;
        userId = 0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId)
            && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }
}
