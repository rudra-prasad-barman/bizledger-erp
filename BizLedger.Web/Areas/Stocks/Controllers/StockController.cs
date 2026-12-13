using System.Security.Claims;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using BizLayer.ViewModel.Stocks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace BizLedger.Web.Areas.Stocks.Controllers;

[Area("Stocks")]
[Authorize]
public sealed class StockController : Controller
{
    private readonly IStockEntryService _service;
    private readonly ILogger<StockController> _logger;
    private readonly IBranchContextService _branchContextService;

    public StockController(
        IStockEntryService service,
        ILogger<StockController> logger,
        IBranchContextService branchContextService)
    {
        _service = service;
        _logger = logger;
        _branchContextService = branchContextService;
    }

    [HttpGet]
    [RequireMenuAccess("stocks", MenuAccessOperation.Add)]
    public async Task<IActionResult> Entry(string? bCode = null)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        try
        {
            var branchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
            ViewBag.BranchContext = branchContext;
            return View(new StockEntryCreateViewModel
            {
                BCode = branchContext.BCode,
                Items = await _service.ItemOptionsAsync(companyId)
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("stocks", MenuAccessOperation.Add)]
    public async Task<IActionResult> Entry(StockEntryCreateViewModel model)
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
            return Failure("Select one branch before posting stock.", "BRANCH_REQUIRED");
        }
        model.BCode = branchContext.BCode;

        if (!ModelState.IsValid)
        {
            return Json(new
            {
                success = false,
                data = (object?)null,
                message = ModelState.Values.SelectMany(value => value.Errors)
                    .Select(error => error.ErrorMessage).FirstOrDefault() ?? "Check the stock entry details.",
                code = "VALIDATION_FAILED"
            });
        }

        try
        {
            var entryId = await _service.PostAsync(companyId, userId, new StockEntryDraft(
                model.Date, model.Type, model.Reason, model.Remarks,
                model.Lines.Select(line => new StockEntryLineDraft(
                    line.ItemId, line.Quantity, line.Rate)).ToArray(), branchContext.BCode));
            return Json(new
            {
                success = true,
                data = new { entryId, redirectUrl = Url.Action(nameof(Index), new { bCode = branchContext.BCode }) },
                message = "Stock entry posted successfully.",
                code = "OK"
            });
        }
        catch (ArgumentException ex)
        {
            return Failure(ex.Message, "VALIDATION_FAILED");
        }
        catch (InvalidOperationException ex)
        {
            var message = ex.Message.StartsWith("Stock OUT", StringComparison.Ordinal)
                ? "The OUT quantity exceeds available stock for the selected date."
                : "The selected item is unavailable for this company.";
            return Failure(message, "STOCK_ENTRY_REJECTED");
        }
        catch (PostgresException ex)
        {
            _logger.LogWarning(ex, "Stock entry rejected for company {CompanyId}", companyId);
            return Failure("The stock entry could not be posted. Check its details and try again.", "STOCK_ENTRY_FAILED");
        }
    }

    [HttpGet]
    [RequireMenuAccess("stocks", MenuAccessOperation.View)]
    public async Task<IActionResult> Index(
        DateTime? from, DateTime? to, string? type, string? bCode = null)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        if (!string.IsNullOrWhiteSpace(type) &&
            !string.Equals(type, "IN", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(type, "OUT", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest("Select IN or OUT.");
        }

        try
        {
            var branchContext = await _branchContextService.GetAsync(companyId, userId, bCode);
            ViewBag.BranchContext = branchContext;
            var normalizedType = string.IsNullOrWhiteSpace(type) ? null : type.Trim().ToUpperInvariant();
            return View(new StockEntryListViewModel
            {
                From = from?.Date,
                To = to?.Date,
                Type = normalizedType,
                Entries = await _service.SearchAsync(companyId, from, to, normalizedType, branchContext.BCode)
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    private JsonResult Failure(string message, string code) => Json(new
    {
        success = false,
        data = (object?)null,
        message,
        code
    });

    private bool TryIdentity(out int companyId, out int userId)
    {
        companyId = 0;
        userId = 0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId)
            && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }
}
