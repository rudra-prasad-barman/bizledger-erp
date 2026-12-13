using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

public sealed class FinancialYearRepository
{
    private readonly ConnectionFactory _factory;

    public FinancialYearRepository(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<IReadOnlyList<FinancialYearRecord>> GetAsync(int companyId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT fy_id, fy_label, start_date, end_date, is_closed, is_current
              FROM acc_financial_year
             WHERE company_id = @companyId
             ORDER BY start_date DESC, fy_id DESC
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);

        var years = new List<FinancialYearRecord>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            years.Add(new FinancialYearRecord(
                reader.GetInt32(0), reader.GetString(1), reader.GetDateTime(2),
                reader.GetDateTime(3), reader.GetBoolean(4), reader.GetBoolean(5)));
        }

        return years;
    }

    public async Task<int> CreateAsync(
        int companyId, int userId, string label, DateTime startDate, DateTime endDate, bool isCurrent)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, userId);
            if (isCurrent)
            {
                await using var deactivate = new NpgsqlCommand("""
                    UPDATE acc_financial_year SET is_current = FALSE
                     WHERE company_id = @companyId AND is_current
                    """, connection, transaction);
                deactivate.Parameters.AddWithValue("companyId", companyId);
                await deactivate.ExecuteNonQueryAsync();
            }

            await using var create = new NpgsqlCommand("""
                CALL usp_fy_ins(@companyId, @userId, @label, @startDate, @endDate)
                """, connection, transaction);
            create.Parameters.AddWithValue("companyId", companyId);
            create.Parameters.AddWithValue("userId", userId);
            create.Parameters.AddWithValue("label", label);
            create.Parameters.Add(new NpgsqlParameter("startDate", NpgsqlDbType.Date) { Value = startDate.Date });
            create.Parameters.Add(new NpgsqlParameter("endDate", NpgsqlDbType.Date) { Value = endDate.Date });
            await create.ExecuteNonQueryAsync();

            await using var find = new NpgsqlCommand("""
                SELECT fy_id FROM acc_financial_year
                 WHERE company_id = @companyId AND fy_label = @label
                """, connection, transaction);
            find.Parameters.AddWithValue("companyId", companyId);
            find.Parameters.AddWithValue("label", label);
            var financialYearId = Convert.ToInt32(await find.ExecuteScalarAsync());
            if (isCurrent)
            {
                await using var activate = new NpgsqlCommand("""
                    UPDATE acc_financial_year
                       SET is_current = TRUE
                     WHERE company_id = @companyId AND fy_id = @financialYearId
                    """, connection, transaction);
                activate.Parameters.AddWithValue("companyId", companyId);
                activate.Parameters.AddWithValue("financialYearId", financialYearId);
                await activate.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();
            return financialYearId;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task SetStateAsync(
        int companyId, int userId, int financialYearId, bool isCurrent, bool isClosed)
    {
        if (isCurrent && isClosed)
        {
            throw new ArgumentException("A closed financial year cannot be current.");
        }

        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, userId);
            if (isCurrent)
            {
                await using var deactivate = new NpgsqlCommand("""
                    UPDATE acc_financial_year SET is_current = FALSE
                     WHERE company_id = @companyId AND fy_id <> @financialYearId AND is_current
                    """, connection, transaction);
                deactivate.Parameters.AddWithValue("companyId", companyId);
                deactivate.Parameters.AddWithValue("financialYearId", financialYearId);
                await deactivate.ExecuteNonQueryAsync();
            }

            await using var update = new NpgsqlCommand("""
                UPDATE acc_financial_year
                   SET is_current = @isCurrent,
                       is_closed = @isClosed
                 WHERE company_id = @companyId AND fy_id = @financialYearId
                """, connection, transaction);
            update.Parameters.AddWithValue("companyId", companyId);
            update.Parameters.AddWithValue("financialYearId", financialYearId);
            update.Parameters.AddWithValue("isCurrent", isCurrent);
            update.Parameters.AddWithValue("isClosed", isClosed);
            if (await update.ExecuteNonQueryAsync() != 1)
            {
                throw new KeyNotFoundException("The financial year does not belong to this company.");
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
}
