using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Data.Admin;

public sealed class AdoAdmin : IAdoAdmin
{
    private readonly ConnectionFactory _factory;

    public AdoAdmin(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public Task<IReadOnlyList<AdminMasterRecord>> BranchesAsync(int companyId) =>
        ReadNamedMastersAsync(companyId, "tbl_branch_master", "branch_id", "branch_name", true);

    public Task<IReadOnlyList<AdminMasterRecord>> UserTypesAsync(int companyId) =>
        ReadNamedMastersAsync(companyId, "tbl_user_type_master", "user_type_id", "type_name", false);

    public Task<IReadOnlyList<AdminMasterRecord>> DesignationsAsync(int companyId) =>
        ReadNamedMastersAsync(companyId, "tbl_designation_master", "designation_id", "designation_name", false);

    public async Task<IReadOnlyList<AccountGroupRecord>> AccountGroupsAsync(int companyId)
    {
        const string sql = """
            SELECT child.group_id, child.group_name, child.parent_group_id,
                   parent.group_name, child.nature, child.affects_gross_profit, child.is_system
              FROM acc_account_group child
              LEFT JOIN acc_account_group parent
                ON parent.company_id = child.company_id
               AND parent.group_id = child.parent_group_id
             WHERE child.company_id = @companyId
             ORDER BY child.group_name
            """;
        var result = new List<AccountGroupRecord>();
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(new AccountGroupRecord(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetInt32(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetString(4),
                reader.GetBoolean(5),
                reader.GetBoolean(6)));
        }

        return result;
    }

    public async Task<IReadOnlyList<CodeSequenceRecord>> CodeSequencesAsync(int companyId)
    {
        const string sql = """
            SELECT s.series_id, s.fy_id, fy.fy_label,
                   CASE WHEN s.entity_code <> '' THEN s.entity_code ELSE s.voucher_type END,
                   s.entity_code = '', s.prefix, s.last_no, s.last_no + 1, s.pad_length
              FROM tbl_code_sequence s
              JOIN acc_financial_year fy
                ON fy.company_id = s.company_id AND fy.fy_id = s.fy_id
             WHERE s.company_id = @companyId
               AND (
                   s.entity_code IN ('PTR', 'DST', 'VND', 'EMP', 'STK')
                   OR s.voucher_type IN ('SALE', 'PURCHASE')
               )
             ORDER BY fy.start_date DESC, s.entity_code, s.voucher_type
            """;
        var result = new List<CodeSequenceRecord>();
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(new CodeSequenceRecord(
                reader.GetInt32(0),
                reader.GetInt32(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetBoolean(4),
                reader.GetString(5),
                reader.GetInt32(6),
                reader.GetInt32(7),
                reader.GetInt32(8)));
        }

        return result;
    }

    public Task<IReadOnlyList<AdminOptionRecord>> BranchOptionsAsync(int companyId, int? selectedId) =>
        ReadOptionsAsync(companyId, selectedId, "tbl_branch_master", "branch_id", "branch_name");

    public Task<IReadOnlyList<AdminOptionRecord>> UserTypeOptionsAsync(int companyId, int? selectedId) =>
        ReadOptionsAsync(companyId, selectedId, "tbl_user_type_master", "user_type_id", "type_name");

    public Task<IReadOnlyList<AdminOptionRecord>> DesignationOptionsAsync(int companyId, int? selectedId) =>
        ReadOptionsAsync(companyId, selectedId, "tbl_designation_master", "designation_id", "designation_name");

    public Task SaveBranchAsync(int companyId, int userId, int? id, string name, string? address, string? phone, bool isActive) =>
        SaveNamedMasterAsync(
            companyId, userId, id, "tbl_branch_master", "branch_id", "branch_name",
            name, address, phone, isActive);

    public Task SaveUserTypeAsync(int companyId, int userId, int? id, string name, bool isActive) =>
        SaveNamedMasterAsync(
            companyId, userId, id, "tbl_user_type_master", "user_type_id", "type_name",
            name, null, null, isActive);

    public Task SaveDesignationAsync(int companyId, int userId, int? id, string name, bool isActive) =>
        SaveNamedMasterAsync(
            companyId, userId, id, "tbl_designation_master", "designation_id", "designation_name",
            name, null, null, isActive);

    public async Task CreateAccountGroupAsync(
        int companyId, int userId, string name, int? parentId, string? parentPrimary,
        string nature, bool affectsGrossProfit)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, userId);
            if (parentId.HasValue)
            {
                await using var parentCommand = new NpgsqlCommand(
                    "SELECT 1 FROM acc_account_group WHERE company_id = @companyId AND group_id = @parentId",
                    connection,
                    transaction);
                parentCommand.Parameters.AddWithValue("companyId", companyId);
                parentCommand.Parameters.AddWithValue("parentId", parentId.Value);
                if (await parentCommand.ExecuteScalarAsync() is null)
                {
                    throw new InvalidOperationException("The selected parent group does not belong to this company.");
                }
            }

            await using var command = new NpgsqlCommand("""
                INSERT INTO acc_account_group
                    (company_id, group_name, parent_group_id, parent_primary, nature, affects_gross_profit)
                VALUES
                    (@companyId, @name, @parentId, @parentPrimary, @nature, @affectsGrossProfit)
                """, connection, transaction);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("name", name);
            command.Parameters.AddWithValue("parentId", (object?)parentId ?? DBNull.Value);
            command.Parameters.AddWithValue("parentPrimary", (object?)parentPrimary ?? DBNull.Value);
            command.Parameters.AddWithValue("nature", nature);
            command.Parameters.AddWithValue("affectsGrossProfit", affectsGrossProfit);
            await command.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task UpdateCodeSequenceAsync(
        int companyId, int userId, int id, string prefix, int startFrom, int padLength)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, userId);
            await using var read = new NpgsqlCommand("""
                SELECT last_no
                  FROM tbl_code_sequence
                 WHERE company_id = @companyId
                   AND series_id = @id
                   AND (
                       entity_code IN ('PTR', 'DST', 'VND', 'EMP', 'STK')
                       OR voucher_type IN ('SALE', 'PURCHASE')
                   )
                 FOR UPDATE
                """, connection, transaction);
            read.Parameters.AddWithValue("companyId", companyId);
            read.Parameters.AddWithValue("id", id);
            var currentLastNumber = await read.ExecuteScalarAsync();
            if (currentLastNumber is null)
            {
                throw new InvalidOperationException("The requested entity code sequence was not found.");
            }

            var currentNextNumber = Convert.ToInt32(currentLastNumber) + 1;
            if (startFrom < currentNextNumber)
            {
                throw new InvalidOperationException("The next number cannot be reduced because that could reuse an existing code.");
            }

            await using var update = new NpgsqlCommand("""
                UPDATE tbl_code_sequence
                   SET prefix = @prefix,
                       last_no = @lastNumber,
                       pad_length = @padLength
                 WHERE company_id = @companyId AND series_id = @id
                   AND (
                       entity_code IN ('PTR', 'DST', 'VND', 'EMP', 'STK')
                       OR voucher_type IN ('SALE', 'PURCHASE')
                   )
                """, connection, transaction);
            update.Parameters.AddWithValue("prefix", prefix);
            update.Parameters.AddWithValue("lastNumber", startFrom - 1);
            update.Parameters.AddWithValue("padLength", padLength);
            update.Parameters.AddWithValue("companyId", companyId);
            update.Parameters.AddWithValue("id", id);
            await update.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private async Task<IReadOnlyList<AdminMasterRecord>> ReadNamedMastersAsync(
        int companyId, string table, string idColumn, string nameColumn, bool hasBranchDetails)
    {
        var sql = hasBranchDetails
            ? $"""
                SELECT {idColumn}, {nameColumn}, address, phone, is_active
                  FROM {table}
                 WHERE company_id = @companyId
                 ORDER BY {nameColumn}
                """
            : $"""
                SELECT {idColumn}, {nameColumn}, NULL::TEXT, NULL::TEXT, is_active
                  FROM {table}
                 WHERE company_id = @companyId
                 ORDER BY {nameColumn}
                """;
        var result = new List<AdminMasterRecord>();
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(new AdminMasterRecord(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetBoolean(4)));
        }

        return result;
    }

    private async Task<IReadOnlyList<AdminOptionRecord>> ReadOptionsAsync(
        int companyId, int? selectedId, string table, string idColumn, string nameColumn)
    {
        var sql = $"""
            SELECT {idColumn}, {nameColumn}
              FROM {table}
             WHERE company_id = @companyId
               AND (is_active OR {idColumn} = @selectedId)
             ORDER BY {nameColumn}
            """;
        var result = new List<AdminOptionRecord>();
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.Add(new NpgsqlParameter("selectedId", NpgsqlDbType.Integer)
        {
            Value = (object?)selectedId ?? DBNull.Value
        });
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(new AdminOptionRecord(reader.GetInt32(0), reader.GetString(1)));
        }

        return result;
    }

    private async Task SaveNamedMasterAsync(
        int companyId, int userId, int? id, string table, string idColumn, string nameColumn,
        string name, string? address, string? phone, bool isActive)
    {
        var hasBranchDetails = table == "tbl_branch_master";
        if (table is not ("tbl_branch_master" or "tbl_user_type_master" or "tbl_designation_master"))
        {
            throw new ArgumentOutOfRangeException(nameof(table));
        }

        var sql = id.HasValue
            ? hasBranchDetails
                ? $"""
                    UPDATE {table}
                       SET {nameColumn} = @name, address = @address, phone = @phone, is_active = @isActive
                     WHERE company_id = @companyId AND {idColumn} = @id
                    """
                : $"""
                    UPDATE {table}
                       SET {nameColumn} = @name, is_active = @isActive
                     WHERE company_id = @companyId AND {idColumn} = @id
                    """
            : hasBranchDetails
                ? $"""
                    INSERT INTO {table} (company_id, {nameColumn}, address, phone, is_active)
                    VALUES (@companyId, @name, @address, @phone, @isActive)
                    """
                : $"""
                    INSERT INTO {table} (company_id, {nameColumn}, is_active)
                    VALUES (@companyId, @name, @isActive)
                    """;

        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, userId);
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("name", name);
            command.Parameters.AddWithValue("isActive", isActive);
            if (id.HasValue)
            {
                command.Parameters.AddWithValue("id", id.Value);
            }
            if (hasBranchDetails)
            {
                command.Parameters.Add(new NpgsqlParameter("address", NpgsqlDbType.Text)
                {
                    Value = (object?)address ?? DBNull.Value
                });
                command.Parameters.Add(new NpgsqlParameter("phone", NpgsqlDbType.Varchar)
                {
                    Value = (object?)phone ?? DBNull.Value
                });
            }

            var affected = await command.ExecuteNonQueryAsync();
            if (id.HasValue && affected == 0)
            {
                throw new InvalidOperationException("The selected master record was not found for this company.");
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
        command.Parameters.AddWithValue("userId", userId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync();
    }
}
