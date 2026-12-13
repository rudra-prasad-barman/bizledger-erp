using System.Security.Claims;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using BizLayer.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using BizLedger.Web.Services;

namespace BizLedger.Web.Areas.Reports.Controllers;

[Area("Reports")]
[Authorize]
public sealed class ReportsController : Controller
{
    private readonly IReportService _service;
    private readonly IReportExportService _exportService;
    private readonly ICompanySetupService _companySetupService;
    private readonly IBranchContextService _branchContextService;

    public ReportsController(
        IReportService service,
        IReportExportService exportService,
        ICompanySetupService companySetupService,
        IBranchContextService branchContextService)
    {
        _service = service;
        _exportService = exportService;
        _companySetupService = companySetupService;
        _branchContextService = branchContextService;
    }

    [HttpGet]
    [RequireMenuAccess("reports", MenuAccessOperation.View)]
    public async Task<IActionResult> Index(ReportViewModel model)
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
            return BadRequest(ex.Message);
        }
        ViewBag.BranchContext = branchContext;
        model.BCode = branchContext.BCode;
        model.Branches = branchContext.Branches;
        model.CompanyName = User.FindFirstValue("company") ?? "Company";
        model.CompanyQrPath = CompanyQrAsset.SafePath(
            companyId, await _companySetupService.GetCompanyQrPathAsync(companyId));
        try
        {
            model.Page = await _service.GetPageAsync(
                companyId, model.ReportType, model.From, model.To, model.FinancialYearStart,
                model.LedgerId, model.ItemId, model.BankAccountId, model.HsnDirection,
                model.BCode, model.Run);
        }
        catch (ArgumentException ex)
        {
            model.Error = ex.Message;
            model.Page = await _service.GetPageAsync(
                companyId, model.ReportType, model.From, model.To, model.FinancialYearStart,
                model.LedgerId, model.ItemId, model.BankAccountId, model.HsnDirection,
                model.BCode, run: false);
        }

        return View(model);
    }

    [HttpGet]
    [RequireMenuAccess("reports", MenuAccessOperation.Export)]
    public async Task<IActionResult> ExportPdf(ReportViewModel model) =>
        await ExportAsync(model, "pdf");

    [HttpGet]
    [RequireMenuAccess("reports", MenuAccessOperation.Export)]
    public async Task<IActionResult> ExportExcel(ReportViewModel model) =>
        await ExportAsync(model, "xlsx");

    private async Task<IActionResult> ExportAsync(ReportViewModel model, string format)
    {
        if (!TryIdentity(out var companyId, out var userId))
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            return BadRequest("Check the report filters and try exporting again.");
        }

        try
        {
            var branchContext = await _branchContextService.GetAsync(companyId, userId, model.BCode);
            model.BCode = branchContext.BCode;
            var report = await _service.GetPageAsync(
                companyId, model.ReportType, model.From, model.To, model.FinancialYearStart,
                model.LedgerId, model.ItemId, model.BankAccountId, model.HsnDirection,
                model.BCode, run: true);
            if (report.Result is null)
            {
                return BadRequest("Run the report before exporting it.");
            }

            var companyName = User.FindFirstValue("company") ?? "Company";
            var subtitle = BuildSubtitle(model, report);
            var content = format == "pdf"
                ? _exportService.ToPdf(companyName, model.Title, subtitle, report.Result)
                : _exportService.ToExcel(companyName, model.Title, subtitle, report.Result);
            var extension = format == "pdf" ? "pdf" : "xlsx";
            var contentType = format == "pdf"
                ? "application/pdf"
                : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
            var fileName = $"tally-{model.ReportType}-{DateTime.Today:yyyyMMdd}.{extension}";
            return File(content, contentType, fileName);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    private bool TryIdentity(out int companyId, out int userId)
    {
        companyId = 0;
        userId = 0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId)
            && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId)
            && companyId > 0
            && userId > 0;
    }

    private static string BuildSubtitle(ReportViewModel model, BizLayer.AppModel.ReportPage report)
    {
        var dateText = model.ReportType == "receivable-aging"
            ? $"As on {model.To:yyyy-MM-dd}"
            : $"{model.From:yyyy-MM-dd} to {model.To:yyyy-MM-dd}";
        var filters = model.ReportType switch
        {
            "ledger" => report.Ledgers.FirstOrDefault(x => x.Id == model.LedgerId)?.Name,
            "stock-register" => report.Items.FirstOrDefault(x => x.Id == model.ItemId)?.Name,
            "hsn" => model.HsnDirection == "SALE" ? "Sales" : "Purchases",
            "balance-sheet" => $"FY from {model.FinancialYearStart:yyyy-MM-dd}",
            _ => null
        };
        return filters is null ? dateText : $"{dateText} · {filters}";
    }
}
