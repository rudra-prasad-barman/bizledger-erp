using System.Security.Claims;
using BizLayer.Interfaces;
using DBLayer.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using BizLedger.Web.Areas.Expenses.Models;

namespace BizLedger.Web.Areas.Expenses.Controllers;

[Area("Expenses")]
[Authorize]
public sealed class ExpenseController : Controller
{
    private readonly ShopExpenseRepository _repository;
    private readonly IBranchContextService _branchContext;

    public ExpenseController(
        ShopExpenseRepository repository,
        IBranchContextService branchContext)
    {
        _repository = repository;
        _branchContext = branchContext;
    }

    [HttpGet]
    [RequireMenuAccess("expense", MenuAccessOperation.View)]
    public async Task<IActionResult> Index(DateTime? from, DateTime? to, string? bCode)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }
        var branch = await _branchContext.GetAsync(companyId, userId, bCode);
        var options = await _repository.OptionsAsync(companyId, branch.BCode);
        var fromDate = from?.Date ?? DateTime.Today.AddDays(-30);
        var toDate = to?.Date ?? DateTime.Today;
        var rows = await _repository.SearchAsync(companyId, fromDate, toDate, branch.BCode);
        ViewBag.BranchContext = branch;
        return View(new ExpensePageViewModel
        {
            From = fromDate,
            To = toDate,
            Types = options.Types.Select(x => new ExpenseOption { Id = x.Id, Name = x.Name }).ToArray(),
            Vendors = options.Vendors.Select(x => new ExpenseOption { Id = x.Id, Name = x.Name }).ToArray(),
            PaymentModes = options.PaymentModes.Select(x => new ExpenseOption { Id = x.Id, Name = x.Name }).ToArray(),
            Banks = options.Banks.Select(x => new ExpenseOption { Id = x.Id, Name = x.Name }).ToArray(),
            Rows = rows.Select(x => new ExpenseRowViewModel
            {
                Id=x.Id,Date=x.Date,ExpenseType=x.Type,Amount=x.Amount,PaidFrom=x.PaidFrom,
                Vendor=x.Vendor,Narration=x.Narration,Status=x.Status
            }).ToArray(),
            Total = rows.Sum(x => x.Amount)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("expense", MenuAccessOperation.Add)]
    public async Task<IActionResult> Create(ExpenseCreateViewModel model)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }
        if (!ModelState.IsValid)
        {
            return Json(new { success=false, message="Check the expense details.", code="VALIDATION_ERROR" });
        }
        if (model.PaymentModeId is null && model.VendorId is null)
        {
            return Json(new { success=false, message="Choose paid from or a vendor for unpaid expense.", code="VALIDATION_ERROR" });
        }
        try
        {
            var branch = await _branchContext.GetAsync(companyId, userId, model.BCode);
            if (string.IsNullOrWhiteSpace(branch.BCode))
            {
                throw new ArgumentException("Select one branch before posting an expense.");
            }
            var id = await _repository.PostAsync(
                companyId,userId,model.Date,model.ExpenseType,model.Amount,
                model.PaymentModeId,model.BankAccountId,model.VendorId,
                model.Narration,model.ReceiptPath,branch.BCode);
            return Json(new { success=true, data=new { expenseId=id }, message="Expense posted.", code="OK" });
        }
        catch (Exception ex)
        {
            return Json(new { success=false, message=ex.Message, code="EXPENSE_FAILED" });
        }
    }

    private bool TryIdentity(out int companyId, out int userId)
    {
        companyId=0;
        userId=0;
        return int.TryParse(User.FindFirstValue("companyId"),out companyId)
            && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out userId);
    }
}
