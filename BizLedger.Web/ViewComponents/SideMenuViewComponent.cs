using BizLayer.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.ViewComponents;

public sealed class SideMenuViewComponent : ViewComponent
{
    private readonly IMenuService _menuService;

    public SideMenuViewComponent(IMenuService menuService)
    {
        _menuService = menuService;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var principal = HttpContext.User;
        if (!int.TryParse(principal.FindFirst("companyId")?.Value, out var companyId)
            || !int.TryParse(principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var userId))
        {
            throw new InvalidOperationException("The authenticated user is missing company or user identity claims.");
        }

        return View(await _menuService.GetMenuTreeAsync(companyId, userId));
    }
}
