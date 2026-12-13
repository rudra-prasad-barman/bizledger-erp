using System.Security.Claims;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace BizLedger.Web.Areas.Partner.Controllers;

[Area("Partner")]
[Authorize]
public sealed class PartnerController : Controller
{
    private readonly IPartnerService _service;
    private readonly ILogger<PartnerController> _logger;
    private readonly IBranchContextService _branchContextService;

    public PartnerController(
        IPartnerService service,
        ILogger<PartnerController> logger,
        IBranchContextService branchContextService)
    {
        _service = service;
        _logger = logger;
        _branchContextService = branchContextService;
    }

    [HttpGet]
    [RequireMenuAccess("partner", MenuAccessOperation.View)]
    public async Task<IActionResult> Index(string? search)
    {
        if (!TryIdentity(out var companyId, out _)) return Forbid();
        return View(await _service.SearchAsync(companyId, search));
    }

    [HttpGet]
    [RequireMenuAccess("partner", MenuAccessOperation.Add)]
    public IActionResult Create() => View(new PartnerInfo(
        0, "", "", null, null, null, null, null, null, null, 0, true));

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("partner", MenuAccessOperation.Add)]
    public async Task<IActionResult> Create(PartnerInfo model)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        try
        {
            model = model with { PhotoPath = null };
            var id = await _service.UpsertAsync(companyId, userId, model);
            return OkJson("Partner saved.", id);
        }
        catch (Exception ex) { return SaveFailure(ex); }
    }

    [HttpGet]
    [RequireMenuAccess("partner", MenuAccessOperation.Update)]
    public async Task<IActionResult> Edit(int id)
    {
        if (!TryIdentity(out var companyId, out _)) return Forbid();
        var partner = await _service.GetAsync(companyId, id);
        return partner is null ? NotFound() : View(partner);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("partner", MenuAccessOperation.Update)]
    public async Task<IActionResult> Edit(PartnerInfo model)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        try
        {
            var existing = await _service.GetAsync(companyId, model.PartnerId);
            if (existing is null) return NotFound();
            await _service.UpsertAsync(companyId, userId, model with {
                PartnerCode = existing.PartnerCode,
                LinkedLedgerId = existing.LinkedLedgerId,
                PhotoPath = existing.PhotoPath
            });
            return OkJson("Partner updated.", model.PartnerId);
        }
        catch (Exception ex) { return SaveFailure(ex); }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("partner", MenuAccessOperation.Delete)]
    public async Task<IActionResult> Deactivate(int id)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        try
        {
            await _service.DeactivateAsync(companyId, userId, id);
            return OkJson("Partner marked inactive.", id);
        }
        catch (Exception ex) { return SaveFailure(ex); }
    }

    [HttpGet("/Partner/Partner/ICard")]
    [RequireMenuAccess("partner", MenuAccessOperation.View)]
    public async Task<IActionResult> ICard(int? id)
    {
        if (!TryIdentity(out var companyId, out _)) return Forbid();
        ViewBag.Partners = await _service.SearchAsync(companyId, null);
        PartnerInfo? partner = id.HasValue ? await _service.GetAsync(companyId, id.Value) : null;
        return View(partner);
    }

    [HttpGet("/Partner/Partner/Investment")]
    [RequireMenuAccess("partner", MenuAccessOperation.View)]
    public async Task<IActionResult> Investment(
        DateTime? from, DateTime? to, int? partnerId, string? bCode = null)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        BranchContextInfo branchContext;
        try
        {
            branchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        ViewBag.BranchContext = branchContext;
        ViewBag.Partners = await _service.PartnerOptionsAsync(companyId);
        ViewBag.Banks = await _service.BankOptionsAsync(companyId, branchContext.BCode);
        ViewBag.PaymentModes = await _service.PaymentModeOptionsAsync(companyId);
        ViewBag.From = from;
        ViewBag.To = to;
        ViewBag.PartnerId = partnerId;
        return View(await _service.InvestmentsAsync(companyId, from, to, partnerId, branchContext.BCode));
    }

    [HttpPost("/Partner/Partner/Investment/Post")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("partner", MenuAccessOperation.Add)]
    public async Task<IActionResult> PostInvestment(
        int partnerId, DateTime investmentDate, decimal amount,
        int? paymentModeId, int? bankAccountId, string? remarks, string? bCode)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        try
        {
            var branchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
            if (branchContext.BCode is null)
            {
                return BadRequest("Select one branch before posting an investment.");
            }
            var id = await _service.PostInvestmentAsync(
                companyId, userId, partnerId, investmentDate, amount,
                paymentModeId, bankAccountId, remarks, branchContext.BCode);
            return OkJson("Partner investment posted.", id);
        }
        catch (Exception ex) { return SaveFailure(ex); }
    }

    private JsonResult SaveFailure(Exception ex)
    {
        var message = ex is PostgresException p ? p.MessageText : ex.Message;
        _logger.LogWarning(ex, "Partner operation failed");
        return Json(new { success = false, data = (object?)null, message, code = "PARTNER_SAVE_FAILED" });
    }
    private JsonResult OkJson(string message, object? data) =>
        Json(new { success = true, data, message, code = "OK" });
    private bool TryIdentity(out int companyId, out int userId)
    {
        companyId=0; userId=0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId) &&
               int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }
}
