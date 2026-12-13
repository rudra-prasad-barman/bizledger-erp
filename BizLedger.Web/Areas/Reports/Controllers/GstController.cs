using System.Security.Claims;
using BizLayer.Interfaces;
using BizLedger.Web.Areas.Reports.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.Areas.Reports.Controllers;

[Area("Reports")]
[Route("Reports/Gst")]
[Authorize]
public sealed class GstController : Controller
{
    private readonly IGstReportService _service;

    public GstController(IGstReportService service)
    {
        _service = service;
    }

    [HttpGet("Index")]
    [RequireMenuAccess("gst-report", MenuAccessOperation.View)]
    public async Task<IActionResult> Index(string reportType = "GSTR1", DateTime? from = null, DateTime? to = null)
    {
        if (!TryGetCompanyId(out var companyId))
        {
            return Forbid();
        }

        var (start, end) = ResolveDateRange(from, to);
        if (start > end)
        {
            return BadRequest("The report start date cannot be after its end date.");
        }

        var model = new GstReportPageViewModel(reportType, start, end);
        switch (reportType)
        {
            case "GSTR1":
                model.Gstr1 = await _service.GetGstr1Async(companyId, start, end);
                break;
            case "GSTR2":
                model.Gstr2 = await _service.GetGstr2Async(companyId, start, end);
                break;
            case "GSTR3B":
                model.Gstr3B = await _service.GetGstr3BAsync(companyId, start, end);
                break;
            default:
                return BadRequest("Choose a supported GST report.");
        }

        return View(model);
    }

    [HttpGet("Gstr1")]
    [RequireMenuAccess("gst-report", MenuAccessOperation.View)]
    public async Task<IActionResult> Gstr1(DateTime? from, DateTime? to)
    {
        if (!TryGetCompanyId(out var companyId))
        {
            return Forbid();
        }

        var (start, end) = ResolveDateRange(from, to);
        if (start > end)
        {
            return BadRequest("The report start date cannot be after its end date.");
        }

        return Ok(await _service.GetGstr1Async(companyId, start, end));
    }

    [HttpGet("Gstr2")]
    [RequireMenuAccess("gst-report", MenuAccessOperation.View)]
    public async Task<IActionResult> Gstr2(DateTime? from, DateTime? to)
    {
        if (!TryGetCompanyId(out var companyId))
        {
            return Forbid();
        }

        var (start, end) = ResolveDateRange(from, to);
        if (start > end)
        {
            return BadRequest("The report start date cannot be after its end date.");
        }

        return Ok(await _service.GetGstr2Async(companyId, start, end));
    }

    [HttpGet("Gstr3b")]
    [RequireMenuAccess("gst-report", MenuAccessOperation.View)]
    public async Task<IActionResult> Gstr3b(DateTime? from, DateTime? to)
    {
        if (!TryGetCompanyId(out var companyId))
        {
            return Forbid();
        }

        var (start, end) = ResolveDateRange(from, to);
        if (start > end)
        {
            return BadRequest("The report start date cannot be after its end date.");
        }

        return Ok(await _service.GetGstr3BAsync(companyId, start, end));
    }

    private bool TryGetCompanyId(out int companyId) =>
        int.TryParse(User.FindFirstValue("companyId"), out companyId) && companyId > 0;

    private static (DateTime Start, DateTime End) ResolveDateRange(DateTime? from, DateTime? to)
    {
        var end = (to ?? DateTime.Today).Date;
        var start = (from ?? new DateTime(end.Year, end.Month, 1)).Date;
        return (start, end);
    }
}
