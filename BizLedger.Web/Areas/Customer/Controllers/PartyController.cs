using System.Security.Claims;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using BizLayer.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.Areas.Customer.Controllers;

[Area("Customer")]
[Authorize]
public sealed class PartyController : Controller
{
    private readonly IPartyService _service;
    private readonly ILogger<PartyController> _logger;

    public PartyController(IPartyService service, ILogger<PartyController> logger)
    {
        _service = service;
        _logger = logger;
    }

    [HttpGet]
    [RequireMenuAccess("customer-party", MenuAccessOperation.View)]
    public async Task<IActionResult> Index(string? search, int start = 0, int length = 25)
    {
        if (!TryIdentity(out var companyId, out _)) return Forbid();
        try
        {
            var result = await _service.SearchAsync(
                companyId, "CUSTOMER", search, Math.Max(0, start), Math.Clamp(length, 1, 100));
            return Json(new
            {
                items = result.Items,
                result.Total,
                result.Filtered,
                states = await _service.GetStatesAsync()
            });
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to list customers for company {CompanyId}", companyId);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = DbErrorMessage.For(exception, "Customers could not be loaded.") });
        }
    }

    [HttpGet]
    [RequireMenuAccess("customer-party", MenuAccessOperation.View)]
    public async Task<IActionResult> Districts(int stateId)
    {
        if (!TryIdentity(out _, out _)) return Forbid();
        if (stateId <= 0) return BadRequest(new { message = "Select a state." });
        return Json(await _service.GetDistrictsAsync(stateId));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("customer-party", MenuAccessOperation.Add)]
    public async Task<IActionResult> Create([FromBody] CustomerPartyViewModel model)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        try
        {
            var id = await _service.CreateAsync(companyId, userId, ToPartyInfo(model, null));
            return Ok(new { id, message = "Customer saved." });
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to create customer for company {CompanyId}", companyId);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = DbErrorMessage.For(exception, "The customer could not be saved.") });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("customer-party", MenuAccessOperation.Update)]
    public async Task<IActionResult> Update([FromBody] CustomerPartyViewModel model)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        if (model.CustomerId <= 0) return BadRequest(new { message = "Select a customer." });
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        try
        {
            var existing = await _service.GetAsync(companyId, "CUSTOMER", model.CustomerId);
            if (existing is null) return NotFound();
            await _service.UpdateAsync(companyId, userId, ToPartyInfo(model, existing));
            return Ok(new { id = model.CustomerId, message = "Customer updated." });
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to update customer {CustomerId}", model.CustomerId);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = DbErrorMessage.For(exception, "The customer could not be updated.") });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("customer-party", MenuAccessOperation.Delete)]
    public async Task<IActionResult> Deactivate(int id)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        var existing = await _service.GetAsync(companyId, "CUSTOMER", id);
        if (existing is null) return NotFound();
        try
        {
            await _service.UpdateAsync(companyId, userId, existing with { IsActive = false });
            return Ok(new { id, message = "Customer marked inactive." });
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to deactivate customer {CustomerId}", id);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = DbErrorMessage.For(exception, "The customer could not be deactivated.") });
        }
    }

    private static PartyInfo ToPartyInfo(CustomerPartyViewModel model, PartyInfo? existing) =>
        new(existing?.PartyId ?? 0, "CUSTOMER", model.Name.Trim(), model.Code,
            model.IsActive, existing?.LedgerId ?? 0, null, null, model.BillingAddress,
            model.ShippingAddress, model.City, model.PinCode, null, null, model.Gstin,
            model.Pan, model.Mobile, model.Email, model.CreditLimit, model.CreditDays,
            null, null, null, null, model.StateId, model.DistrictId, null);

    private bool TryIdentity(out int companyId, out int userId)
    {
        companyId = 0;
        userId = 0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId) &&
               int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }
}
