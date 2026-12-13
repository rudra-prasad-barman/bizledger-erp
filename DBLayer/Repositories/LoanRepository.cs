using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

public sealed class LoanRepository
{
    private readonly ConnectionFactory _factory;

    public LoanRepository(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<(IReadOnlyList<Loan> Rows, int Total, int Filtered)> SearchAsync(
        int companyId, string? search, int start, int length)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        var filter = "l.company_id=@companyId";
        if (!string.IsNullOrWhiteSpace(search))
        {
            filter += " AND (l.loan_name ILIKE @search OR l.loan_type ILIKE @search OR COALESCE(l.lender_bank_name,'') ILIKE @search)";
        }

        var total = await CountAsync(connection,
            "SELECT count(*) FROM tbl_loanmaster WHERE company_id=@companyId", companyId);
        await using var filteredCommand = new NpgsqlCommand($"""
            SELECT count(*) FROM tbl_loanmaster l WHERE {filter}
            """, connection);
        AddSearchParameters(filteredCommand, companyId, search);
        var filtered = Convert.ToInt32(await filteredCommand.ExecuteScalarAsync());

        await using var command = new NpgsqlCommand($"""
            SELECT l.loan_id,l.vehicle_id,l.loan_name,l.lender_bank_name,l.loan_account_no,
                   l.loan_type,l.principal_amount,l.interest_rate,l.emi_amount,
                   l.total_installments,l.paid_installments,l.outstanding_principal,
                   l.start_date,l.next_emi_date,l.principal_ledger_id,pl.ledger_name,
                   l.interest_ledger_id,il.ledger_name,v.vehicle_no,l.loan_status,
                   EXISTS (SELECT 1 FROM tbl_voucher_master m
                            WHERE m.loan_id=l.loan_id AND m.voucher_type='JOURNAL'
                              AND m.voucher_status='POSTED')
              FROM tbl_loanmaster l
              JOIN acc_ledger pl ON pl.ledger_id=l.principal_ledger_id
              JOIN acc_ledger il ON il.ledger_id=l.interest_ledger_id
              LEFT JOIN tbl_vehicle_master v ON v.vehicle_id=l.vehicle_id
             WHERE {filter}
             ORDER BY l.loan_name
             OFFSET @start LIMIT @length
            """, connection);
        AddSearchParameters(command, companyId, search);
        command.Parameters.AddWithValue("start", Math.Max(0, start));
        command.Parameters.AddWithValue("length", length > 0 ? Math.Min(length, 100) : 10);
        var rows = new List<Loan>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(Map(reader));
        }

        return (rows, total, filtered);
    }

    public async Task<Loan?> GetAsync(int companyId, int loanId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"""
            SELECT l.loan_id,l.vehicle_id,l.loan_name,l.lender_bank_name,l.loan_account_no,
                   l.loan_type,l.principal_amount,l.interest_rate,l.emi_amount,
                   l.total_installments,l.paid_installments,l.outstanding_principal,
                   l.start_date,l.next_emi_date,l.principal_ledger_id,pl.ledger_name,
                   l.interest_ledger_id,il.ledger_name,v.vehicle_no,l.loan_status,
                   EXISTS (SELECT 1 FROM tbl_voucher_master m
                            WHERE m.loan_id=l.loan_id AND m.voucher_type='JOURNAL'
                              AND m.voucher_status='POSTED')
              FROM tbl_loanmaster l
              JOIN acc_ledger pl ON pl.ledger_id=l.principal_ledger_id
              JOIN acc_ledger il ON il.ledger_id=l.interest_ledger_id
              LEFT JOIN tbl_vehicle_master v ON v.vehicle_id=l.vehicle_id
             WHERE l.company_id=@companyId AND l.loan_id=@loanId
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("loanId", loanId);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? Map(reader) : null;
    }

    public async Task<LoanOptions> GetOptionsAsync(int companyId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        var vehicles = await ReadOptionsAsync(connection, """
            SELECT vehicle_id,vehicle_no FROM tbl_vehicle_master
             WHERE company_id=@companyId AND is_active ORDER BY vehicle_no
            """, companyId);
        var principalLedgers = await ReadOptionsAsync(connection, """
            SELECT l.ledger_id,l.ledger_name
              FROM acc_ledger l JOIN acc_account_group g ON g.group_id=l.group_id
             WHERE l.company_id=@companyId AND l.is_active AND NOT l.is_system
               AND g.group_name IN ('Secured Loans','Unsecured Loans')
             ORDER BY l.ledger_name
            """, companyId);
        var interestLedgers = await ReadOptionsAsync(connection, """
            SELECT l.ledger_id,l.ledger_name
              FROM acc_ledger l JOIN acc_account_group g ON g.group_id=l.group_id
             WHERE l.company_id=@companyId AND l.is_active AND NOT l.is_system
               AND g.nature='EXPENSE'
             ORDER BY l.ledger_name
            """, companyId);
        var cashBankLedgers = await ReadOptionsAsync(connection, """
            SELECT l.ledger_id,l.ledger_name
              FROM acc_ledger l JOIN acc_account_group g ON g.group_id=l.group_id
             WHERE l.company_id=@companyId AND l.is_active
               AND g.group_name IN ('Cash-in-Hand','Bank Accounts')
             ORDER BY g.group_name,l.ledger_name
            """, companyId);
        var paymentModes = await ReadOptionsAsync(connection, """
            SELECT mode_id,mode_name FROM tbl_payment_mode
             WHERE company_id=@companyId AND is_active
             ORDER BY display_order,mode_name
            """, companyId);
        return new LoanOptions(vehicles, principalLedgers, interestLedgers, cashBankLedgers, paymentModes);
    }

    public async Task<int> UpsertAsync(int companyId, int userId, LoanDraft loan)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, userId);
            await using var command = new NpgsqlCommand("""
                CALL usp_loan_upd(
                    p_loan_id => @loanId,
                    p_company_id => @companyId,
                    p_user_id => @userId,
                    p_loan_name => @loanName,
                    p_loan_type => @loanType,
                    p_principal_amount => @principal,
                    p_interest_rate => @interestRate,
                    p_emi_amount => @emi,
                    p_total_installments => @installments,
                    p_start_date => @startDate,
                    p_principal_ledger_id => @principalLedgerId,
                    p_interest_ledger_id => @interestLedgerId,
                    p_vehicle_id => @vehicleId,
                    p_lender_bank_name => @lender,
                    p_loan_account_no => @accountNo,
                    p_next_emi_date => @nextEmiDate)
                """, connection, transaction);
            command.Parameters.Add(new NpgsqlParameter("loanId", NpgsqlDbType.Integer)
            {
                Value = loan.Id > 0 ? loan.Id : DBNull.Value
            });
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("userId", userId);
            command.Parameters.AddWithValue("loanName", loan.Name);
            command.Parameters.AddWithValue("loanType", loan.Type);
            command.Parameters.AddWithValue("principal", loan.Principal);
            command.Parameters.AddWithValue("interestRate", loan.InterestRate);
            command.Parameters.AddWithValue("emi", loan.Emi);
            command.Parameters.AddWithValue("installments", loan.TotalInstallments);
            command.Parameters.Add(new NpgsqlParameter("startDate", NpgsqlDbType.Date) { Value = loan.StartDate.Date });
            command.Parameters.AddWithValue("principalLedgerId", loan.PrincipalLedgerId);
            command.Parameters.AddWithValue("interestLedgerId", loan.InterestLedgerId);
            AddNullableInt(command, "vehicleId", loan.VehicleId);
            AddText(command, "lender", loan.Lender);
            AddText(command, "accountNo", loan.AccountNo);
            AddDate(command, "nextEmiDate", loan.NextEmiDate);

            int loanId;
            await using (var reader = await command.ExecuteReaderAsync())
            {
                if (!await reader.ReadAsync())
                {
                    throw new InvalidOperationException("The loan procedure returned no loan ID.");
                }

                loanId = reader.GetInt32(0);
            }

            await transaction.CommitAsync();
            return loanId;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> DeleteAsync(int companyId, int userId, int loanId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, userId);
            await using var command = new NpgsqlCommand("""
                DELETE FROM tbl_loanmaster l
                 WHERE l.company_id = @companyId
                   AND l.loan_id = @loanId
                   AND NOT EXISTS (
                       SELECT 1
                         FROM tbl_voucher_master v
                        WHERE v.company_id = l.company_id
                          AND v.loan_id = l.loan_id
                   )
                RETURNING l.loan_id
                """, connection, transaction);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("loanId", loanId);
            var deletedId = await command.ExecuteScalarAsync();
            await transaction.CommitAsync();
            return deletedId is not null;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public Task<long> PostDisbursementAsync(
        int companyId, int userId, int loanId, DateTime date, int bankLedgerId, string? narration)
    {
        return ExecuteVoucherAsync(companyId, userId, """
            CALL usp_loan_disburse_post(
                p_voucher_id => @voucherId,
                p_company_id => @companyId,
                p_user_id => @userId,
                p_loan_id => @loanId,
                p_disburse_date => @date,
                p_bank_ledger_id => @bankLedgerId,
                p_narration => @narration,
                p_bcode => NULL::text)
            """, command =>
        {
            command.Parameters.AddWithValue("loanId", loanId);
            command.Parameters.Add(new NpgsqlParameter("date", NpgsqlDbType.Date) { Value = date.Date });
            command.Parameters.AddWithValue("bankLedgerId", bankLedgerId);
            AddText(command, "narration", narration);
        });
    }

    public Task<long> PostEmiAsync(
        int companyId, int userId, int loanId, DateTime date, int paymentLedgerId,
        decimal penalty, int? paymentModeId, string? reference, string? remarks)
    {
        return ExecuteVoucherAsync(companyId, userId, """
            CALL usp_loan_emi_post(
                p_voucher_id => @voucherId,
                p_company_id => @companyId,
                p_user_id => @userId,
                p_loan_id => @loanId,
                p_payment_date => @date,
                p_pay_ledger_id => @paymentLedgerId,
                p_penalty => @penalty,
                p_payment_mode_id => @paymentModeId,
                p_reference => @reference,
                p_remarks => @remarks,
                p_bcode => NULL::text)
            """, command =>
        {
            command.Parameters.AddWithValue("loanId", loanId);
            command.Parameters.Add(new NpgsqlParameter("date", NpgsqlDbType.Date) { Value = date.Date });
            command.Parameters.AddWithValue("paymentLedgerId", paymentLedgerId);
            command.Parameters.AddWithValue("penalty", penalty);
            AddNullableInt(command, "paymentModeId", paymentModeId);
            AddText(command, "reference", reference);
            AddText(command, "remarks", remarks);
        });
    }

    public async Task<IReadOnlyList<LoanOutstanding>> OutstandingAsync(
        int companyId, DateTime asOn, string? bcode)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT * FROM fn_rpt_loan_balance(@companyId,@asOn,@bcode)", connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.Add(new NpgsqlParameter("asOn", NpgsqlDbType.Date) { Value = asOn.Date });
        command.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Text)
            { Value = (object?)bcode ?? DBNull.Value });
        var rows = new List<LoanOutstanding>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new LoanOutstanding(
                reader.GetInt32(0), reader.GetString(1), reader.GetString(2),
                reader.GetDecimal(3), reader.GetDecimal(4), reader.GetInt32(5),
                reader.GetInt32(6), reader.GetDecimal(7), reader.GetDecimal(8),
                reader.IsDBNull(9) ? null : reader.GetDateTime(9), reader.GetString(10)));
        }

        return rows;
    }

    public async Task<IReadOnlyList<LoanEmiPayment>> EmiListAsync(int companyId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT e.emi_payment_id,e.loan_id,l.loan_name,v.vehicle_no,e.payment_date,
                   e.principal_paid,e.interest_paid,e.penalty_amount,e.paid_amount,
                   p.mode_name,e.reference_no,m.voucher_no
              FROM tbl_emipartpayment_master e
              JOIN tbl_loanmaster l ON l.company_id=e.company_id AND l.loan_id=e.loan_id
              LEFT JOIN tbl_vehicle_master v ON v.company_id=l.company_id AND v.vehicle_id=l.vehicle_id
              LEFT JOIN tbl_payment_mode p ON p.company_id=e.company_id AND p.mode_id=e.payment_mode_id
              JOIN tbl_voucher_master m ON m.company_id=e.company_id AND m.voucher_id=e.voucher_id
             WHERE e.company_id=@companyId
             ORDER BY e.payment_date DESC,e.emi_payment_id DESC
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        var rows = new List<LoanEmiPayment>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new LoanEmiPayment(
                reader.GetInt64(0), reader.GetInt32(1), reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3), reader.GetDateTime(4),
                reader.GetDecimal(5), reader.GetDecimal(6), reader.GetDecimal(7),
                reader.GetDecimal(8), reader.IsDBNull(9) ? null : reader.GetString(9),
                reader.IsDBNull(10) ? null : reader.GetString(10), reader.GetString(11)));
        }

        return rows;
    }

    private async Task<long> ExecuteVoucherAsync(
        int companyId, int userId, string sql, Action<NpgsqlCommand> configure)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, userId);
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            command.Parameters.Add(new NpgsqlParameter("voucherId", NpgsqlDbType.Bigint) { Value = 0L });
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("userId", userId);
            configure(command);

            long voucherId;
            await using (var reader = await command.ExecuteReaderAsync())
            {
                if (!await reader.ReadAsync())
                {
                    throw new InvalidOperationException("The loan procedure returned no voucher ID.");
                }

                voucherId = reader.GetInt64(0);
            }

            await transaction.CommitAsync();
            return voucherId;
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

    private static async Task<IReadOnlyList<LoanOption>> ReadOptionsAsync(
        NpgsqlConnection connection, string sql, int companyId)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        var rows = new List<LoanOption>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new LoanOption(reader.GetInt32(0), reader.GetString(1)));
        }

        return rows;
    }

    private static async Task<int> CountAsync(NpgsqlConnection connection, string sql, int companyId)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    private static void AddSearchParameters(NpgsqlCommand command, int companyId, string? search)
    {
        command.Parameters.AddWithValue("companyId", companyId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            command.Parameters.AddWithValue("search", $"%{search.Trim()}%");
        }
    }

    private static Loan Map(NpgsqlDataReader reader) => new(
        reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetInt32(1),
        reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetString(3),
        reader.IsDBNull(4) ? null : reader.GetString(4), reader.GetString(5),
        reader.GetDecimal(6), reader.GetDecimal(7), reader.GetDecimal(8),
        reader.GetInt32(9), reader.GetInt32(10), reader.GetDecimal(11),
        reader.GetDateTime(12), reader.IsDBNull(13) ? null : reader.GetDateTime(13),
        reader.GetInt32(14), reader.GetString(15), reader.GetInt32(16),
        reader.GetString(17), reader.IsDBNull(18) ? null : reader.GetString(18),
        reader.GetString(19), reader.GetBoolean(20));

    private static void AddText(NpgsqlCommand command, string name, string? value) =>
        command.Parameters.Add(new NpgsqlParameter(name, NpgsqlDbType.Text)
        {
            Value = (object?)value ?? DBNull.Value
        });

    private static void AddDate(NpgsqlCommand command, string name, DateTime? value) =>
        command.Parameters.Add(new NpgsqlParameter(name, NpgsqlDbType.Date)
        {
            Value = value.HasValue ? value.Value.Date : DBNull.Value
        });

    private static void AddNullableInt(NpgsqlCommand command, string name, int? value) =>
        command.Parameters.Add(new NpgsqlParameter(name, NpgsqlDbType.Integer)
        {
            Value = (object?)value ?? DBNull.Value
        });
}
