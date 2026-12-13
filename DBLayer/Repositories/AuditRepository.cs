using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

public sealed class AuditRepository
{
    private readonly ConnectionFactory _factory;

    public AuditRepository(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<AuditFilterOptions> GetFilterOptionsAsync(int companyId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        var tables = new List<string>();
        await using (var command = new NpgsqlCommand("""
            SELECT DISTINCT table_name
              FROM tbl_audit_log
             WHERE company_id=@companyId
             ORDER BY table_name
            """, connection))
        {
            command.Parameters.AddWithValue("companyId", companyId);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }
        }

        var users = new List<AuditFilterOption>();
        await using (var command = new NpgsqlCommand("""
            SELECT user_id,COALESCE(full_name,user_name)
              FROM tbl_user_master
             WHERE company_id=@companyId
             ORDER BY COALESCE(full_name,user_name)
            """, connection))
        {
            command.Parameters.AddWithValue("companyId", companyId);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                users.Add(new AuditFilterOption(reader.GetInt32(0), reader.GetString(1)));
            }
        }

        return new AuditFilterOptions(tables, users);
    }

    public async Task<(IReadOnlyList<AuditRecord> Rows, int Total)> SearchAsync(
        int companyId,
        string? tableName,
        string? recordId,
        int? userId,
        string? operation,
        DateTime? from,
        DateTime? to,
        int page,
        int pageSize,
        string? bcode)
    {
        const string query = """
            SELECT a.au_audit_id,a.au_table,a.au_record,a.au_operation,a.au_user_id,
                   u.user_name,a.au_ip::text,a.au_changed_at,
                   jsonb_pretty(a.au_old),jsonb_pretty(a.au_new)
              FROM fn_rpt_audit_log(
                   @companyId,@tableName,@recordId,@userId,@operation,@fromTime,@toTime,@bcode) a
              LEFT JOIN tbl_user_master u
                ON u.user_id=a.au_user_id AND u.company_id=@companyId
             ORDER BY a.au_changed_at DESC,a.au_audit_id DESC
             LIMIT @pageSize OFFSET @offset
            """;

        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var countCommand = new NpgsqlCommand("""
            SELECT count(*)
              FROM fn_rpt_audit_log(
                   @companyId,@tableName,@recordId,@userId,@operation,@fromTime,@toTime,@bcode)
            """, connection);
        AddFilterParameters(countCommand, companyId, tableName, recordId, userId, operation, from, to, bcode);
        var total = Convert.ToInt32(await countCommand.ExecuteScalarAsync());

        await using var command = new NpgsqlCommand(query, connection);
        AddFilterParameters(command, companyId, tableName, recordId, userId, operation, from, to, bcode);
        command.Parameters.AddWithValue("offset", (long)(page - 1) * pageSize);
        command.Parameters.AddWithValue("pageSize", pageSize);
        var rows = new List<AuditRecord>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new AuditRecord(
                reader.GetInt64(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetInt32(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.GetDateTime(7),
                reader.IsDBNull(8) ? null : reader.GetString(8),
                reader.IsDBNull(9) ? null : reader.GetString(9)));
        }

        return (rows, total);
    }

    private static void AddFilterParameters(
        NpgsqlCommand command,
        int companyId,
        string? tableName,
        string? recordId,
        int? userId,
        string? operation,
        DateTime? from,
        DateTime? to,
        string? bcode)
    {
        command.Parameters.AddWithValue("companyId", companyId);
        AddNullableText(command, "tableName", tableName);
        AddNullableText(command, "recordId", recordId);
        command.Parameters.Add(new NpgsqlParameter("userId", NpgsqlDbType.Integer)
        {
            Value = (object?)userId ?? DBNull.Value
        });
        AddNullableText(command, "operation", operation);
        AddNullableTimestamp(command, "fromTime", from);
        AddNullableTimestamp(command, "toTime", to);
        AddNullableText(command, "bcode", bcode);
    }

    private static void AddNullableText(NpgsqlCommand command, string name, string? value) =>
        command.Parameters.Add(new NpgsqlParameter(name, NpgsqlDbType.Text)
        {
            Value = (object?)value ?? DBNull.Value
        });

    private static void AddNullableTimestamp(NpgsqlCommand command, string name, DateTime? value) =>
        command.Parameters.Add(new NpgsqlParameter(name, NpgsqlDbType.TimestampTz)
        {
            Value = value.HasValue
                ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
                : DBNull.Value
        });
}
