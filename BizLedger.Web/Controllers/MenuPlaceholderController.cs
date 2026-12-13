using System.Security.Claims;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace BizLedger.Web.Controllers;

[Authorize]
public sealed class MenuPlaceholderController : Controller
{
    private readonly IMenuService _menuService;

    public MenuPlaceholderController(IMenuService menuService)
    {
        _menuService = menuService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (!int.TryParse(User.FindFirstValue("companyId"), out var companyId) ||
            !int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ||
            companyId <= 0 ||
            userId <= 0)
        {
            return Forbid();
        }

        var menus = await _menuService.GetMenuTreeAsync(companyId, userId);
        var match = menus
            .SelectMany(Flatten)
            .FirstOrDefault(menu => MatchesRequest(menu.Endpoint));
        if (match is null)
        {
            return NotFound();
        }

        ViewData["Title"] = match.Name;
        return View(match);
    }

    private static IEnumerable<MenuNode> Flatten(MenuNode menu)
    {
        yield return menu;
        foreach (var child in menu.Children.SelectMany(Flatten))
        {
            yield return child;
        }
    }

    private bool MatchesRequest(string? endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            return false;
        }

        var uri = new Uri(new Uri("https://tally.local"), endpoint);
        if (!string.Equals(
                uri.AbsolutePath.TrimEnd('/'),
                (Request.Path.Value ?? "/").TrimEnd('/'),
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var requiredQuery = QueryHelpers.ParseQuery(uri.Query);
        return requiredQuery.All(required =>
            Request.Query.TryGetValue(required.Key, out var currentValues)
            && required.Value.All(expected =>
                currentValues.Any(current =>
                    string.Equals(current, expected, StringComparison.OrdinalIgnoreCase))));
    }
}
