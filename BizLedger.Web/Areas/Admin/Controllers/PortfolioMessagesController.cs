using System.Security.Claims;
using DBLayer.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.Areas.Admin.Controllers;

/// <summary>
/// Admin > Portfolio > Messages: booking requests, feed price questions and general messages sent from the
/// public website. Uses the same menu permission as Admin > Portfolio ("portfolio").
/// </summary>
[Area("Admin")]
[Authorize]
public sealed class PortfolioMessagesController : Controller
{
    private readonly PortfolioMessageRepository _messages;

    public PortfolioMessagesController(PortfolioMessageRepository messages)
    {
        _messages = messages;
    }

    [HttpGet("/Admin/Portfolio/Messages")]
    [RequireMenuAccess("portfolio", MenuAccessOperation.View)]
    public async Task<IActionResult> Index(bool unread = false)
    {
        if (!TryCompany(out var companyId))
        {
            return Forbid();
        }

        ViewData["UnreadOnly"] = unread;
        ViewData["UnreadCount"] = await _messages.CountUnreadAsync(companyId);
        var rows = await _messages.ListAsync(companyId, unread);
        return View("~/Areas/Admin/Views/Portfolio/Messages.cshtml", rows);
    }

    [HttpPost("/Admin/Portfolio/Messages/{id:long}/Read")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("portfolio", MenuAccessOperation.View)]
    public async Task<IActionResult> MarkRead(long id, bool read = true, bool unread = false)
    {
        if (!TryCompany(out var companyId))
        {
            return Forbid();
        }

        await _messages.SetReadAsync(companyId, id, read);
        return RedirectToAction(nameof(Index), new { unread });
    }

    [HttpPost("/Admin/Portfolio/Messages/{id:long}/Delete")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("portfolio", MenuAccessOperation.Delete)]
    public async Task<IActionResult> Delete(long id, bool unread = false)
    {
        if (!TryCompany(out var companyId))
        {
            return Forbid();
        }

        await _messages.DeleteAsync(companyId, id);
        TempData["Success"] = "Message deleted.";
        return RedirectToAction(nameof(Index), new { unread });
    }

    private bool TryCompany(out int companyId) =>
        int.TryParse(User.FindFirstValue("companyId"), out companyId);
}
