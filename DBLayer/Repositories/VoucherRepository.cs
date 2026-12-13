using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

public sealed class VoucherRepository
{
    private readonly ConnectionFactory _factory;

    public VoucherRepository(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<VoucherOptions> GetOptionsAsync(
        int companyId, string voucherType, string? bcode)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();

        var parties = new List<VoucherParty>();
        if (voucherType is "RECEIPT" or "PAYMENT")
        {
            var partySql = voucherType == "RECEIPT"
                ? "SELECT customer_id,customer_name FROM tbl_customer_master WHERE company_id=@companyId AND is_active ORDER BY customer_name"
                : "SELECT vendor_id,vendor_name FROM tbl_vendor_master WHERE company_id=@companyId AND is_active ORDER BY vendor_name";
            await using var partyCommand = new NpgsqlCommand(partySql, connection);
            partyCommand.Parameters.AddWithValue("companyId", companyId);
            await using var reader = await partyCommand.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                parties.Add(new VoucherParty(reader.GetInt32(0), reader.GetString(1)));
            }
        }

        var ledgers = new List<VoucherLedger>();
        await using (var command = new NpgsqlCommand("""
            SELECT ledger_id,ledger_name FROM acc_ledger
             WHERE company_id=@companyId AND is_active AND NOT is_system
             ORDER BY ledger_name
            """, connection))
        {
            command.Parameters.AddWithValue("companyId", companyId);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                ledgers.Add(new VoucherLedger(reader.GetInt32(0), reader.GetString(1)));
            }
        }

        var transferLedgers = new List<VoucherLedger>();
        await using (var command = new NpgsqlCommand("""
            SELECT l.ledger_id,l.ledger_name
              FROM acc_ledger l
              JOIN acc_account_group g ON g.group_id=l.group_id
             WHERE l.company_id=@companyId AND l.is_active
               AND g.group_name IN ('Cash-in-Hand','Bank Accounts')
             ORDER BY g.group_name,l.ledger_name
            """, connection))
        {
            command.Parameters.AddWithValue("companyId", companyId);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                transferLedgers.Add(new VoucherLedger(reader.GetInt32(0), reader.GetString(1)));
            }
        }

        var paymentModes = new List<VoucherPaymentMode>();
        await using (var command = new NpgsqlCommand("""
            SELECT mode_id,mode_name FROM tbl_payment_mode
             WHERE company_id=@companyId AND is_active
             ORDER BY display_order,mode_name
            """, connection))
        {
            command.Parameters.AddWithValue("companyId", companyId);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                paymentModes.Add(new VoucherPaymentMode(reader.GetInt32(0), reader.GetString(1)));
            }
        }

        var banks = new List<VoucherBank>();
        await using (var command = new NpgsqlCommand("""
            SELECT account_id,bank_name,account_no,is_default
              FROM acc_company_bank
             WHERE company_id=@companyId AND is_active
               AND (@bcode IS NULL OR bcode=@bcode)
             ORDER BY is_default DESC,bank_name,account_id
            """, connection))
        {
            command.Parameters.AddWithValue("companyId", companyId);
            AddBranchCodeParameter(command, bcode);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var name = reader.GetString(1);
                if (!reader.IsDBNull(2) && !string.IsNullOrWhiteSpace(reader.GetString(2)))
                {
                    name += " - " + reader.GetString(2);
                }

                banks.Add(new VoucherBank(reader.GetInt32(0), name, reader.GetBoolean(3)));
            }
        }

        return new VoucherOptions(parties, ledgers, transferLedgers, paymentModes, banks);
    }

    public async Task<IReadOnlyList<VoucherLedger>> GetQuickLedgersAsync(
        int companyId, string voucherType)
    {
        var nature = voucherType switch
        {
            "PAYMENT" => "EXPENSE",
            "RECEIPT" => "INCOME",
            _ => throw new ArgumentException("Choose Quick Expense or Quick Income.", nameof(voucherType))
        };
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT l.ledger_id,l.ledger_name
              FROM acc_ledger l
              JOIN acc_account_group g ON g.group_id=l.group_id
             WHERE l.company_id=@companyId AND l.is_active AND g.nature=@nature
             ORDER BY g.group_name,l.ledger_name
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("nature", nature);
        var ledgers = new List<VoucherLedger>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            ledgers.Add(new VoucherLedger(reader.GetInt32(0), reader.GetString(1)));
        }
        return ledgers;
    }

    public async Task<(IReadOnlyList<VoucherRow> Rows, int Total, int Filtered)> SearchAsync(
        int companyId, string voucherType, string? search, int start, int length, string? bcode)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();

        await using var totalCommand = new NpgsqlCommand("""
            SELECT count(*) FROM tbl_voucher_master
             WHERE company_id=@companyId AND voucher_type=@voucherType
               AND (@bcode IS NULL OR bcode=@bcode)
            """, connection);
        totalCommand.Parameters.AddWithValue("companyId", companyId);
        totalCommand.Parameters.AddWithValue("voucherType", voucherType);
        AddBranchCodeParameter(totalCommand, bcode);
        var total = Convert.ToInt32(await totalCommand.ExecuteScalarAsync());

        var filter = "m.company_id=@companyId AND m.voucher_type=@voucherType AND (@bcode IS NULL OR m.bcode=@bcode)";
        if (!string.IsNullOrWhiteSpace(search))
        {
            filter += " AND (m.voucher_no ILIKE @search OR COALESCE(c.customer_name,v.vendor_name,'') ILIKE @search)";
        }

        await using var filteredCommand = new NpgsqlCommand($"""
            SELECT count(*)
              FROM tbl_voucher_master m
              LEFT JOIN tbl_customer_master c ON c.customer_id=m.customer_id
              LEFT JOIN tbl_vendor_master v ON v.vendor_id=m.vendor_id
             WHERE {filter}
            """, connection);
        AddSearchParameters(filteredCommand, companyId, voucherType, search, bcode);
        var filtered = Convert.ToInt32(await filteredCommand.ExecuteScalarAsync());

        await using var command = new NpgsqlCommand($"""
            SELECT m.voucher_id,m.voucher_no,m.voucher_date,
                   COALESCE(c.customer_name,v.vendor_name,
                       CASE WHEN m.voucher_type='CONTRA' THEN 'Cash/Bank transfer'
                            WHEN m.voucher_type='JOURNAL' THEN 'Journal entry' END,''),
                   m.voucher_status,m.transaction_amount
              FROM tbl_voucher_master m
              LEFT JOIN tbl_customer_master c ON c.customer_id=m.customer_id
              LEFT JOIN tbl_vendor_master v ON v.vendor_id=m.vendor_id
             WHERE {filter}
             ORDER BY m.voucher_date DESC,m.voucher_id DESC
             OFFSET @start LIMIT @length
            """, connection);
        AddSearchParameters(command, companyId, voucherType, search, bcode);
        command.Parameters.AddWithValue("start", Math.Max(0, start));
        command.Parameters.AddWithValue("length", length > 0 ? Math.Min(length, 100) : 10);

        var rows = new List<VoucherRow>();
        await using var result = await command.ExecuteReaderAsync();
        while (await result.ReadAsync())
        {
            rows.Add(new VoucherRow(
                result.GetInt64(0), result.GetString(1), result.GetDateTime(2),
                result.GetString(3), result.GetString(4), result.GetDecimal(5)));
        }

        return (rows, total, filtered);
    }

    public Task<bool> IsActivePaymentModeAsync(int companyId, int id) =>
        IsActiveCompanyOptionAsync("""
            SELECT EXISTS (
                SELECT 1 FROM tbl_payment_mode
                 WHERE company_id=@companyId AND mode_id=@id AND is_active)
            """, companyId, id);

    public Task<bool> IsActiveBankAsync(int companyId, int id) =>
        IsActiveCompanyOptionAsync("""
            SELECT EXISTS (
                SELECT 1 FROM acc_company_bank
                 WHERE company_id=@companyId AND account_id=@id AND is_active)
            """, companyId, id);

    public async Task CancelAsync(
        int companyId, int userId, long voucherId, string expectedVoucherType, string? reason,
        string? bcode)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await using (var auditCommand = new NpgsqlCommand(
                "SELECT set_config('app.user_id', @userId, true)", connection, transaction))
            {
                auditCommand.Parameters.AddWithValue("userId", userId.ToString());
                await auditCommand.ExecuteNonQueryAsync();
            }

            await using (var validationCommand = new NpgsqlCommand("""
                SELECT voucher_type
                  FROM tbl_voucher_master
                 WHERE company_id=@companyId AND voucher_id=@voucherId
                   AND (@bcode IS NULL OR bcode=@bcode)
                 FOR UPDATE
                """, connection, transaction))
            {
                validationCommand.Parameters.AddWithValue("companyId", companyId);
                validationCommand.Parameters.AddWithValue("voucherId", voucherId);
                AddBranchCodeParameter(validationCommand, bcode);
                var existingType = await validationCommand.ExecuteScalarAsync() as string;
                if (existingType is null)
                {
                    throw new ArgumentException("Voucher not found.");
                }

                if (!string.Equals(existingType, expectedVoucherType, StringComparison.Ordinal))
                {
                    throw new ArgumentException("Voucher type does not match the selected history.");
                }
            }

            await using var command = new NpgsqlCommand("""
                CALL usp_voucher_cancel(
                    p_company_id => @companyId,
                    p_user_id => @userId,
                    p_voucher_id => @voucherId,
                    p_reason => @reason,
                    p_bcode => @bcode)
                """, connection, transaction);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("userId", userId);
            command.Parameters.AddWithValue("voucherId", voucherId);
            AddBranchCodeParameter(command, bcode);
            command.Parameters.Add(new NpgsqlParameter("reason", NpgsqlDbType.Text)
            {
                Value = (object?)reason ?? DBNull.Value
            });
            await command.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public Task<long> PostSettlementAsync(
        int companyId, int userId, string voucherType, DateTime date, int partyId, decimal amount,
        int? bankAccountId, int? paymentModeId, string? reference, string? narration,
        string paymentSplitsJson, string? bcode)
    {
        var procedureName = voucherType == "RECEIPT" ? "usp_receipt_post" : "usp_payment_post";
        return ExecutePostAsync(companyId, userId, bcode, $$"""
            CALL {{procedureName}}(
                p_voucher_id => @voucherId,
                p_company_id => @companyId,
                p_user_id => @userId,
                p_voucher_date => @voucherDate,
                p_party_id => @partyId,
                p_amount => @amount,
                p_bank_account_id => @bankAccountId,
                p_payment_mode_id => @paymentModeId,
                p_reference => @reference,
                p_narration => @narration,
                p_payment_splits => @paymentSplits,
                p_bcode => @bcode)
            """, command =>
        {
            command.Parameters.AddWithValue("voucherType", voucherType);
            command.Parameters.Add(new NpgsqlParameter("voucherDate", NpgsqlDbType.Date) { Value = date.Date });
            command.Parameters.AddWithValue("partyId", partyId);
            command.Parameters.AddWithValue("amount", amount);
            command.Parameters.Add(new NpgsqlParameter("bankAccountId", NpgsqlDbType.Integer)
            {
                Value = (object?)bankAccountId ?? DBNull.Value
            });
            command.Parameters.Add(new NpgsqlParameter("paymentModeId", NpgsqlDbType.Integer)
            {
                Value = (object?)paymentModeId ?? DBNull.Value
            });
            command.Parameters.AddWithValue("reference", (object?)reference ?? DBNull.Value);
            command.Parameters.AddWithValue("narration", (object?)narration ?? DBNull.Value);
            command.Parameters.Add(new NpgsqlParameter("paymentSplits", NpgsqlDbType.Jsonb)
            {
                Value = paymentSplitsJson
            });
        });
    }

    public Task<long> PostQuickVoucherAsync(
        int companyId, int userId, QuickVoucherRecord draft, string? bcode)
    {
        return ExecutePostAsync(companyId, userId, bcode, """
            CALL usp_quick_voucher_post(
                p_voucher_id=>@voucherId,p_company_id=>@companyId,p_user_id=>@userId,
                p_voucher_type=>@voucherType,p_voucher_date=>@voucherDate,
                p_ledger_id=>@ledgerId,p_amount=>@amount,
                p_payment_mode_id=>@paymentModeId,p_bank_account_id=>@bankAccountId,
                p_reference=>@reference,p_narration=>@narration,p_bcode=>@bcode)
            """, command =>
        {
            command.Parameters.AddWithValue("voucherType", draft.VoucherType);
            command.Parameters.Add(new NpgsqlParameter("voucherDate", NpgsqlDbType.Date)
            {
                Value = draft.Date.Date
            });
            command.Parameters.AddWithValue("ledgerId", draft.LedgerId);
            command.Parameters.AddWithValue("amount", draft.Amount);
            command.Parameters.AddWithValue("paymentModeId", draft.PaymentModeId);
            command.Parameters.Add(new NpgsqlParameter("bankAccountId", NpgsqlDbType.Integer)
            {
                Value = (object?)draft.BankAccountId ?? DBNull.Value
            });
            command.Parameters.AddWithValue("reference", (object?)draft.Reference ?? DBNull.Value);
            command.Parameters.AddWithValue("narration", (object?)draft.Narration ?? DBNull.Value);
        });
    }

    public Task<long> PostJournalAsync(
        int companyId, int userId, DateTime date, string linesJson, string? narration, string? bcode)
    {
        return ExecutePostAsync(companyId, userId, bcode, """
            CALL usp_journal_post(
                p_voucher_id => @voucherId,
                p_company_id => @companyId,
                p_user_id => @userId,
                p_voucher_date => @voucherDate,
                p_lines => @lines,
                p_narration => @narration,
                p_bcode => @bcode)
            """, command =>
        {
            command.Parameters.Add(new NpgsqlParameter("voucherDate", NpgsqlDbType.Date) { Value = date.Date });
            command.Parameters.Add(new NpgsqlParameter("lines", NpgsqlDbType.Jsonb) { Value = linesJson });
            command.Parameters.AddWithValue("narration", (object?)narration ?? DBNull.Value);
        });
    }

    public Task<long> PostContraAsync(
        int companyId, int userId, DateTime date, int fromLedgerId, int toLedgerId,
        decimal amount, string? narration, string? bcode)
    {
        return ExecutePostAsync(companyId, userId, bcode, """
            CALL usp_contra_post(
                p_voucher_id => @voucherId,
                p_company_id => @companyId,
                p_user_id => @userId,
                p_voucher_date => @voucherDate,
                p_from_ledger_id => @fromLedgerId,
                p_to_ledger_id => @toLedgerId,
                p_amount => @amount,
                p_narration => @narration,
                p_bcode => @bcode)
            """, command =>
        {
            command.Parameters.Add(new NpgsqlParameter("voucherDate", NpgsqlDbType.Date) { Value = date.Date });
            command.Parameters.AddWithValue("fromLedgerId", fromLedgerId);
            command.Parameters.AddWithValue("toLedgerId", toLedgerId);
            command.Parameters.AddWithValue("amount", amount);
            command.Parameters.AddWithValue("narration", (object?)narration ?? DBNull.Value);
        });
    }

    private async Task<long> ExecutePostAsync(
        int companyId, int userId, string? bcode, string sql, Action<NpgsqlCommand> configure)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await using (var auditCommand = new NpgsqlCommand(
                "SELECT set_config('app.user_id', @userId, true)", connection, transaction))
            {
                auditCommand.Parameters.AddWithValue("userId", userId.ToString());
                await auditCommand.ExecuteNonQueryAsync();
            }

            await using var command = new NpgsqlCommand(sql, connection, transaction);
            command.Parameters.Add(new NpgsqlParameter("voucherId", NpgsqlDbType.Bigint) { Value = 0L });
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("userId", userId);
            AddBranchCodeParameter(command, bcode);
            configure(command);

            long voucherId;
            await using (var reader = await command.ExecuteReaderAsync())
            {
                if (!await reader.ReadAsync())
                {
                    throw new InvalidOperationException("The voucher procedure returned no voucher ID.");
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

    private async Task<bool> IsActiveCompanyOptionAsync(string sql, int companyId, int id)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("id", id);
        return (bool)(await command.ExecuteScalarAsync() ?? false);
    }

    private static void AddSearchParameters(
        NpgsqlCommand command, int companyId, string voucherType, string? search, string? bcode)
    {
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("voucherType", voucherType);
        AddBranchCodeParameter(command, bcode);
        if (!string.IsNullOrWhiteSpace(search))
        {
            command.Parameters.AddWithValue("search", $"%{search.Trim()}%");
        }
    }

    private static void AddBranchCodeParameter(NpgsqlCommand command, string? bcode)
    {
        command.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Varchar)
        {
            Value = (object?)bcode ?? DBNull.Value
        });
    }
}
