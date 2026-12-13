using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Entities;
using DBLayer.Repositories;

namespace BizLayer.Services;

public sealed class MenuService : IMenuService
{
    private readonly MenuRepository _repository;
    private readonly MenuAccessCache? _cache;

    public MenuService(MenuRepository repository, MenuAccessCache? cache = null)
    {
        _repository = repository;
        _cache = cache;
    }

    public async Task<IReadOnlyList<MenuNode>> GetMenuTreeAsync(int companyId, int userId)
    {
        if (companyId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(companyId));
        }
        if (userId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(userId));
        }
        return _cache is null
            ? await LoadTreeAsync(companyId, userId)
            : await _cache.GetOrLoadAsync("menu-tree", companyId, userId, () => LoadTreeAsync(companyId, userId));
    }

    private async Task<IReadOnlyList<MenuNode>> LoadTreeAsync(int companyId, int userId)
    {
        var rows = await _repository.GetVisibleMenusAsync(companyId, userId);
        return BuildTree(rows);
    }

    /// <summary>
    /// Builds the sidebar tree: every permitted sub-menu is shown under its own main menu
    /// (tbl_manu.menu_upper_code), ordered by display_order, in shop mode and outside it.
    /// </summary>
    public static IReadOnlyList<MenuNode> BuildTree(IReadOnlyList<MenuEntity> rows)
    {
        var mainMenus = rows
            .Where(menu => menu.ManuCode.HasValue && menu.MenuUpperCode == 0)
            .OrderBy(menu => menu.DisplayOrder)
            .ToArray();
        var childrenByParent = rows
            .Where(menu => !menu.ManuCode.HasValue && menu.MenuUpperCode > 0)
            .ToLookup(menu => menu.MenuUpperCode);

        var tree = new List<MenuNode>(mainMenus.Length);
        foreach (var parent in mainMenus)
        {
            var children = childrenByParent[parent.ManuCode!.Value]
                .OrderBy(menu => menu.DisplayOrder)
                .ThenBy(menu => menu.Name, StringComparer.OrdinalIgnoreCase)
                .Select(menu => CreateChild(menu, null))
                .ToArray();

            if (children.Length == 0)
            {
                continue;
            }

            tree.Add(new MenuNode(
                parent.MenuId,
                parent.Name,
                null,
                NormalizeIcon(parent.Icon),
                children));
        }

        return tree.ToArray();
    }

    private static MenuNode CreateChild(MenuEntity menu, string? label)
    {
        if (!IsLocalEndpoint(menu.Endpoint))
        {
            throw new InvalidOperationException($"Menu '{menu.Name}' must have a local application endpoint.");
        }

        return new MenuNode(
            menu.MenuId,
            menu.Name,
            menu.Endpoint,
            NormalizeIcon(menu.Icon),
            Array.Empty<MenuNode>(),
            label);
    }

    private static string? NormalizeIcon(string? icon)
    {
        if (string.IsNullOrWhiteSpace(icon))
        {
            return null;
        }

        var value = icon.Trim();
        return value.StartsWith("bi-", StringComparison.Ordinal)
            && value.All(character => char.IsAsciiLetterOrDigit(character) || character == '-')
                ? value
                : null;
    }

    private static bool IsLocalEndpoint(string? endpoint) =>
        !string.IsNullOrWhiteSpace(endpoint)
        && endpoint.StartsWith("/", StringComparison.Ordinal)
        && !endpoint.StartsWith("//", StringComparison.Ordinal)
        && !endpoint.Contains('\\');
}
