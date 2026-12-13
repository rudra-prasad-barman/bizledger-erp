using System.Data;
using System.Text.Json;
using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

public sealed class UdharRepository
{
    private readonly ConnectionFactory _factory;

    public UdharRepository(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<IReadOnlyList<UdharPartyRecord>> GetPendingPartiesAsync(
        int companyId, string settlementType)
    {
        var sql = settlementType switch
        {
            "RECEIPT" => """
                SELECT m.customer_id,m.customer_name,SUM(v.balance_due)
                  FROM tbl_customer_master m
                  JOIN tbl_voucher_master v
                    ON v.company_id=m.company_id AND v.customer_id=m.customer_id
                 WHERE m.company_id=@companyId AND m.is_active
                   AND v.voucher_type='SALE' AND v.voucher_status='POSTED'
                   AND v.balance_due>0
                 GROUP BY m.customer_id,m.customer_name
                 ORDER BY m.customer_name
                """,
            "PAYMENT" => """
                SELECT m.vendor_id,m.vendor_name,SUM(v.balance_due)
                  FROM tbl_vendor_master m
                  JOIN tbl_voucher_master v
                    ON v.company_id=m.company_id AND v.vendor_id=m.vendor_id
                 WHERE m.company_id=@companyId AND m.is_active
                   AND v.voucher_type='PURCHASE' AND v.voucher_status='POSTED'
                   AND v.balance_due>0
                 GROUP BY m.vendor_id,m.vendor_name
                 ORDER BY m.vendor_name
                """,
            _ => throw new ArgumentException("Choose a valid Udhar settlement type.", nameof(settlementType))
        };

        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        var parties = new List<UdharPartyRecord>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            parties.Add(new UdharPartyRecord(reader.GetInt32(0), reader.GetString(1), reader.GetDecimal(2)));
        }

        return parties;
    }

    public async Task<IReadOnlyList<UdharBillRecord>> GetPendingBillsAsync(
        int companyId, string settlementType, int partyId)
    {
        var (billType, partyColumn) = settlementType switch
        {
            "RECEIPT" => ("SALE", "customer_id"),
            "PAYMENT" => ("PURCHASE", "vendor_id"),
            _ => throw new ArgumentException("Choose a valid Udhar settlement type.", nameof(settlementType))
        };
        var sql = $"""
            SELECT voucher_id,voucher_no,voucher_date,transaction_amount,paid_amount,balance_due
              FROM tbl_voucher_master
             WHERE company_id=@companyId AND {partyColumn}=@partyId
               AND voucher_type=@billType AND voucher_status='POSTED' AND balance_due>0
             ORDER BY voucher_date,voucher_id
            """;

        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("partyId", partyId);
        command.Parameters.AddWithValue("billType", billType);
        var bills = new List<UdharBillRecord>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            bills.Add(new UdharBillRecord(
                reader.GetInt64(0), reader.GetString(1), reader.GetDateTime(2),
                reader.GetDecimal(3), reader.GetDecimal(4), reader.GetDecimal(5)));
        }

        return bills;
    }

    public Task<bool> IsActivePaymentModeAsync(int companyId, int paymentModeId) =>
        IsActiveOptionAsync("""
            SELECT EXISTS (
                SELECT 1 FROM tbl_payment_mode
                 WHERE company_id=@companyId AND mode_id=@id AND is_active)
            """, companyId, paymentModeId);

    public Task<bool> IsActiveBankAsync(int companyId, int bankAccountId) =>
        IsActiveOptionAsync("""
            SELECT EXISTS (
                SELECT 1 FROM acc_company_bank
                 WHERE company_id=@companyId AND account_id=@id AND is_active)
            """, companyId, bankAccountId);

    public async Task<long> PostSettlementAsync(
        int companyId, int userId, UdharSettlementRecord draft)
    {
        var allocations = JsonSerializer.Serialize(draft.Allocations.Select(item => new
        {
            bill_voucher_id = item.BillVoucherId,
            amount = item.Amount
        }));
        var splits = JsonSerializer.Serialize(draft.PaymentSplits.Select(item => new
        {
            payment_mode_id = item.PaymentModeId,
            bank_account_id = item.BankAccountId,
            amount = item.Amount,
            reference_no = string.IsNullOrWhiteSpace(item.ReferenceNo) ? null : item.ReferenceNo.Trim()
        }));

        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await using var command = new NpgsqlCommand("""
                CALL usp_udhar_settlement_post(
                    p_voucher_id=>@voucherId,p_company_id=>@companyId,p_user_id=>@userId,
                    p_settlement_type=>@settlementType,p_voucher_date=>@voucherDate,
                    p_party_id=>@partyId,p_allocations=>@allocations,
                    p_payment_splits=>@paymentSplits,p_narration=>@narration,p_bcode=>NULL::text)
                """, connection, transaction);
            var voucherId = new NpgsqlParameter<long>("voucherId", 0L)
            {
                Direction = ParameterDirection.InputOutput
            };
            command.Parameters.Add(voucherId);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("userId", userId);
            command.Parameters.AddWithValue("settlementType", draft.SettlementType);
            command.Parameters.Add(new NpgsqlParameter("voucherDate", NpgsqlDbType.Date)
            {
                Value = draft.Date.Date
            });
            command.Parameters.AddWithValue("partyId", draft.PartyId);
            command.Parameters.Add(new NpgsqlParameter("allocations", NpgsqlDbType.Jsonb)
            {
                Value = allocations
            });
            command.Parameters.Add(new NpgsqlParameter("paymentSplits", NpgsqlDbType.Jsonb)
            {
                Value = splits
            });
            command.Parameters.AddWithValue("narration", (object?)draft.Narration ?? DBNull.Value);
            await command.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
            return Convert.ToInt64(voucherId.Value);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private async Task<bool> IsActiveOptionAsync(string sql, int companyId, int id)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("id", id);
        return (bool)(await command.ExecuteScalarAsync() ?? false);
    }
}
