using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;

namespace DBLayer.Repositories;

public sealed class BranchRepository
{
    private readonly ConnectionFactory _factory;

    public BranchRepository(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<BranchContextRecord> GetContextAsync(
        int companyId, int userId, string? requestedBCode)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();

        const string userSql = """
            SELECT upper(btrim(u.user_role)), u.branch_id, b.bcode
              FROM tbl_user_master u
              LEFT JOIN tbl_branch_master b
                ON b.company_id = u.company_id
               AND b.branch_id = u.branch_id
               AND b.is_active
             WHERE u.company_id = @companyId
               AND u.user_id = @userId
               AND u.is_active
               AND NOT u.islock
            """;
        string role;
        int? assignedBranchId;
        string? assignedBCode;
        await using (var command = new NpgsqlCommand(userSql, connection))
        {
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("userId", userId);
            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new InvalidOperationException("The active user branch could not be resolved.");
            }

            role = reader.GetString(0);
            assignedBranchId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
            assignedBCode = reader.IsDBNull(2) ? null : reader.GetString(2);
        }

        var branches = new List<BranchOptionRecord>();
        await using (var command = new NpgsqlCommand("""
            SELECT branch_id, bcode, branch_name
              FROM tbl_branch_master
             WHERE company_id = @companyId AND is_active
             ORDER BY branch_name, bcode
            """, connection))
        {
            command.Parameters.AddWithValue("companyId", companyId);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                branches.Add(new BranchOptionRecord(reader.GetInt32(0), reader.GetString(1), reader.GetString(2)));
            }
        }

        return BranchContextResolver.Resolve(
            role, assignedBranchId, assignedBCode, requestedBCode, branches);
    }
}
