using System.Security.Claims;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace BizLedger.Web.Areas.Distributor.Controllers;

[Area("Distributor")]
[Authorize]
public sealed class PartyController : Controller
{
    private readonly IDistributorService _service;
    private readonly ILogger<PartyController> _logger;

    public PartyController(IDistributorService service, ILogger<PartyController> logger)
    {
        _service = service;
        _logger = logger;
    }

    [HttpGet]
    [RequireMenuAccess("distributor", MenuAccessOperation.View)]
    public async Task<IActionResult> Index(string? search)
    {
        if (!TryIdentity(out var companyId, out _)) return Forbid();
        ViewBag.Search = search;
        return View(await _service.SearchAsync(companyId, search));
    }

    [HttpGet]
    [RequireMenuAccess("distributor", MenuAccessOperation.Add)]
    public IActionResult Create() => View(new DistributorInfo(
        0, "", null, true, 0, null, null, null, null, null, null, null, null, null,
        null, null, null, null));

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("distributor", MenuAccessOperation.Add)]
    public async Task<IActionResult> Create(DistributorInfo model)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        try
        {
            model = model with
            {
                CustomerId = 0,
                LedgerId = 0,
                PhotoPath = null
            };
            var id = await _service.UpsertAsync(companyId, userId, model);
            return OkJson("Distributor saved.", id, "/Distributor/Party/Index");
        }
        catch (Exception ex) { return SaveFailure(ex); }
    }

    [HttpGet]
    [RequireMenuAccess("distributor", MenuAccessOperation.Update)]
    public async Task<IActionResult> Edit(int id)
    {
        if (!TryIdentity(out var companyId, out _)) return Forbid();
        var distributor = await _service.GetAsync(companyId, id);
        return distributor is null ? NotFound() : View(distributor);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("distributor", MenuAccessOperation.Update)]
    public async Task<IActionResult> Edit(DistributorInfo model)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        try
        {
            var existing = await _service.GetAsync(companyId, model.CustomerId);
            if (existing is null) return NotFound();
            model = model with
            {
                LedgerId = existing.LedgerId,
                PhotoPath = existing.PhotoPath
            };
            await _service.UpsertAsync(companyId, userId, model);
            return OkJson("Distributor updated.", model.CustomerId, "/Distributor/Party/Index");
        }
        catch (Exception ex) { return SaveFailure(ex); }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("distributor", MenuAccessOperation.Delete)]
    public async Task<IActionResult> Deactivate(int id)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        try
        {
            await _service.DeactivateAsync(companyId, userId, id);
            return OkJson("Distributor marked inactive.", id, "/Distributor/Party/Index");
        }
        catch (Exception ex) { return SaveFailure(ex); }
    }

    [HttpGet("/Distributor/Party/ICard")]
    [RequireMenuAccess("distributor-icard", MenuAccessOperation.View)]
    public async Task<IActionResult> ICard(int? id)
    {
        if (!TryIdentity(out var companyId, out _)) return Forbid();
        ViewBag.Distributors = await _service.SearchAsync(companyId, null);
        var distributor = id.HasValue ? await _service.GetAsync(companyId, id.Value) : null;
        return View(distributor);
    }

    private JsonResult SaveFailure(Exception ex)
    {
        var message = ex is PostgresException postgres ? postgres.MessageText : ex.Message;
        _logger.LogWarning(ex, "Distributor operation failed");
        return Json(new { success = false, data = (object?)null, message, code = "DISTRIBUTOR_SAVE_FAILED" });
    }

    private JsonResult OkJson(string message, int id, string redirectUrl) =>
        Json(new { success = true, data = new { id, redirectUrl }, message, code = "OK" });

    private bool TryIdentity(out int companyId, out int userId)
    {
        companyId = 0;
        userId = 0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId) &&
               int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }
}
