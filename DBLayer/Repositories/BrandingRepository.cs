using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

public sealed class BrandingRepository
{
    private readonly ConnectionFactory _factory;

    public BrandingRepository(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<BrandingProfile?> GetAsync(int companyId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT logo_url,login_background_url,0.15::numeric
              FROM tbl_company_profile
             WHERE company_id=@companyId AND is_active
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync()
            ? new BrandingProfile(
                reader.IsDBNull(0) ? null : reader.GetString(0),
                reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.GetDecimal(2))
            : null;
    }

    public async Task UpdateAsync(
        int companyId, int userId, string? logoUrl, string? backgroundUrl, decimal opacity)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await using (var auditUser = new NpgsqlCommand(
                "SELECT set_config('app.user_id', @userId, true)", connection, transaction))
            {
                auditUser.Parameters.AddWithValue("userId", userId.ToString());
                await auditUser.ExecuteNonQueryAsync();
            }

            await using var command = new NpgsqlCommand("""
                UPDATE tbl_company_profile
                   SET logo_url=@logoUrl,
                       login_background_url=@backgroundUrl
                 WHERE company_id=@companyId AND is_active
                """, connection, transaction);
            command.Parameters.Add(new NpgsqlParameter("logoUrl", NpgsqlDbType.Text)
            {
                Value = (object?)logoUrl ?? DBNull.Value
            });
            command.Parameters.Add(new NpgsqlParameter("backgroundUrl", NpgsqlDbType.Text)
            {
                Value = (object?)backgroundUrl ?? DBNull.Value
            });
            command.Parameters.AddWithValue("companyId", companyId);
            if (await command.ExecuteNonQueryAsync() != 1)
            {
                throw new InvalidOperationException("The active company branding profile was not found.");
            }

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<IReadOnlyList<LoginCompany>> GetActiveCompaniesAsync()
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT company_id,company_name,logo_url,login_background_url,0.15::numeric
              FROM tbl_company_profile
             WHERE is_active
             ORDER BY company_name
            """, connection);
        var companies = new List<LoginCompany>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            companies.Add(new LoginCompany(
                reader.GetInt32(0), reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetDecimal(4)));
        }

        return companies;
    }
}
