using DBLayer.Connection;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

public sealed class ShopExpenseRepository
{
    private readonly ConnectionFactory _factory;

    public ShopExpenseRepository(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<(IReadOnlyList<(int Id,string Name)> Types,
        IReadOnlyList<(int Id,string Name)> Vendors,
        IReadOnlyList<(int Id,string Name)> PaymentModes,
        IReadOnlyList<(int Id,string Name)> Banks)> OptionsAsync(
        int companyId, string? bcode)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();

        var types = await ReadOptionsAsync(connection, """
            SELECT ledger_id,ledger_name
              FROM acc_ledger
             WHERE company_id=@companyId AND is_active
               AND ledger_code LIKE 'EXP_%'
             ORDER BY ledger_name
            """, companyId, bcode);
        var vendors = await ReadOptionsAsync(connection, """
            SELECT vendor_id,vendor_name
              FROM tbl_vendor_master
             WHERE company_id=@companyId AND is_active
             ORDER BY vendor_name
            """, companyId, bcode);
        var modes = await ReadOptionsAsync(connection, """
            SELECT mode_id,mode_name
              FROM tbl_payment_mode
             WHERE company_id=@companyId AND is_active
               AND mode_type IN ('CASH','BANK','UPI','CHEQUE')
             ORDER BY display_order,mode_name
            """, companyId, bcode);
        var banks = await ReadOptionsAsync(connection, """
            SELECT account_id,bank_name || COALESCE(' - ' || NULLIF(account_no, ''), '')
              FROM acc_company_bank
             WHERE company_id=@companyId AND is_active
               AND (@bcode IS NULL OR bcode=@bcode)
             ORDER BY bank_name,account_no
            """, companyId, bcode);
        return (types, vendors, modes, banks);
    }

    public async Task<IReadOnlyList<(long Id,DateTime Date,string Type,decimal Amount,
        string? PaidFrom,string? Vendor,string? Narration,string Status)>> SearchAsync(
        int companyId, DateTime from, DateTime to, string? bcode)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT e.expense_id,e.expense_date,e.expense_type,e.amount,
                   CASE WHEN e.payment_mode_id IS NOT NULL
                        THEN COALESCE(pm.mode_name,b.bank_name) ELSE 'Unpaid' END,
                   v.vendor_name,e.narration,e.status
              FROM tbl_shop_expense e
              LEFT JOIN tbl_payment_mode pm
                ON pm.company_id=e.company_id AND pm.mode_id=e.payment_mode_id
              LEFT JOIN acc_company_bank b
                ON b.company_id=e.company_id AND b.account_id=e.bank_account_id
              LEFT JOIN tbl_vendor_master v
                ON v.company_id=e.company_id AND v.vendor_id=e.vendor_id
             WHERE e.company_id=@companyId
               AND e.expense_date BETWEEN @from AND @to
               AND (@bcode IS NULL OR e.bcode=@bcode)
             ORDER BY e.expense_date DESC,e.expense_id DESC
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.Add(new NpgsqlParameter("from", NpgsqlDbType.Date) { Value = from.Date });
        command.Parameters.Add(new NpgsqlParameter("to", NpgsqlDbType.Date) { Value = to.Date });
        command.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Text)
            { Value = (object?)bcode ?? DBNull.Value });
        var rows = new List<(long,DateTime,string,decimal,string?,string?,string?,string)>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add((
                reader.GetInt64(0), reader.GetDateTime(1), reader.GetString(2),
                reader.GetDecimal(3), reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.GetString(7)));
        }
        return rows;
    }

    public async Task<long> PostAsync(
        int companyId, int userId, DateTime date, string expenseType,
        decimal amount, int? paymentModeId, int? bankAccountId,
        int? vendorId, string? narration, string? receiptPath, string bcode)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var audit = new NpgsqlCommand(
            "SELECT set_config('app.user_id',@userId,true)", connection, transaction);
        audit.Parameters.AddWithValue("userId", userId.ToString());
        await audit.ExecuteNonQueryAsync();

        await using var command = new NpgsqlCommand("""
            CALL usp_shop_expense_post(
                p_expense_id=>@expenseId,p_company_id=>@companyId,p_user_id=>@userId,
                p_expense_date=>@expenseDate,p_expense_type=>@expenseType,p_amount=>@amount,
                p_payment_mode_id=>@paymentModeId,p_bank_account_id=>@bankAccountId,
                p_vendor_id=>@vendorId,p_narration=>@narration,p_receipt_path=>@receiptPath,
                p_bcode=>@bcode)
            """, connection, transaction);
        var expenseId = new NpgsqlParameter<long>("expenseId", NpgsqlDbType.Bigint)
            { Direction = System.Data.ParameterDirection.InputOutput, Value = 0L };
        command.Parameters.Add(expenseId);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("userId", userId);
        command.Parameters.Add(new NpgsqlParameter("expenseDate", NpgsqlDbType.Date) { Value = date.Date });
        command.Parameters.AddWithValue("expenseType", expenseType);
        command.Parameters.AddWithValue("amount", amount);
        command.Parameters.Add(new NpgsqlParameter("paymentModeId", NpgsqlDbType.Integer)
            { Value = (object?)paymentModeId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("bankAccountId", NpgsqlDbType.Integer)
            { Value = (object?)bankAccountId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("vendorId", NpgsqlDbType.Integer)
            { Value = (object?)vendorId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("narration", NpgsqlDbType.Text)
            { Value = (object?)narration ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("receiptPath", NpgsqlDbType.Text)
            { Value = (object?)receiptPath ?? DBNull.Value });
        command.Parameters.AddWithValue("bcode", bcode);
        await command.ExecuteNonQueryAsync();
        await transaction.CommitAsync();
        return Convert.ToInt64(expenseId.Value);
    }

    private static async Task<IReadOnlyList<(int Id,string Name)>> ReadOptionsAsync(
        NpgsqlConnection connection, string sql, int companyId, string? bcode)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Text)
            { Value = (object?)bcode ?? DBNull.Value });
        var rows = new List<(int,string)>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add((reader.GetInt32(0), reader.GetString(1)));
        }
        return rows;
    }
}
