using DBLayer.Connection;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

public sealed class PortfolioContentRepository
{
    private readonly ConnectionFactory _factory;

    public PortfolioContentRepository(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<string?> GetAsync(int companyId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT content_json::text
              FROM tbl_company_portfolio
             WHERE company_id = @companyId
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        var result = await command.ExecuteScalarAsync();
        return result is null or DBNull ? null : (string)result;
    }

    public async Task SaveAsync(int companyId, int userId, string contentJson)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO tbl_company_portfolio (company_id, content_json, updated_by)
            SELECT @companyId, @contentJson, @userId
             WHERE EXISTS (
                SELECT 1
                  FROM tbl_company_profile
                 WHERE company_id = @companyId AND is_active
             )
            ON CONFLICT (company_id) DO UPDATE
               SET content_json = EXCLUDED.content_json,
                   updated_by = EXCLUDED.updated_by,
                   updated_at = now()
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("userId", userId);
        command.Parameters.Add(new NpgsqlParameter("contentJson", NpgsqlDbType.Jsonb)
        {
            Value = contentJson
        });

        if (await command.ExecuteNonQueryAsync() != 1)
        {
            throw new KeyNotFoundException("The active company could not be found.");
        }
    }
}
