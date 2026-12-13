using System.Security.Claims;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using BizLayer.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.Areas.Loans.Controllers;

[Area("Loans")]
[Authorize]
public sealed class LoanController : Controller
{
    private readonly ILoanService _service;
    private readonly ILogger<LoanController> _logger;
    private readonly IBranchContextService _branchContextService;

    public LoanController(
        ILoanService service, ILogger<LoanController> logger,
        IBranchContextService branchContextService)
    {
        _service = service;
        _logger = logger;
        _branchContextService = branchContextService;
    }

    [HttpGet]
    [RequireMenuAccess("loan", MenuAccessOperation.View)]
    public IActionResult Index() => View();

    [HttpGet("/Loans/Loan/EmiList")]
    [RequireMenuAccess("loan", MenuAccessOperation.View)]
    public async Task<IActionResult> EmiList()
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        return Json(await _service.EmiListAsync(companyId));
    }

    [HttpPost]
    [RequireMenuAccess("loan", MenuAccessOperation.View)]
    public async Task<IActionResult> Data(int draw, int start, int length)
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        var result = await _service.SearchAsync(
            companyId, Request.Form["search[value]"].FirstOrDefault(), start, length);
        return Json(new
        {
            draw,
            recordsTotal = result.Total,
            recordsFiltered = result.Filtered,
            data = result.Rows.Select(x => new
            {
                x.Id, x.Name, x.Type, x.Lender, x.Principal, x.InterestRate, x.Emi,
                x.PaidInstallments, x.TotalInstallments, x.Outstanding,
                x.NextEmiDate, x.Status, x.IsDisbursed
            })
        });
    }

    [HttpGet]
    [RequireMenuAccess("loan", MenuAccessOperation.View)]
    public async Task<IActionResult> Details(int id)
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        var loan = await _service.GetAsync(companyId, id);
        return loan is null ? NotFound() : View(loan);
    }

    [HttpPost]
    [RequireMenuAccess("loan", MenuAccessOperation.Delete)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        try
        {
            var deleted = await _service.DeleteAsync(companyId, userId, id);
            if (!deleted)
            {
                return Json(new
                {
                    success = false,
                    data = (object?)null,
                    message = "Loan not found or it has voucher activity; its accounting history cannot be deleted.",
                    code = "LOAN_DELETE_BLOCKED"
                });
            }

            return Json(new
            {
                success = true,
                data = new { redirectUrl = Url.Action(nameof(Index)) },
                message = "Loan deleted.",
                code = "OK"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to delete loan {LoanId} for company {CompanyId}", id, companyId);
            return Failure(DbErrorMessage.For(ex, "The loan could not be deleted."), "LOAN_DELETE_FAILED");
        }
    }

    [HttpGet]
    [RequireMenuAccess("loan", MenuAccessOperation.AddOrUpdate)]
    public async Task<IActionResult> Create(int? id)
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        var options = await _service.OptionsAsync(companyId);
        var loan = id.HasValue ? await _service.GetAsync(companyId, id.Value) : null;
        if (id.HasValue && loan is null)
        {
            return NotFound();
        }

        if (loan is not null && loan.IsDisbursed)
        {
            return BadRequest("A loan cannot be edited after it has been disbursed.");
        }

        var model = loan is null ? new LoanViewModel() : new LoanViewModel
        {
            Id = loan.Id,
            Name = loan.Name,
            Type = loan.Type,
            Lender = loan.Lender,
            AccountNo = loan.AccountNo,
            VehicleId = loan.VehicleId,
            Principal = loan.Principal,
            InterestRate = loan.InterestRate,
            Emi = loan.Emi,
            TotalInstallments = loan.TotalInstallments,
            StartDate = loan.StartDate,
            NextEmiDate = loan.NextEmiDate,
            PrincipalLedgerId = loan.PrincipalLedgerId,
            InterestLedgerId = loan.InterestLedgerId
        };
        model.Options = options;
        return View(model);
    }

    [HttpPost]
    [RequireMenuAccess("loan", MenuAccessOperation.AddOrUpdate)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(LoanViewModel model)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            return Failure(ModelState.Values.SelectMany(x => x.Errors)
                .Select(x => x.ErrorMessage).FirstOrDefault() ?? "Check the loan details.");
        }

        try
        {
            var loanId = await _service.SaveAsync(companyId, userId, new LoanDraft(
                model.Id, model.VehicleId, model.Name, model.Lender, model.AccountNo,
                model.Type, model.Principal, model.InterestRate, model.Emi,
                model.TotalInstallments, model.StartDate, model.NextEmiDate,
                model.PrincipalLedgerId, model.InterestLedgerId));
            return Json(new
            {
                success = true,
                data = new { redirectUrl = Url.Action(nameof(Index)) },
                message = $"Loan saved (ID {loanId}).",
                code = "OK"
            });
        }
        catch (ArgumentException ex)
        {
            return Failure(ex.Message);
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == Npgsql.PostgresErrorCodes.UniqueViolation &&
                                                  ex.ConstraintName == "tbl_loanmaster_principal_ledger_id_key")
        {
            return Failure("This liability ledger is already used by another loan. Create a separate ledger for each loan.",
                "LOAN_LEDGER_IN_USE");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to save loan for company {CompanyId}", companyId);
            return Failure(DbErrorMessage.For(ex, "The loan could not be saved."), "LOAN_SAVE_FAILED");
        }
    }

    [HttpGet]
    [RequireMenuAccess("loan", MenuAccessOperation.Add)]
    public async Task<IActionResult> Disburse(int id)
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        var loan = await _service.GetAsync(companyId, id);
        if (loan is null)
        {
            return NotFound();
        }

        if (loan.Status != "ACTIVE" || loan.IsDisbursed)
        {
            return BadRequest("Only an active, not-yet-disbursed loan can be disbursed.");
        }

        var options = await _service.OptionsAsync(companyId);
        return View(new LoanDisbursementViewModel
        {
            LoanId = loan.Id,
            LoanName = loan.Name,
            Principal = loan.Principal,
            BankLedgers = options.CashBankLedgers
        });
    }

    [HttpPost]
    [RequireMenuAccess("loan", MenuAccessOperation.Add)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PostDisbursement(LoanDisbursementViewModel model)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            return Failure(ModelState.Values.SelectMany(x => x.Errors)
                .Select(x => x.ErrorMessage).FirstOrDefault() ?? "Check the disbursement details.");
        }

        try
        {
            var voucherId = await _service.PostDisbursementAsync(companyId, userId,
                new LoanDisbursementDraft(model.LoanId, model.Date, model.BankLedgerId, model.Narration));
            return Json(new
            {
                success = true,
                data = new { redirectUrl = Url.Action(nameof(Index)) },
                message = $"Loan disbursed (voucher #{voucherId}).",
                code = "OK"
            });
        }
        catch (ArgumentException ex)
        {
            return Failure(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to disburse loan {LoanId} for company {CompanyId}", model.LoanId, companyId);
            return Failure(DbErrorMessage.For(ex, "The loan could not be disbursed."), "LOAN_DISBURSEMENT_FAILED");
        }
    }

    [HttpGet]
    [RequireMenuAccess("loan", MenuAccessOperation.Add)]
    public async Task<IActionResult> Emi(int id)
    {
        if (!TryIdentity(out var companyId, out _))
        {
            return Forbid();
        }

        var loan = await _service.GetAsync(companyId, id);
        if (loan is null)
        {
            return NotFound();
        }

        if (loan.Status != "ACTIVE" || !loan.IsDisbursed)
        {
            return BadRequest("Only an active, disbursed loan can receive an EMI.");
        }

        var options = await _service.OptionsAsync(companyId);
        return View(new LoanEmiViewModel
        {
            LoanId = loan.Id,
            LoanName = loan.Name,
            Outstanding = loan.Outstanding,
            ScheduledEmi = loan.Emi,
            BankLedgers = options.CashBankLedgers,
            PaymentModes = options.PaymentModes
        });
    }

    [HttpPost]
    [RequireMenuAccess("loan", MenuAccessOperation.Add)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PostEmi(LoanEmiViewModel model)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            return Failure(ModelState.Values.SelectMany(x => x.Errors)
                .Select(x => x.ErrorMessage).FirstOrDefault() ?? "Check the EMI details.");
        }

        try
        {
            var voucherId = await _service.PostEmiAsync(companyId, userId, new LoanEmiDraft(
                model.LoanId, model.Date, model.PaymentLedgerId, model.Penalty,
                model.PaymentModeId, model.Reference, model.Remarks));
            return Json(new
            {
                success = true,
                data = new { redirectUrl = Url.Action(nameof(Index)) },
                message = $"EMI posted (voucher #{voucherId}).",
                code = "OK"
            });
        }
        catch (ArgumentException ex)
        {
            return Failure(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to post EMI for loan {LoanId} and company {CompanyId}", model.LoanId, companyId);
            return Failure(DbErrorMessage.For(ex, "The EMI could not be posted."), "EMI_POST_FAILED");
        }
    }

    [HttpGet]
    [RequireMenuAccess("loan", MenuAccessOperation.View)]
    public async Task<IActionResult> Outstanding(
        DateTime? asOn, string? menu = null, string? bCode = null)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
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
        var date = asOn?.Date ?? DateTime.Today;
        ViewBag.MenuAlias = menu;
        return View(new LoanOutstandingViewModel
        {
            AsOn = date,
            Rows = await _service.OutstandingAsync(companyId, date, branchContext.BCode)
        });
    }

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
