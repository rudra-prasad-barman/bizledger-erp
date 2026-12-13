using System.Security.Claims;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using BizLayer.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.Areas.Accounting.Controllers;

[Area("Accounting")]
[Authorize]
public sealed class VoucherController : Controller
{
    private readonly IVoucherService _service;
    private readonly ILogger<VoucherController> _logger;
    private readonly IBranchContextService _branchContextService;

    public VoucherController(
        IVoucherService service,
        ILogger<VoucherController> logger,
        IBranchContextService branchContextService)
    {
        _service = service;
        _logger = logger;
        _branchContextService = branchContextService;
    }

    [HttpGet]
    [RequireMenuAccess("voucher", MenuAccessOperation.View)]
    public async Task<IActionResult> Index(
        string voucherType = "RECEIPT", string? menu = null, string? bCode = null)
    {
        if (!IsVoucherType(voucherType))
        {
            return BadRequest();
        }

        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        try
        {
            ViewBag.BranchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }

        ViewBag.VoucherType = voucherType;
        ViewBag.MenuAlias = string.Equals(menu, "Voucher Register", StringComparison.OrdinalIgnoreCase)
            ? "Voucher Register"
            : null;
        return View();
    }

    [HttpPost]
    [RequireMenuAccess("voucher", MenuAccessOperation.View)]
    public async Task<IActionResult> Data(
        string voucherType, int draw, int start, int length, string? bCode = null)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        try
        {
            var branchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
            var search = Request.Form["search[value]"].FirstOrDefault();
            var result = await _service.SearchAsync(
                companyId, voucherType, search, start, length, branchContext.BCode);
            return Json(new
            {
                draw,
                recordsTotal = result.Total,
                recordsFiltered = result.Filtered,
                data = result.Rows.Select(x => new
                {
                    x.Id,
                    x.Number,
                    date = x.Date.ToString("yyyy-MM-dd"),
                    x.PartyName,
                    x.Status,
                    x.Total
                })
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost]
    [RequireMenuAccess("voucher", MenuAccessOperation.Delete)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(
        long id, string voucherType, string? menu, string? bCode)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        if (!IsVoucherType(voucherType))
        {
            return BadRequest();
        }

        try
        {
            var branchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
            await _service.CancelAsync(
                companyId, userId, id, voucherType, "Cancelled from voucher history",
                branchContext.BCode);
            return Json(new
            {
                success = true,
                data = new { redirectUrl = Url.Action(nameof(Index), new
                    { voucherType, menu, bCode = branchContext.BCode }) },
                message = "Voucher cancelled. Its number and audit history are preserved.",
                code = "OK"
            });
        }
        catch (ArgumentException ex)
        {
            return Json(new { success = false, data = (object?)null, message = ex.Message, code = "VOUCHER_CANCEL_BLOCKED" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to cancel voucher {VoucherId} for company {CompanyId}", id, companyId);
            return Json(new { success = false, data = (object?)null, message = DbErrorMessage.For(ex, "The voucher could not be cancelled."), code = "VOUCHER_CANCEL_FAILED" });
        }
    }

    [HttpGet]
    [RequireMenuAccess("voucher", MenuAccessOperation.Add)]
    public async Task<IActionResult> Create(
        string voucherType = "RECEIPT", string? menu = null, string? bCode = null)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        if (!IsVoucherType(voucherType))
        {
            return BadRequest();
        }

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
        var options = await _service.OptionsAsync(companyId, voucherType, branchContext.BCode);
        ViewBag.MenuAlias = menu;
        return View(new VoucherCreateViewModel
        {
            VoucherType = voucherType,
            Options = options,
            BCode = branchContext.BCode
        });
    }

    [HttpPost]
    [RequireMenuAccess("voucher", MenuAccessOperation.Add)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VoucherCreateViewModel model, string? menu)
    {
        if (!TryIdentity(out var companyId, out var userId))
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
            return BadRequest(new { message = ex.Message });
        }
        if (branchContext.BCode is null)
        {
            return Json(new
            {
                success = false,
                data = (object?)null,
                message = "Select one branch before posting a voucher.",
                code = "BRANCH_REQUIRED"
            });
        }
        model.BCode = branchContext.BCode;

        if (!ModelState.IsValid)
        {
            return Json(new
            {
                success = false,
                data = (object?)null,
                message = ModelState.Values.SelectMany(x => x.Errors)
                    .Select(x => x.ErrorMessage).FirstOrDefault() ?? "Check the voucher details.",
                code = "VALIDATION_FAILED"
            });
        }

        try
        {
            var voucherId = model.VoucherType switch
            {
                "RECEIPT" or "PAYMENT" => await _service.PostSettlementAsync(
                    companyId, userId, new SettlementDraft(
                        model.VoucherType, model.Date, model.PartyId, model.Amount,
                        model.BankAccountId, model.PaymentModeId, model.Reference, model.Narration,
                        model.PaymentSplits.Select(split => new VoucherPaymentSplitDraft(
                            split.PaymentModeId, split.BankAccountId, split.Amount, split.ReferenceNo)).ToArray(),
                        model.BCode)),
                "JOURNAL" => await _service.PostJournalAsync(companyId, userId, new JournalDraft(
                    model.Date, model.Narration, model.Lines.Select(x => new JournalDraftLine(
                        x.LedgerId, x.Side, x.Amount, x.CategoryTag,
                        x.CostCenterId, x.VehicleId, x.Narration)).ToArray(), model.BCode)),
                "CONTRA" => await _service.PostContraAsync(companyId, userId, new ContraDraft(
                    model.Date, model.FromLedgerId, model.ToLedgerId, model.Amount, model.Narration,
                    model.BCode)),
                _ => throw new ArgumentException("Choose Receipt, Payment, Journal or Contra.")
            };

            return Json(new
            {
                success = true,
                data = new { redirectUrl = Url.Action(nameof(Index), new
                    { voucherType = model.VoucherType, menu, bCode = model.BCode }) },
                message = $"{model.VoucherType} voucher posted successfully (voucher #{voucherId}).",
                code = "OK"
            });
        }
        catch (ArgumentException ex)
        {
            return Json(new { success = false, data = (object?)null, message = ex.Message, code = "VALIDATION_FAILED" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to post {VoucherType} for company {CompanyId}", model.VoucherType, companyId);
            return Json(new
            {
                success = false,
                data = (object?)null,
                message = DbErrorMessage.For(ex, "The voucher could not be posted. Check the details and try again."),
                code = "VOUCHER_POST_FAILED"
            });
        }
    }

    [HttpGet("/Accounting/Voucher/QuickExpense")]
    [RequireMenuAccess("quick-expense", MenuAccessOperation.View)]
    public Task<IActionResult> QuickExpense(string? bCode = null) => QuickOptionsAsync("PAYMENT", bCode);

    [HttpGet("/Accounting/Voucher/QuickExpense/Index")]
    [RequireMenuAccess("quick-expense", MenuAccessOperation.View)]
    public Task<IActionResult> QuickExpensePage(string? bCode = null) =>
        QuickEntryPageAsync("PAYMENT", bCode);

    [HttpPost("/Accounting/Voucher/QuickExpense")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("quick-expense", MenuAccessOperation.Add)]
    public Task<IActionResult> SaveQuickExpense([FromBody] QuickVoucherViewModel model) =>
        SaveQuickVoucherAsync("PAYMENT", model);

    [HttpPost("/Accounting/Voucher/QuickExpense/Index")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("quick-expense", MenuAccessOperation.Add)]
    public Task<IActionResult> SaveQuickExpensePage(QuickVoucherViewModel model) =>
        SaveQuickVoucherAsync("PAYMENT", model);

    [HttpGet("/Accounting/Voucher/QuickIncome")]
    [RequireMenuAccess("quick-income", MenuAccessOperation.View)]
    public Task<IActionResult> QuickIncome(string? bCode = null) => QuickOptionsAsync("RECEIPT", bCode);

    [HttpGet("/Accounting/Voucher/QuickIncome/Index")]
    [RequireMenuAccess("quick-income", MenuAccessOperation.View)]
    public Task<IActionResult> QuickIncomePage(string? bCode = null) =>
        QuickEntryPageAsync("RECEIPT", bCode);

    [HttpPost("/Accounting/Voucher/QuickIncome")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("quick-income", MenuAccessOperation.Add)]
    public Task<IActionResult> SaveQuickIncome([FromBody] QuickVoucherViewModel model) =>
        SaveQuickVoucherAsync("RECEIPT", model);

    [HttpPost("/Accounting/Voucher/QuickIncome/Index")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("quick-income", MenuAccessOperation.Add)]
    public Task<IActionResult> SaveQuickIncomePage(QuickVoucherViewModel model) =>
        SaveQuickVoucherAsync("RECEIPT", model);

    private async Task<IActionResult> QuickEntryPageAsync(string voucherType, string? bCode)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        try
        {
            var branchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
            ViewBag.BranchContext = branchContext;
            ViewBag.VoucherType = voucherType;
            return View("QuickEntry",
                await _service.QuickOptionsAsync(companyId, voucherType, branchContext.BCode));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
    }

    private async Task<IActionResult> QuickOptionsAsync(string voucherType, string? bCode)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        try
        {
            var branchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
            return Json(await _service.QuickOptionsAsync(companyId, voucherType, branchContext.BCode));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    private async Task<IActionResult> SaveQuickVoucherAsync(string voucherType, QuickVoucherViewModel model)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        BranchContextInfo branchContext;
        try
        {
            branchContext = await _branchContextService.GetAsync(companyId, userId, model.BCode);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
        if (branchContext.BCode is null)
        {
            return BadRequest(new { success = false, code = "BRANCH_REQUIRED",
                message = "Select one branch before posting a voucher." });
        }
        model.BCode = branchContext.BCode;
        if (!ModelState.IsValid)
        {
            return BadRequest(new
            {
                message = ModelState.Values.SelectMany(value => value.Errors)
                    .Select(error => error.ErrorMessage).FirstOrDefault() ?? "Check the voucher details."
            });
        }

        try
        {
            var voucherId = await _service.PostQuickVoucherAsync(companyId, userId, new QuickVoucherDraft(
                voucherType, model.Date, model.LedgerId, model.Amount, model.PaymentModeId,
                model.BankAccountId, model.Reference, model.Narration, model.BCode));
            return Json(new { success = true, voucherId, message = $"{voucherType} voucher posted." });
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { success = false, message = exception.Message });
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Quick {VoucherType} failed for company {CompanyId}", voucherType, companyId);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { success = false, message = DbErrorMessage.For(exception, "The voucher could not be posted.") });
        }
    }

    private static bool IsVoucherType(string voucherType) =>
        voucherType is "RECEIPT" or "PAYMENT" or "JOURNAL" or "CONTRA";

    private bool TryIdentity(out int companyId, out int userId)
    {
        companyId = 0;
        userId = 0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId) &&
               int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }
}
