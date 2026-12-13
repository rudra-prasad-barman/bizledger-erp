using System.Security.Claims;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using BizLayer.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize]
public sealed class GstConfigController : Controller
{
    private readonly IGstConfigurationService _service;
    private readonly ILogger<GstConfigController> _logger;

    public GstConfigController(
        IGstConfigurationService service,
        ILogger<GstConfigController> logger)
    {
        _service = service;
        _logger = logger;
    }

    [HttpGet("/Admin/GstConfig/Index")]
    [RequireMenuAccess("gst-config", MenuAccessOperation.View)]
    public async Task<IActionResult> Index()
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        return View(await GetViewModelAsync(companyId));
    }

    [HttpGet("/Admin/GstConfig/Data")]
    [RequireMenuAccess("gst-config", MenuAccessOperation.View)]
    public async Task<IActionResult> Data()
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        return Json(await GetViewModelAsync(companyId));
    }

    private async Task<GstConfigurationViewModel> GetViewModelAsync(int companyId)
    {
        var configuration = await _service.GetAsync(companyId);
        return new GstConfigurationViewModel
        {
            RegistrationType = configuration.RegistrationType,
            Gstin = configuration.Gstin,
            EnableGst = configuration.EnableGst,
            EwayBillThreshold = configuration.EwayBillThreshold,
            EnableReverseCharge = configuration.EnableReverseCharge,
            CompositionTaxRate = configuration.CompositionTaxRate
        };
    }

    [HttpPost("/Admin/GstConfig/Save")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("gst-config", MenuAccessOperation.Update)]
    public async Task<IActionResult> Save(GstConfigurationViewModel model)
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
            await _service.SaveAsync(companyId, userId, new GstConfigurationInfo(
                model.RegistrationType, model.Gstin, model.EnableGst,
                model.EwayBillThreshold, model.EnableReverseCharge, model.CompositionTaxRate));
            return Json(new { success = true, message = "GST settings saved.", code = "OK" });
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { success = false, message = exception.Message });
        }
        catch (KeyNotFoundException exception)
        {
            _logger.LogWarning(exception, "GST settings save failed for company {CompanyId}", companyId);
            return NotFound(new { success = false, message = exception.Message });
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to save GST settings for company {CompanyId}", companyId);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { success = false, message = DbErrorMessage.For(exception, "GST settings could not be saved.") });
        }
    }

    private IActionResult ValidationFailure() => BadRequest(new
    {
        success = false,
        message = ModelState.Values.SelectMany(value => value.Errors)
            .Select(error => error.ErrorMessage).FirstOrDefault() ?? "Check the GST settings."
    });

    private bool TryIdentity(out int companyId, out int userId)
    {
        companyId = 0;
        userId = 0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId)
            && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }
}
