using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;

namespace DBLayer.Repositories;

public sealed class MenuRepository
{
    private readonly ConnectionFactory _connectionFactory;

    public MenuRepository(ConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IReadOnlyList<MenuEntity>> GetVisibleMenusAsync(int companyId, int userId)
    {
        var menus = new List<MenuEntity>();
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"""
            WITH actor_context AS (
                SELECT u.company_id, u.user_id, u.user_type_id,
                       upper(btrim(u.user_role)) = 'ADMIN' AS is_admin,
                       COALESCE(c.shop_mode, TRUE) AS shop_mode
                  FROM tbl_user_master u
                  JOIN tbl_company_profile c
                    ON c.company_id=u.company_id
                 WHERE u.company_id = @companyId
                   AND u.user_id = @userId
            ),
            -- is_advanced marks items outside the simple shop list (informational only): MenuService
            -- shows every permitted sub-menu under its own main menu.
            visible_menus AS (
                SELECT m.menu_id, m.menu_name, m.menu_api_endpoint, m.menu_icon,
                       m.manu_code, m.menu_upper_code, m.display_order,
                       (u.shop_mode AND lower(btrim(m.menu_name)) NOT IN (
                           'dashboard','new sale bill','sale register','sales register',
                           'sale return - credit note','customers',
                           'customer udhar - money to receive','new purchase bill','purchase register',
                           'purchase return - debit note','add / manage vendors','vendor udhar - money to pay',
                           'product master','unit master','category','subcategory','expenses',
                           'quick expense entry','stock adjustment / opening','stock register',
                           'profit & loss','cash book','bank book','stock availability report',
                           'gstr-1 report','gstr-2 purchase gst','gstr-3b summary','company info','branding')
                       ) AS is_advanced
                  FROM tbl_manu m
                  CROSS JOIN actor_context u
                  LEFT JOIN tbl_user_type_menupermission p
                    ON p.menu_id = m.menu_id
                   AND p.company_id = u.company_id
                   AND p.user_type_id = u.user_type_id
                 WHERE m.manu_code IS NULL
                   AND m.islock = FALSE
                   AND EXISTS (
                       SELECT 1
                         FROM tbl_manu parent
                        WHERE parent.manu_code = m.menu_upper_code
                          AND parent.menu_upper_code = 0
                          AND parent.islock = FALSE
                   )
                   AND (u.is_admin OR COALESCE(p.can_view, FALSE))
                   AND {MenuVisibilitySql.NotInLockedModule("m")}
            ),
            visible_parents AS (
                SELECT parent.menu_id, parent.menu_name, parent.menu_api_endpoint, parent.menu_icon,
                       parent.manu_code, parent.menu_upper_code, parent.display_order,
                       FALSE AS is_advanced
                  FROM tbl_manu parent
                  CROSS JOIN actor_context u
                 WHERE parent.manu_code IS NOT NULL
                   AND parent.menu_upper_code = 0
                   AND parent.islock = FALSE
                   AND EXISTS (
                       SELECT 1
                         FROM tbl_manu child
                         LEFT JOIN tbl_user_type_menupermission p
                           ON p.menu_id = child.menu_id
                          AND p.company_id = u.company_id
                          AND p.user_type_id = u.user_type_id
                        WHERE child.manu_code IS NULL
                          AND child.menu_upper_code = parent.manu_code
                          AND child.islock = FALSE
                          AND (u.is_admin OR COALESCE(p.can_view, FALSE))
                          AND {MenuVisibilitySql.NotInLockedModule("child")}
                   )
            )
            SELECT menu_id, menu_name, menu_api_endpoint, menu_icon,
                   manu_code, menu_upper_code, display_order, is_advanced
              FROM (
                  SELECT * FROM visible_menus
                  UNION
                  SELECT * FROM visible_parents
              ) visible
             ORDER BY menu_upper_code, display_order, menu_name
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("userId", userId);

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            menus.Add(new MenuEntity(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetInt32(4),
                reader.GetInt32(5),
                reader.GetInt32(6),
                reader.GetBoolean(7)));
        }

        return menus;
    }
}
