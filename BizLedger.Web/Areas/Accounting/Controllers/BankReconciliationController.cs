using System.Security.Claims;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using BizLayer.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.Areas.Accounting.Controllers;

[Area("Accounting")]
[Authorize]
public sealed class BankReconciliationController : Controller
{
    private readonly IBankReconciliationService _service;
    private readonly ILogger<BankReconciliationController> _logger;
    private readonly IBranchContextService _branchContextService;

    public BankReconciliationController(
        IBankReconciliationService service, ILogger<BankReconciliationController> logger,
        IBranchContextService branchContextService)
    {
        _service = service;
        _logger = logger;
        _branchContextService = branchContextService;
    }

    [HttpGet]
    [RequireMenuAccess("bank-reconciliation", MenuAccessOperation.View)]
    public async Task<IActionResult> Index(int? bankAccountId, DateTime? asOn, string? bCode = null)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        try
        {
            var branchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
            ViewBag.BranchContext = branchContext;
            var page = await _service.GetPageAsync(
                companyId, bankAccountId, asOn ?? DateTime.Today, branchContext.BCode);
            return View(new BankReconciliationViewModel
            {
                BankAccountId = page.SelectedBank?.Id ?? 0,
                BCode = branchContext.BCode,
                AsOn = page.AsOn,
                StatementDate = page.AsOn,
                Page = page
            });
        }
        catch (ArgumentException)
        {
            return NotFound();
        }
    }

    [HttpPost]
    [RequireMenuAccess("bank-reconciliation", MenuAccessOperation.Add)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddStatementLine(BankReconciliationViewModel model)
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
            return Failure(ex.Message);
        }
        if (branchContext.BCode is null)
        {
            return Failure("Select one branch before recording a statement line.", "BRANCH_REQUIRED");
        }
        model.BCode = branchContext.BCode;

        if (model.StatementDate.Date > model.AsOn.Date)
        {
            ModelState.AddModelError(nameof(model.StatementDate), "Statement date cannot be after the selected as-of date.");
        }

        if (!ModelState.IsValid)
        {
            return Failure(ModelState.Values.SelectMany(x => x.Errors)
                .Select(x => x.ErrorMessage).FirstOrDefault() ?? "Check the statement line.");
        }

        try
        {
            var id = await _service.AddStatementLineAsync(companyId, userId, new BankStatementDraft(
                model.BankAccountId, model.StatementDate, model.StatementReference,
                model.StatementAmount, model.StatementSide, model.MatchedTransactionId,
                model.Remarks, branchContext.BCode));
            return Success($"Statement line recorded (ID {id}).", model.BankAccountId, model.AsOn,
                branchContext.BCode);
        }
        catch (ArgumentException ex)
        {
            return Failure(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to record bank statement line for company {CompanyId}", companyId);
            return Failure(DbErrorMessage.For(ex, "The bank statement line could not be recorded."), "BANK_RECONCILIATION_FAILED");
        }
    }

    [HttpPost]
    [RequireMenuAccess("bank-reconciliation", MenuAccessOperation.Update)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Match(BankReconciliationMatchViewModel model)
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
            return Failure(ex.Message);
        }
        if (branchContext.BCode is null)
        {
            return Failure("Select one branch before matching a statement line.", "BRANCH_REQUIRED");
        }

        if (!ModelState.IsValid)
        {
            return Failure("Select a statement line and a book entry to match.");
        }

        try
        {
            await _service.MatchAsync(
                companyId, userId, model.ReconciliationId, model.TransactionId, branchContext.BCode);
            return Success("Statement line matched.", model.BankAccountId, model.AsOn, branchContext.BCode);
        }
        catch (ArgumentException ex)
        {
            return Failure(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to match statement line {ReconciliationId} for company {CompanyId}",
                model.ReconciliationId, companyId);
            return Failure(DbErrorMessage.For(ex, "The statement line could not be matched."), "BANK_MATCH_FAILED");
        }
    }

    [HttpPost]
    [RequireMenuAccess("bank-reconciliation", MenuAccessOperation.Update)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unmatch(BankReconciliationUnmatchViewModel model)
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
            return Failure(ex.Message);
        }
        if (branchContext.BCode is null)
        {
            return Failure("Select one branch before unmatching a statement line.", "BRANCH_REQUIRED");
        }

        if (!ModelState.IsValid)
        {
            return Failure("Select a valid matched statement line.");
        }

        try
        {
            await _service.UnmatchAsync(
                companyId, userId, model.ReconciliationId, branchContext.BCode);
            return Success("Statement line is unmatched; the statement record was kept.",
                model.BankAccountId, model.AsOn, branchContext.BCode);
        }
        catch (ArgumentException ex)
        {
            return Failure(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to unmatch statement line {ReconciliationId} for company {CompanyId}",
                model.ReconciliationId, companyId);
            return Failure(DbErrorMessage.For(ex, "The statement line could not be unmatched."), "BANK_UNMATCH_FAILED");
        }
    }

    private JsonResult Success(string message, int bankAccountId, DateTime asOn, string? bCode) =>
        Json(new
        {
            success = true,
            data = new
            {
                redirectUrl = Url.Action(nameof(Index), new
                    { bankAccountId, asOn = asOn.ToString("yyyy-MM-dd"), bCode })
            },
            message,
            code = "OK"
        });

    private JsonResult Failure(string message, string code = "VALIDATION_FAILED") =>
        Json(new { success = false, data = (object?)null, message, code });

    private bool TryIdentity(out int companyId, out int userId)
    {
        companyId = 0;
        userId = 0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId) &&
               int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }
}
