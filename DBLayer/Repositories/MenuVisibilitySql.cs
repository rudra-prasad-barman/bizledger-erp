namespace DBLayer.Repositories;

/// <summary>
/// Shared SQL for "is this sub-menu switched off?".
///
/// A sub-menu is hidden when it is locked or its main menu is locked (checked by each query), and
/// also when its page belongs to a module whose main menu is locked. Example: locking the
/// "Partner" main menu hides every /Partner/... page, including "Partner Investment Report" that
/// is listed under "GST &amp; Reports".
///
/// A locked main menu "owns" an area (the first part of the URL, e.g. /Partner/...) when all of its
/// sub-menus open pages in that one area and it holds more than half of all menu rows that use it.
/// So locking Purchase does not hide Sale bills (both use /Billing, Purchase is not the owner),
/// and locking "GST &amp; Reports" does not hide the Money &amp; Accounts reports (it uses two areas).
/// </summary>
public static class MenuVisibilitySql
{
    private static string Area(string column) =>
        $"lower(split_part(ltrim(btrim(COALESCE({column}, '')), '/'), '/', 1))";

    /// <summary>
    /// SQL condition, TRUE when the sub-menu row aliased <paramref name="alias"/> is not inside a
    /// module whose main menu is locked.
    /// </summary>
    public static string NotInLockedModule(string alias) => $"""
        NOT EXISTS (
            SELECT 1
              FROM tbl_manu locked_main
             WHERE locked_main.manu_code IS NOT NULL
               AND locked_main.menu_upper_code = 0
               AND locked_main.islock
               AND {Area($"{alias}.menu_api_endpoint")} <> ''
               AND EXISTS (
                   SELECT 1 FROM tbl_manu owned
                    WHERE owned.manu_code IS NULL
                      AND owned.menu_upper_code = locked_main.manu_code
                      AND {Area("owned.menu_api_endpoint")} = {Area($"{alias}.menu_api_endpoint")})
               AND NOT EXISTS (
                   SELECT 1 FROM tbl_manu other_area
                    WHERE other_area.manu_code IS NULL
                      AND other_area.menu_upper_code = locked_main.manu_code
                      AND {Area("other_area.menu_api_endpoint")} <> ''
                      AND {Area("other_area.menu_api_endpoint")} <> {Area($"{alias}.menu_api_endpoint")})
               AND 2 * (SELECT COUNT(*) FROM tbl_manu owned_rows
                         WHERE owned_rows.manu_code IS NULL
                           AND owned_rows.menu_upper_code = locked_main.manu_code
                           AND {Area("owned_rows.menu_api_endpoint")} = {Area($"{alias}.menu_api_endpoint")})
                   > (SELECT COUNT(*) FROM tbl_manu area_rows
                       WHERE area_rows.manu_code IS NULL
                         AND {Area("area_rows.menu_api_endpoint")} = {Area($"{alias}.menu_api_endpoint")})
        )
        """;
}
