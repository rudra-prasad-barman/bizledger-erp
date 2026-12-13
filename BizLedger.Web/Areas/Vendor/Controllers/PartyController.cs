using System.Security.Claims;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace BizLedger.Web.Areas.Vendor.Controllers;

[Area("Vendor")]
[Authorize]
public sealed class PartyController : Controller
{
    private readonly IVendorService _service;
    private readonly ILogger<PartyController> _logger;

    public PartyController(IVendorService service, ILogger<PartyController> logger)
    {
        _service = service;
        _logger = logger;
    }

    [HttpGet]
    [RequireMenuAccess("vendor", MenuAccessOperation.View)]
    public async Task<IActionResult> Index(string? search)
    {
        if (!TryIdentity(out var companyId, out _)) return Forbid();
        ViewBag.Search = search;
        return View(await _service.SearchAsync(companyId, search));
    }

    [HttpGet]
    [RequireMenuAccess("vendor", MenuAccessOperation.Add)]
    public IActionResult Create() => View(new VendorInfo(
        0, "", null, true, 0,
        null, null, null, null, null, null, null, null, null, null,
        null, null, null, null, 0, null));

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("vendor", MenuAccessOperation.Add)]
    public async Task<IActionResult> Create(VendorInfo model)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        try
        {
            model = model with
            {
                VendorId = 0,
                Code = null,
                LedgerId = 0,
                PhotoPath = null
            };
            var id = await _service.UpsertAsync(companyId, userId, model);
            return OkJson("Vendor saved.", id, "/Vendor/Party/Index");
        }
        catch (Exception ex) { return SaveFailure(ex); }
    }

    [HttpGet]
    [RequireMenuAccess("vendor", MenuAccessOperation.Update)]
    public async Task<IActionResult> Edit(int id)
    {
        if (!TryIdentity(out var companyId, out _)) return Forbid();
        var vendor = await _service.GetAsync(companyId, id);
        return vendor is null ? NotFound() : View(vendor);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("vendor", MenuAccessOperation.Update)]
    public async Task<IActionResult> Edit(VendorInfo model)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        try
        {
            var existing = await _service.GetAsync(companyId, model.VendorId);
            if (existing is null) return NotFound();
            model = model with
            {
                Code = existing.Code,
                LedgerId = existing.LedgerId,
                PhotoPath = existing.PhotoPath
            };
            await _service.UpsertAsync(companyId, userId, model);
            return OkJson("Vendor updated.", model.VendorId, "/Vendor/Party/Index");
        }
        catch (Exception ex) { return SaveFailure(ex); }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("vendor", MenuAccessOperation.Delete)]
    public async Task<IActionResult> Deactivate(int id)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        try
        {
            await _service.DeactivateAsync(companyId, userId, id);
            return OkJson("Vendor marked inactive.", id, "/Vendor/Party/Index");
        }
        catch (Exception ex) { return SaveFailure(ex); }
    }

    private JsonResult SaveFailure(Exception ex)
    {
        var message = ex is PostgresException postgres ? postgres.MessageText : ex.Message;
        _logger.LogWarning(ex, "Vendor operation failed");
        return Json(new { success = false, data = (object?)null, message, code = "VENDOR_SAVE_FAILED" });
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
