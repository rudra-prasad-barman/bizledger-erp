using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

public sealed class BankReconciliationRepository
{
    private readonly ConnectionFactory _factory;

    public BankReconciliationRepository(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<IReadOnlyList<BankOption>> GetBanksAsync(int companyId, string? bcode)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT b.account_id,
                   b.bank_name || COALESCE(' - ' || NULLIF(b.account_no, ''), '') || ' (' || l.ledger_name || ')',
                   b.linked_ledger_id
              FROM acc_company_bank b
              JOIN acc_ledger l ON l.ledger_id=b.linked_ledger_id
             WHERE b.company_id=@companyId AND b.is_active AND l.company_id=@companyId
               AND (@bcode IS NULL OR b.bcode=@bcode)
             ORDER BY b.is_default DESC,b.bank_name,b.account_id
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        AddBCode(command, bcode);
        var rows = new List<BankOption>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new BankOption(reader.GetInt32(0), reader.GetString(1), reader.GetInt32(2)));
        }

        return rows;
    }

    public async Task<IReadOnlyList<BankBookEntry>> GetUnreconciledBookEntriesAsync(
        int companyId, int bankAccountId, DateTime asOn, string? bcode)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT * FROM fn_rpt_bank_unreconciled(@companyId,@bankAccountId,@asOn,@bcode)
             ORDER BY ub_date,ub_tran_id
             LIMIT 500
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("bankAccountId", bankAccountId);
        command.Parameters.Add(new NpgsqlParameter("asOn", NpgsqlDbType.Date) { Value = asOn.Date });
        AddBCode(command, bcode);
        var rows = new List<BankBookEntry>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new BankBookEntry(
                reader.GetInt64(0), reader.GetDateTime(1), reader.GetString(2),
                reader.GetString(3), reader.GetDecimal(4),
                reader.IsDBNull(5) ? null : reader.GetString(5)));
        }

        return rows;
    }

    public async Task<IReadOnlyList<BankStatementLine>> GetStatementLinesAsync(
        int companyId, int bankAccountId, DateTime asOn, string? bcode)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT r.recon_id,r.statement_date,r.statement_ref,r.statement_amount,
                   r.statement_drcr,r.matched_tran_id,v.voucher_no,r.reconciled_on,r.remarks
              FROM tbl_bank_reconciliation r
              LEFT JOIN wacc_tran w ON w.tran_id=r.matched_tran_id AND w.company_id=r.company_id
              LEFT JOIN tbl_voucher_master v ON v.voucher_id=w.voucher_id AND v.company_id=r.company_id
             WHERE r.company_id=@companyId AND r.bank_account_id=@bankAccountId
               AND r.statement_date<=@asOn AND (@bcode IS NULL OR r.bcode=@bcode)
             ORDER BY r.statement_date DESC,r.recon_id DESC
             LIMIT 500
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("bankAccountId", bankAccountId);
        command.Parameters.Add(new NpgsqlParameter("asOn", NpgsqlDbType.Date) { Value = asOn.Date });
        AddBCode(command, bcode);
        var rows = new List<BankStatementLine>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new BankStatementLine(
                reader.GetInt64(0), reader.GetDateTime(1),
                reader.IsDBNull(2) ? null : reader.GetString(2), reader.GetDecimal(3),
                reader.GetString(4), reader.IsDBNull(5) ? null : reader.GetInt64(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetDateTime(7),
                reader.IsDBNull(8) ? null : reader.GetString(8)));
        }

        return rows;
    }

    public async Task<long> CreateStatementLineAsync(
        int companyId, int userId, int bankAccountId, DateTime date, string? reference,
        decimal amount, string side, long? matchedTransactionId, string? remarks, string? bcode)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, userId, bcode);
            await using var command = new NpgsqlCommand("""
                CALL usp_bank_reconcile_ins(
                    p_recon_id => @reconId,
                    p_company_id => @companyId,
                    p_user_id => @userId,
                    p_bank_account_id => @bankAccountId,
                    p_statement_date => @statementDate,
                    p_statement_ref => @statementRef,
                    p_statement_amount => @amount,
                    p_statement_drcr => @side,
                    p_matched_tran_id => @matchedTransactionId,
                    p_remarks => @remarks,
                    p_bcode => @bcode)
                """, connection, transaction);
            command.Parameters.Add(new NpgsqlParameter("reconId", NpgsqlDbType.Bigint) { Value = 0L });
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("userId", userId);
            AddBCode(command, bcode);
            command.Parameters.AddWithValue("bankAccountId", bankAccountId);
            command.Parameters.Add(new NpgsqlParameter("statementDate", NpgsqlDbType.Date) { Value = date.Date });
            AddText(command, "statementRef", reference);
            command.Parameters.AddWithValue("amount", amount);
            command.Parameters.AddWithValue("side", side);
            AddNullableBigint(command, "matchedTransactionId", matchedTransactionId);
            AddText(command, "remarks", remarks);
            var id = await ReadInOutIdAsync(command);
            await transaction.CommitAsync();
            return id;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public Task MatchAsync(
        int companyId, int userId, long reconciliationId, long transactionId, string? bcode) =>
        ExecuteAsync(companyId, userId, bcode, """
            CALL usp_bank_match_ins(
                p_recon_id => @reconId,
                p_company_id => @companyId,
                p_user_id => @userId,
                p_matched_tran_id => @transactionId,
                p_bcode => @bcode)
            """, command =>
        {
            command.Parameters.AddWithValue("reconId", reconciliationId);
            command.Parameters.AddWithValue("transactionId", transactionId);
        });

    public Task UnmatchAsync(
        int companyId, int userId, long reconciliationId, string? bcode) =>
        ExecuteAsync(companyId, userId, bcode, """
            CALL usp_bank_match_del(
                p_recon_id => @reconId,
                p_company_id => @companyId,
                p_user_id => @userId,
                p_bcode => @bcode)
            """, command => command.Parameters.AddWithValue("reconId", reconciliationId));

    private async Task ExecuteAsync(
        int companyId, int userId, string? bcode, string sql, Action<NpgsqlCommand> configure)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, userId, bcode);
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("userId", userId);
            AddBCode(command, bcode);
            configure(command);
            await command.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private static async Task<long> ReadInOutIdAsync(NpgsqlCommand command)
    {
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            throw new InvalidOperationException("The reconciliation procedure returned no ID.");
        }

        return reader.GetInt64(0);
    }

    private static async Task SetAuditUserAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, int userId, string? bcode = null)
    {
        await using var command = new NpgsqlCommand(
            "SELECT set_config('app.user_id', @userId, true), set_config('app.branch_bcode', @bcode, true)",
            connection, transaction);
        command.Parameters.AddWithValue("userId", userId.ToString());
        command.Parameters.AddWithValue("bcode", bcode ?? string.Empty);
        await command.ExecuteNonQueryAsync();
    }

    private static void AddText(NpgsqlCommand command, string name, string? value) =>
        command.Parameters.Add(new NpgsqlParameter(name, NpgsqlDbType.Text)
        {
            Value = (object?)value ?? DBNull.Value
        });

    private static void AddNullableBigint(NpgsqlCommand command, string name, long? value) =>
        command.Parameters.Add(new NpgsqlParameter(name, NpgsqlDbType.Bigint)
        {
            Value = (object?)value ?? DBNull.Value
        });

    private static void AddBCode(NpgsqlCommand command, string? bcode) =>
        command.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Text)
        {
            Value = (object?)bcode ?? DBNull.Value
        });
}
