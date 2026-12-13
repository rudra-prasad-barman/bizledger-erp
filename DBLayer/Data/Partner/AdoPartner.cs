namespace DBLayer.Data.Partner;

using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;
using System.Data;

public sealed class AdoPartner : IAdoPartner
{
    private readonly ConnectionFactory _factory;

    public AdoPartner(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<IReadOnlyList<PartnerRecord>> SearchAsync(int companyId, string? search)
    {
        const string sql = """
            SELECT partner_id, partner_code, partner_name, father_name, address, mobile_no, email,
                   photo_path, icard_no, icard_valid_till, linked_ledger_id, is_active
              FROM tbl_partner_master
             WHERE company_id = @companyId
               AND (@search IS NULL OR partner_code ILIKE @search OR partner_name ILIKE @search
                    OR COALESCE(mobile_no,'') ILIKE @search OR COALESCE(icard_no,'') ILIKE @search)
             ORDER BY partner_name
            """;
        var result = new List<PartnerRecord>();
        await using var c = _factory.CreateConnection();
        await c.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, c);
        cmd.Parameters.AddWithValue("companyId", companyId);
        cmd.Parameters.Add(new NpgsqlParameter("search", NpgsqlDbType.Text)
        {
            Value = string.IsNullOrWhiteSpace(search) ? DBNull.Value : $"%{search.Trim()}%"
        });
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            result.Add(ReadPartner(r));
        }
        return result;
    }

    public async Task<PartnerRecord?> GetAsync(int companyId, int partnerId)
    {
        await using var c = _factory.CreateConnection();
        await c.OpenAsync();
        await using var cmd = new NpgsqlCommand("""
            SELECT partner_id, partner_code, partner_name, father_name, address, mobile_no, email,
                   photo_path, icard_no, icard_valid_till, linked_ledger_id, is_active
              FROM tbl_partner_master
             WHERE company_id=@company AND partner_id=@id
            """, c);
        cmd.Parameters.AddWithValue("company", companyId);
        cmd.Parameters.AddWithValue("id", partnerId);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? ReadPartner(r) : null;
    }

    public async Task<IReadOnlyList<PartnerOptionRecord>> PartnerOptionsAsync(int companyId) =>
        await ReadOptionsAsync("""
            SELECT partner_id, partner_code, partner_name FROM tbl_partner_master
             WHERE company_id=@companyId AND is_active ORDER BY partner_name
            """, companyId);

    public async Task<IReadOnlyList<PartnerBankOptionRecord>> BankOptionsAsync(
        int companyId, string? bcode)
    {
        const string sql = """
            SELECT b.account_id, b.bank_name, b.linked_ledger_id
              FROM acc_company_bank b
              WHERE b.company_id=@companyId AND b.is_active
                AND (@bcode IS NULL OR b.bcode=@bcode)
             ORDER BY b.bank_name
            """;
        var result = new List<PartnerBankOptionRecord>();
        await using var c = _factory.CreateConnection();
        await c.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, c);
        cmd.Parameters.AddWithValue("companyId", companyId);
        cmd.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Text)
        {
            Value = (object?)bcode ?? DBNull.Value
        });
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) result.Add(new(r.GetInt32(0), r.GetString(1), r.GetInt32(2)));
        return result;
    }

    public async Task<IReadOnlyList<PartnerPaymentOptionRecord>> PaymentModeOptionsAsync(int companyId)
    {
        const string sql = """
            SELECT mode_id, mode_name, linked_ledger_id, mode_type
              FROM tbl_payment_mode
             WHERE company_id=@companyId AND is_active AND mode_type<> 'CREDIT'
             ORDER BY display_order, mode_name
            """;
        var result = new List<PartnerPaymentOptionRecord>();
        await using var c = _factory.CreateConnection();
        await c.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, c);
        cmd.Parameters.AddWithValue("companyId", companyId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) result.Add(new(r.GetInt32(0), r.GetString(1), r.GetInt32(2), r.GetString(3)));
        return result;
    }

    public async Task<IReadOnlyList<PartnerInvestmentRecord>> InvestmentsAsync(
        int companyId, DateTime? from, DateTime? to, int? partnerId, string? bcode)
    {
        const string sql = """
            SELECT i.investment_id,i.partner_id,p.partner_code,p.partner_name,i.investment_date,
                   i.amount,i.bank_account_id,b.bank_name,i.payment_mode_id,m.mode_name,
                   i.voucher_id,v.voucher_no,i.remarks
              FROM tbl_partner_investment i
              JOIN tbl_partner_master p ON p.company_id=i.company_id AND p.partner_id=i.partner_id
              LEFT JOIN acc_company_bank b ON b.company_id=i.company_id AND b.account_id=i.bank_account_id
              LEFT JOIN tbl_payment_mode m ON m.company_id=i.company_id AND m.mode_id=i.payment_mode_id
              LEFT JOIN tbl_voucher_master v ON v.company_id=i.company_id AND v.voucher_id=i.voucher_id
             WHERE i.company_id=@companyId
               AND (@from IS NULL OR i.investment_date>=@from)
               AND (@to IS NULL OR i.investment_date<=@to)
               AND (@partnerId IS NULL OR i.partner_id=@partnerId)
               AND (@bcode IS NULL OR i.bcode=@bcode)
             ORDER BY i.investment_date DESC,i.investment_id DESC
            """;
        var result = new List<PartnerInvestmentRecord>();
        await using var c = _factory.CreateConnection();
        await c.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, c);
        cmd.Parameters.AddWithValue("companyId", companyId);
        cmd.Parameters.Add(new NpgsqlParameter("from", NpgsqlDbType.Date)
        {
            Value = from.HasValue ? DateOnly.FromDateTime(from.Value) : DBNull.Value
        });
        cmd.Parameters.Add(new NpgsqlParameter("to", NpgsqlDbType.Date)
        {
            Value = to.HasValue ? DateOnly.FromDateTime(to.Value) : DBNull.Value
        });
        cmd.Parameters.Add(new NpgsqlParameter("partnerId", NpgsqlDbType.Integer)
        {
            Value = partnerId.HasValue ? partnerId.Value : DBNull.Value
        });
        cmd.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Text)
        {
            Value = (object?)bcode ?? DBNull.Value
        });
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            result.Add(new(r.GetInt64(0),r.GetInt32(1),r.GetString(2),r.GetString(3),
                r.GetDateTime(4),r.GetDecimal(5),r.IsDBNull(6)?null:r.GetInt32(6),
                r.IsDBNull(7)?null:r.GetString(7),r.IsDBNull(8)?null:r.GetInt32(8),
                r.IsDBNull(9)?null:r.GetString(9),r.IsDBNull(10)?null:r.GetInt64(10),
                r.IsDBNull(11)?null:r.GetString(11),r.IsDBNull(12)?null:r.GetString(12)));
        }
        return result;
    }

    public async Task<int> UpsertAsync(int companyId, int userId, PartnerRecord partner)
    {
        await using var c = _factory.CreateConnection();
        await c.OpenAsync();
        await using var t = await c.BeginTransactionAsync();
        try
        {
            await using var cmd = new NpgsqlCommand("""
                CALL usp_partner_upd(
                    p_partner_id=>@partnerId,p_company_id=>@companyId,p_user_id=>@userId,
                    p_partner_name=>@name,p_father_name=>@father,p_address=>@address,
                    p_mobile_no=>@mobile,p_email=>@email,p_photo_path=>@photo,
                    p_icard_no=>@icard,p_icard_valid_till=>@valid,p_is_active=>@active)
                """, c, t);
            var partnerId = new NpgsqlParameter<int>("partnerId", partner.PartnerId);
            partnerId.Direction = ParameterDirection.InputOutput;
            cmd.Parameters.Add(partnerId);
            cmd.Parameters.AddWithValue("companyId", companyId);
            cmd.Parameters.AddWithValue("userId", userId);
            cmd.Parameters.AddWithValue("name", partner.PartnerName);
            cmd.Parameters.AddWithValue("father", (object?)partner.FatherName ?? DBNull.Value);
            cmd.Parameters.AddWithValue("address", (object?)partner.Address ?? DBNull.Value);
            cmd.Parameters.AddWithValue("mobile", (object?)partner.MobileNo ?? DBNull.Value);
            cmd.Parameters.AddWithValue("email", (object?)partner.Email ?? DBNull.Value);
            cmd.Parameters.AddWithValue("photo", (object?)partner.PhotoPath ?? DBNull.Value);
            cmd.Parameters.AddWithValue("icard", (object?)partner.ICardNo ?? DBNull.Value);
            cmd.Parameters.AddWithValue("valid", partner.ICardValidTill.HasValue
                ? (object)DateOnly.FromDateTime(partner.ICardValidTill.Value) : DBNull.Value);
            cmd.Parameters.AddWithValue("active", partner.IsActive);
            await cmd.ExecuteNonQueryAsync();
            await t.CommitAsync();
            return Convert.ToInt32(partnerId.Value);
        }
        catch
        {
            await t.RollbackAsync();
            throw;
        }
    }

    public Task DeactivateAsync(int companyId, int userId, int partnerId) =>
        SetActiveAsync(companyId, userId, partnerId, false);

    private async Task SetActiveAsync(int companyId, int userId, int partnerId, bool active)
    {
        var partner = await GetAsync(companyId, partnerId);
        if (partner is null) throw new InvalidOperationException("Partner was not found.");
        await UpsertAsync(companyId,userId,partner with { IsActive=active });
    }

    public async Task<long> PostInvestmentAsync(
        int companyId,int userId,int partnerId,DateTime date,decimal amount,
        int? paymentModeId,int? bankAccountId,string? remarks,string bcode)
    {
        await using var c = _factory.CreateConnection();
        await c.OpenAsync();
        await using var t = await c.BeginTransactionAsync();
        try
        {
            await using var cmd = new NpgsqlCommand("""
                CALL usp_partner_investment_post(
                    p_investment_id=>@investmentId,p_company_id=>@companyId,p_user_id=>@userId,
                    p_partner_id=>@partnerId,p_investment_date=>@date,p_amount=>@amount,
                    p_payment_mode_id=>@mode,p_bank_account_id=>@bank,p_remarks=>@remarks,
                    p_bcode=>@bcode)
                """, c, t);
            var investmentId = new NpgsqlParameter<long>("investmentId", NpgsqlDbType.Bigint);
            investmentId.Direction=ParameterDirection.InputOutput;
            investmentId.TypedValue=0L;
            cmd.Parameters.Add(investmentId);
            cmd.Parameters.AddWithValue("companyId",companyId);
            cmd.Parameters.AddWithValue("userId",userId);
            cmd.Parameters.AddWithValue("partnerId",partnerId);
            cmd.Parameters.AddWithValue("bcode", bcode);
            cmd.Parameters.AddWithValue("date",DateOnly.FromDateTime(date));
            cmd.Parameters.AddWithValue("amount",amount);
            cmd.Parameters.Add(new NpgsqlParameter("mode", NpgsqlDbType.Integer)
            {
                Value = (object?)paymentModeId ?? DBNull.Value
            });
            cmd.Parameters.Add(new NpgsqlParameter("bank", NpgsqlDbType.Integer)
            {
                Value = (object?)bankAccountId ?? DBNull.Value
            });
            cmd.Parameters.Add(new NpgsqlParameter("remarks", NpgsqlDbType.Text)
            {
                Value = (object?)remarks ?? DBNull.Value
            });
            await cmd.ExecuteNonQueryAsync();
            await t.CommitAsync();
            return Convert.ToInt64(investmentId.Value);
        }
        catch
        {
            await t.RollbackAsync();
            throw;
        }
    }

    private static PartnerRecord ReadPartner(NpgsqlDataReader r) => new(
        r.GetInt32(0),r.GetString(1),r.GetString(2),
        r.IsDBNull(3)?null:r.GetString(3),r.IsDBNull(4)?null:r.GetString(4),
        r.IsDBNull(5)?null:r.GetString(5),r.IsDBNull(6)?null:r.GetString(6),
        r.IsDBNull(7)?null:r.GetString(7),r.IsDBNull(8)?null:r.GetString(8),
        r.IsDBNull(9)?null:r.GetFieldValue<DateTime>(9),
        r.GetInt32(10),r.GetBoolean(11));

    private async Task<IReadOnlyList<PartnerOptionRecord>> ReadOptionsAsync(string sql,int companyId)
    {
        var result=new List<PartnerOptionRecord>();
        await using var c=_factory.CreateConnection(); await c.OpenAsync();
        await using var cmd=new NpgsqlCommand(sql,c);
        cmd.Parameters.AddWithValue("companyId",companyId);
        await using var r=await cmd.ExecuteReaderAsync();
        while(await r.ReadAsync()) result.Add(new(r.GetInt32(0),r.GetString(1),r.GetString(2)));
        return result;
    }
}
