using DBLayer.Security;
using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

public sealed class UserAdminRepository
{
    private readonly ConnectionFactory _connectionFactory;

    public UserAdminRepository(ConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<(IReadOnlyList<UserAdminRecord> Items, int Total, int Filtered)> SearchAsync(
        int companyId, string? search, int start, int length)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();

        await using var countCommand = new NpgsqlCommand(
            "SELECT count(*) FROM tbl_user_master WHERE company_id = @companyId", connection);
        countCommand.Parameters.AddWithValue("companyId", companyId);
        var total = Convert.ToInt32(await countCommand.ExecuteScalarAsync());

        var where = "u.company_id = @companyId";
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (u.user_name ILIKE @search OR COALESCE(u.full_name, '') ILIKE @search OR u.user_role ILIKE @search)";
        }

        await using var filteredCommand = new NpgsqlCommand(
            $"SELECT count(*) FROM tbl_user_master u WHERE {where}", connection);
        filteredCommand.Parameters.AddWithValue("companyId", companyId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            filteredCommand.Parameters.AddWithValue("search", $"%{search.Trim()}%");
        }
        var filtered = Convert.ToInt32(await filteredCommand.ExecuteScalarAsync());

        var items = new List<UserAdminRecord>();
        await using var command = new NpgsqlCommand($"""
            SELECT u.user_id, u.user_name, COALESCE(u.full_name, u.user_name),
                   u.user_role, u.user_rank, u.is_active, u.islock, u.created_at,
                   u.branch_id, u.user_type_id, u.designation_id
              FROM tbl_user_master u
             WHERE {where}
             ORDER BY u.user_rank DESC, u.user_name
             OFFSET @start LIMIT @length
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("start", start);
        command.Parameters.AddWithValue("length", length > 0 ? length : 10);
        if (!string.IsNullOrWhiteSpace(search))
        {
            command.Parameters.AddWithValue("search", $"%{search.Trim()}%");
        }

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            items.Add(new UserAdminRecord(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetInt32(4),
                reader.GetBoolean(5),
                reader.GetBoolean(6),
                reader.GetDateTime(7),
                reader.IsDBNull(8) ? null : reader.GetInt32(8),
                reader.IsDBNull(9) ? null : reader.GetInt32(9),
                reader.IsDBNull(10) ? null : reader.GetInt32(10)));
        }
        return (items, total, filtered);
    }

    public async Task<UserAdminRecord?> GetAsync(int companyId, int userId)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT u.user_id, u.user_name, COALESCE(u.full_name, u.user_name),
                   u.user_role, u.user_rank, u.is_active, u.islock, u.created_at,
                   u.branch_id, u.user_type_id, u.designation_id
              FROM tbl_user_master u
             WHERE u.company_id = @companyId AND u.user_id = @userId
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("userId", userId);

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }
        return new UserAdminRecord(
            reader.GetInt32(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            reader.GetInt32(4),
            reader.GetBoolean(5),
            reader.GetBoolean(6),
            reader.GetDateTime(7),
            reader.IsDBNull(8) ? null : reader.GetInt32(8),
            reader.IsDBNull(9) ? null : reader.GetInt32(9),
            reader.IsDBNull(10) ? null : reader.GetInt32(10));
    }

    public async Task<IReadOnlyList<MenuPermissionRecord>> GetMenusAsync(int companyId, int userId)
    {
        var menus = new List<MenuPermissionRecord>();
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"""
            SELECT m.menu_id, m.menu_name, COALESCE(m.manu_code::TEXT, ''),
                   m.menu_api_endpoint,
                   CASE WHEN upper(btrim(u.user_role)) = 'ADMIN' THEN TRUE ELSE COALESCE(p.can_view, FALSE) END,
                   CASE WHEN upper(btrim(u.user_role)) = 'ADMIN' THEN TRUE ELSE COALESCE(p.can_add, FALSE) END,
                   CASE WHEN upper(btrim(u.user_role)) = 'ADMIN' THEN TRUE ELSE COALESCE(p.can_update, FALSE) END,
                   CASE WHEN upper(btrim(u.user_role)) = 'ADMIN' THEN TRUE ELSE COALESCE(p.can_delete, FALSE) END,
                   CASE WHEN upper(btrim(u.user_role)) = 'ADMIN' THEN TRUE ELSE COALESCE(p.can_export, FALSE) END,
                   CASE WHEN upper(btrim(u.user_role)) = 'ADMIN' THEN TRUE ELSE COALESCE(p.can_approve, FALSE) END
              FROM tbl_user_master u
              JOIN tbl_manu m
                ON NOT m.islock
               AND m.manu_code IS NULL
               AND EXISTS (
                    SELECT 1
                      FROM tbl_manu parent
                     WHERE parent.manu_code = m.menu_upper_code
                       AND parent.menu_upper_code = 0
                       AND NOT parent.islock
               )
              LEFT JOIN tbl_user_type_menupermission p
                ON p.company_id = u.company_id
               AND p.user_type_id = u.user_type_id
               AND p.menu_id = m.menu_id
             WHERE u.company_id = @companyId
               AND u.user_id = @userId
               AND {MenuVisibilitySql.NotInLockedModule("m")}
             ORDER BY m.menu_upper_code, m.display_order, m.menu_name
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("userId", userId);

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            menus.Add(new MenuPermissionRecord(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetBoolean(4),
                reader.GetBoolean(5),
                reader.GetBoolean(6),
                reader.GetBoolean(7),
                reader.GetBoolean(8),
                reader.GetBoolean(9),
                reader.IsDBNull(3) ? null : reader.GetString(3)));
        }
        return menus;
    }

    public async Task<IReadOnlyList<MenuPermissionRecord>> GetUserTypeMenusAsync(
        int companyId, int userTypeId)
    {
        var menus = new List<MenuPermissionRecord>();
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT m.menu_id, m.menu_name, COALESCE(m.manu_code::TEXT, ''),
                   m.menu_api_endpoint,
                   COALESCE(p.can_view, FALSE),
                   COALESCE(p.can_add, FALSE),
                   COALESCE(p.can_update, FALSE),
                   COALESCE(p.can_delete, FALSE),
                   COALESCE(p.can_export, FALSE),
                   COALESCE(p.can_approve, FALSE)
              FROM tbl_manu m
              JOIN tbl_manu parent
                ON parent.manu_code = m.menu_upper_code
               AND parent.menu_upper_code = 0
               AND NOT parent.islock
              LEFT JOIN tbl_user_type_menupermission p
                ON p.menu_id = m.menu_id
               AND p.company_id = @companyId
               AND p.user_type_id = @userTypeId
             WHERE m.manu_code IS NULL
               AND NOT m.islock
             ORDER BY parent.display_order, m.display_order, m.menu_name
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("userTypeId", userTypeId);

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            menus.Add(new MenuPermissionRecord(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetBoolean(4),
                reader.GetBoolean(5),
                reader.GetBoolean(6),
                reader.GetBoolean(7),
                reader.GetBoolean(8),
                reader.GetBoolean(9),
                reader.IsDBNull(3) ? null : reader.GetString(3)));
        }

        return menus;
    }

    public async Task<int> CreateAsync(
        int companyId, int actorUserId, string userName, string? fullName,
        string role, string password, int rank,
        int? branchId, int? userTypeId, int? designationId)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, actorUserId);
            await using var command = new NpgsqlCommand("""
                CALL usp_user_ins(
                    NULL, @companyId, @actorUserId, @userName, @fullName,
                    @role, @password, @rank, @branchId, @userTypeId, @designationId)
                """, connection, transaction);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("actorUserId", actorUserId);
            command.Parameters.AddWithValue("userName", userName);
            command.Parameters.AddWithValue("fullName", (object?)fullName ?? DBNull.Value);
            command.Parameters.AddWithValue("role", role);
            command.Parameters.AddWithValue("password", PasswordHasher.Hash(password));
            command.Parameters.AddWithValue("rank", rank);
            AddNullableInt(command, "branchId", branchId);
            AddNullableInt(command, "userTypeId", userTypeId);
            AddNullableInt(command, "designationId", designationId);
            await command.ExecuteNonQueryAsync();
            await transaction.CommitAsync();

            await using var lookup = new NpgsqlCommand(
                "SELECT user_id FROM tbl_user_master WHERE company_id=@companyId AND lower(user_name)=lower(@userName)",
                connection);
            lookup.Parameters.AddWithValue("companyId", companyId);
            lookup.Parameters.AddWithValue("userName", userName);
            return Convert.ToInt32(await lookup.ExecuteScalarAsync());
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task UpdateAsync(
        int companyId, int actorUserId, int userId, string? fullName,
        string role, int rank, bool isActive, bool isLocked, string? password,
        int? branchId, int? userTypeId, int? designationId)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, actorUserId);
            await using var command = new NpgsqlCommand("""
                CALL usp_user_upd(
                    @companyId, @actorUserId, @userId, @fullName, @role,
                    @rank, @isActive, @isLocked, @password,
                    @branchId, @userTypeId, @designationId)
                """, connection, transaction);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("actorUserId", actorUserId);
            command.Parameters.AddWithValue("userId", userId);
            command.Parameters.AddWithValue("fullName", (object?)fullName ?? DBNull.Value);
            command.Parameters.AddWithValue("role", role);
            command.Parameters.AddWithValue("rank", rank);
            command.Parameters.AddWithValue("isActive", isActive);
            command.Parameters.AddWithValue("isLocked", isLocked);
            command.Parameters.Add(new NpgsqlParameter("password", NpgsqlDbType.Text)
            {
                Value = string.IsNullOrWhiteSpace(password) ? DBNull.Value : PasswordHasher.Hash(password)
            });
            AddNullableInt(command, "branchId", branchId);
            AddNullableInt(command, "userTypeId", userTypeId);
            AddNullableInt(command, "designationId", designationId);
            await command.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task ChangePasswordAsync(
        int companyId, int actorUserId, int userId, string password)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, actorUserId);
            await using var command = new NpgsqlCommand("""
                CALL usp_password_upd(
                    @companyId, @actorUserId, @userId, @password)
                """, connection, transaction);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("actorUserId", actorUserId);
            command.Parameters.AddWithValue("userId", userId);
            command.Parameters.AddWithValue("password", PasswordHasher.Hash(password));
            await command.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task SetUserTypePermissionsAsync(
        int companyId, int actorUserId, int userTypeId,
        IReadOnlyList<MenuPermissionRecord> permissions)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, actorUserId);
            await using var typeCheck = new NpgsqlCommand("""
                SELECT 1
                  FROM tbl_user_type_master
                 WHERE company_id = @companyId
                   AND user_type_id = @userTypeId
                """, connection, transaction);
            typeCheck.Parameters.AddWithValue("companyId", companyId);
            typeCheck.Parameters.AddWithValue("userTypeId", userTypeId);
            if (await typeCheck.ExecuteScalarAsync() is null)
            {
                throw new InvalidOperationException("The selected user type does not belong to this company.");
            }

            var activeMenuIds = new HashSet<int>();
            await using (var activeMenus = new NpgsqlCommand("""
                SELECT m.menu_id
                  FROM tbl_manu m
                  JOIN tbl_manu parent
                    ON parent.manu_code = m.menu_upper_code
                   AND parent.menu_upper_code = 0
                   AND NOT parent.islock
                 WHERE m.manu_code IS NULL
                   AND NOT m.islock
                 ORDER BY m.menu_id
                 FOR SHARE OF m, parent
                """, connection, transaction))
            await using (var reader = await activeMenus.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    activeMenuIds.Add(reader.GetInt32(0));
                }
            }

            if (permissions.Select(permission => permission.MenuId).Distinct().Count() != permissions.Count ||
                !activeMenuIds.SetEquals(permissions.Select(permission => permission.MenuId)))
            {
                throw new InvalidOperationException(
                    "The menu list changed. Reload the page and save the permissions again.");
            }

            var payload = System.Text.Json.JsonSerializer.Serialize(permissions.Select(permission => new
            {
                menu_id = permission.MenuId,
                can_view = permission.CanView,
                can_add = permission.CanAdd,
                can_update = permission.CanUpdate,
                can_delete = permission.CanDelete,
                can_export = permission.CanExport,
                can_approve = permission.CanApprove
            }));
            await using var command = new NpgsqlCommand("""
                INSERT INTO tbl_user_type_menupermission (
                    company_id, user_type_id, menu_id, can_view, can_add, can_update,
                    can_delete, can_export, can_approve
                )
                SELECT @companyId, @userTypeId, item.menu_id, item.can_view,
                       item.can_add, item.can_update, item.can_delete,
                       item.can_export, item.can_approve
                  FROM jsonb_to_recordset(@permissions::jsonb) AS item(
                       menu_id INT, can_view BOOLEAN, can_add BOOLEAN, can_update BOOLEAN,
                       can_delete BOOLEAN, can_export BOOLEAN, can_approve BOOLEAN)
                  JOIN tbl_manu m
                    ON m.menu_id = item.menu_id
                   AND NOT m.islock
                   AND m.manu_code IS NULL
                  JOIN tbl_manu parent
                    ON parent.manu_code = m.menu_upper_code
                   AND parent.menu_upper_code = 0
                   AND NOT parent.islock
                ON CONFLICT (company_id, user_type_id, menu_id)
                DO UPDATE SET can_view = EXCLUDED.can_view,
                              can_add = EXCLUDED.can_add,
                              can_update = EXCLUDED.can_update,
                              can_delete = EXCLUDED.can_delete,
                              can_export = EXCLUDED.can_export,
                              can_approve = EXCLUDED.can_approve
                """, connection, transaction);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("userTypeId", userTypeId);
            command.Parameters.AddWithValue("permissions", payload);
            var affectedRows = await command.ExecuteNonQueryAsync();
            if (affectedRows != permissions.Count)
            {
                throw new InvalidOperationException(
                    "Not all menu permissions could be saved. Reload the page and try again.");
            }

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private static async Task SetAuditUserAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, int userId)
    {
        await using var command = new NpgsqlCommand(
            "SELECT set_config('app.user_id', @userId, true)", connection, transaction);
        command.Parameters.AddWithValue("userId", userId.ToString());
        await command.ExecuteNonQueryAsync();
    }

    private static void AddNullableInt(NpgsqlCommand command, string name, int? value) =>
        command.Parameters.Add(new NpgsqlParameter(name, NpgsqlDbType.Integer)
        {
            Value = (object?)value ?? DBNull.Value
        });
}
