using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

public sealed class MasterRepository
{
    private readonly ConnectionFactory _factory;
    public MasterRepository(ConnectionFactory factory) { _factory=factory; }

    public async Task<IReadOnlyList<LedgerRecord>> LedgersAsync(int companyId)
    {
        await using var c=_factory.CreateConnection(); await c.OpenAsync();
        await using var cmd=new NpgsqlCommand("SELECT l.ledger_id,l.ledger_name,l.group_id,g.group_name,l.opening_balance,l.opening_balance_type,l.is_active,l.is_system FROM acc_ledger l JOIN acc_account_group g ON g.group_id=l.group_id WHERE l.company_id=@c ORDER BY l.ledger_name",c);
        cmd.Parameters.AddWithValue("c",companyId);
        var r=new List<LedgerRecord>(); await using var rd=await cmd.ExecuteReaderAsync();
        while(await rd.ReadAsync()) r.Add(new LedgerRecord(rd.GetInt32(0),rd.GetString(1),rd.GetInt32(2),rd.GetString(3),rd.GetDecimal(4),rd.GetString(5),rd.GetBoolean(6),rd.GetBoolean(7)));
        return r;
    }
    public async Task<IReadOnlyList<IdNameRecord>> LedgerOptionsAsync(int companyId)
    {
        await using var c=_factory.CreateConnection(); await c.OpenAsync();
        await using var cmd=new NpgsqlCommand("SELECT ledger_id,ledger_name FROM acc_ledger WHERE company_id=@c AND is_active ORDER BY ledger_name",c); cmd.Parameters.AddWithValue("c",companyId);
        var r=new List<IdNameRecord>(); await using var rd=await cmd.ExecuteReaderAsync();
        while(await rd.ReadAsync()) r.Add(new IdNameRecord(rd.GetInt32(0),rd.GetString(1)));
        return r;
    }
    public async Task<IReadOnlyList<IdNameRecord>> GroupsAsync(int companyId)
    {
        await using var c=_factory.CreateConnection(); await c.OpenAsync();
        await using var cmd=new NpgsqlCommand("SELECT group_id,group_name FROM acc_account_group WHERE company_id=@c ORDER BY group_name",c); cmd.Parameters.AddWithValue("c",companyId);
        var r=new List<IdNameRecord>(); await using var rd=await cmd.ExecuteReaderAsync();
        while(await rd.ReadAsync()) r.Add(new IdNameRecord(rd.GetInt32(0),rd.GetString(1)));
        return r;
    }
    public async Task<IReadOnlyList<CostCenterRecord>> CostCentersAsync(int companyId)
    {
        await using var c=_factory.CreateConnection(); await c.OpenAsync();
        await using var cmd=new NpgsqlCommand("SELECT cost_center_id,center_name,parent_cost_center_id,is_active FROM acc_cost_center WHERE company_id=@c ORDER BY center_name",c); cmd.Parameters.AddWithValue("c",companyId);
        var r=new List<CostCenterRecord>(); await using var rd=await cmd.ExecuteReaderAsync();
        while(await rd.ReadAsync()) r.Add(new CostCenterRecord(rd.GetInt32(0),rd.GetString(1),rd.IsDBNull(2)?null:rd.GetInt32(2),rd.GetBoolean(3)));
        return r;
    }
    public async Task<IReadOnlyList<TaxRateRecord>> TaxRatesAsync(int companyId)
    {
        await using var c=_factory.CreateConnection(); await c.OpenAsync();
        await using var cmd=new NpgsqlCommand("SELECT tax_rate_id,tax_type_label,gst_rate,cgst_rate,sgst_rate,igst_rate,is_active FROM acc_tax_rate_master WHERE company_id=@c ORDER BY gst_rate,tax_type_label",c); cmd.Parameters.AddWithValue("c",companyId);
        var r=new List<TaxRateRecord>(); await using var rd=await cmd.ExecuteReaderAsync();
        while(await rd.ReadAsync()) r.Add(new TaxRateRecord(rd.GetInt32(0),rd.GetString(1),rd.GetDecimal(2),rd.GetDecimal(3),rd.GetDecimal(4),rd.GetDecimal(5),rd.GetBoolean(6)));
        return r;
    }
    public async Task<IReadOnlyList<PaymentModeRecord>> PaymentModesAsync(int companyId)
    {
        await using var c=_factory.CreateConnection(); await c.OpenAsync();
        await using var cmd=new NpgsqlCommand("SELECT p.mode_id,p.mode_name,p.linked_ledger_id,l.ledger_name,p.is_active,p.display_order,p.mode_type FROM tbl_payment_mode p JOIN acc_ledger l ON l.ledger_id=p.linked_ledger_id WHERE p.company_id=@c ORDER BY p.display_order,p.mode_name",c); cmd.Parameters.AddWithValue("c",companyId);
        var r=new List<PaymentModeRecord>(); await using var rd=await cmd.ExecuteReaderAsync();
        while(await rd.ReadAsync()) r.Add(new PaymentModeRecord(rd.GetInt32(0),rd.GetString(1),rd.GetInt32(2),rd.GetString(3),rd.GetBoolean(4),rd.GetInt32(5),rd.IsDBNull(6)?null:rd.GetString(6)));
        return r;
    }
    public async Task<IReadOnlyList<BankRecord>> BanksAsync(int companyId)
    {
        await using var c=_factory.CreateConnection(); await c.OpenAsync();
        await using var cmd=new NpgsqlCommand("SELECT b.account_id,b.bank_name,b.branch_name,b.account_no,b.ifsc_code,b.upi_id,b.bank_account_type,b.linked_ledger_id,l.ledger_name,b.is_default,b.is_active FROM acc_company_bank b JOIN acc_ledger l ON l.ledger_id=b.linked_ledger_id WHERE b.company_id=@c ORDER BY b.bank_name",c); cmd.Parameters.AddWithValue("c",companyId);
        var r=new List<BankRecord>(); await using var rd=await cmd.ExecuteReaderAsync();
        while(await rd.ReadAsync()) r.Add(new BankRecord(rd.GetInt32(0),rd.GetString(1),rd.IsDBNull(2)?null:rd.GetString(2),rd.IsDBNull(3)?null:rd.GetString(3),rd.IsDBNull(4)?null:rd.GetString(4),rd.IsDBNull(5)?null:rd.GetString(5),rd.IsDBNull(6)?null:rd.GetString(6),rd.GetInt32(7),rd.GetString(8),rd.GetBoolean(9),rd.GetBoolean(10)));
        return r;
    }

    public async Task SaveLedgerAsync(int companyId,int userId,int? id,string name,int groupId,decimal opening,string type,bool active,
        string? alias,bool maintainBillByBill,string? mailingAddress,string? country,string? stateName,
        string? pincode,string? panNo,string? registrationType,string? gstinUin,
        string? bankAccountHolder,string? bankAccountNo,string? bankIfsc,string? bankName,
        string? bankBranch,string? phoneNo,string? email)
    {
        await using var c=_factory.CreateConnection(); await c.OpenAsync(); await using var t=await c.BeginTransactionAsync();
        await using var cmd=new NpgsqlCommand("CALL usp_ledger_upd(@id,@c,@u,@name,@g,@opening,@type,@active,NULL::text)",c,t);
        cmd.Parameters.AddWithValue("id",(object?)id??DBNull.Value); cmd.Parameters.AddWithValue("c",companyId); cmd.Parameters.AddWithValue("u",userId); cmd.Parameters.AddWithValue("name",name); cmd.Parameters.AddWithValue("g",groupId); cmd.Parameters.AddWithValue("opening",opening); cmd.Parameters.AddWithValue("type",type); cmd.Parameters.AddWithValue("active",active);
        await cmd.ExecuteNonQueryAsync();
        await using var detail=new NpgsqlCommand("""
            UPDATE acc_ledger
               SET alias=NULLIF(btrim(@alias),''),
                   maintain_bill_by_bill=@maintain,
                   mailing_address=NULLIF(btrim(@address),''),
                   country=NULLIF(btrim(@country),''),
                   state_name=NULLIF(btrim(@stateName),''),
                   pincode=NULLIF(btrim(@pincode),''),
                   pan_no=NULLIF(btrim(@panNo),''),
                   registration_type=CASE WHEN @registrationType='' THEN NULL ELSE @registrationType END,
                   gstin_uin=NULLIF(btrim(@gstinUin),''),
                   bank_account_holder=NULLIF(btrim(@bankHolder),''),
                   bank_account_no=NULLIF(btrim(@bankAccountNo),''),
                   bank_ifsc=NULLIF(btrim(@bankIfsc),''),
                   bank_name=NULLIF(btrim(@bankName),''),
                   bank_branch=NULLIF(btrim(@bankBranch),''),
                   phone_no=NULLIF(btrim(@phoneNo),''),
                   email=NULLIF(btrim(@email),'')
             WHERE company_id=@companyId AND ledger_name=@name
            """,c,t);
        detail.Parameters.AddWithValue("companyId",companyId); detail.Parameters.AddWithValue("name",name);
        detail.Parameters.AddWithValue("alias",(object?)alias??DBNull.Value);
        detail.Parameters.AddWithValue("maintain",maintainBillByBill);
        detail.Parameters.AddWithValue("address",(object?)mailingAddress??DBNull.Value);
        detail.Parameters.AddWithValue("country",(object?)country??DBNull.Value);
        detail.Parameters.AddWithValue("stateName",(object?)stateName??DBNull.Value);
        detail.Parameters.AddWithValue("pincode",(object?)pincode??DBNull.Value);
        detail.Parameters.AddWithValue("panNo",(object?)panNo??DBNull.Value);
        detail.Parameters.AddWithValue("registrationType",(object?)registrationType??string.Empty);
        detail.Parameters.AddWithValue("gstinUin",(object?)gstinUin??DBNull.Value);
        detail.Parameters.AddWithValue("bankHolder",(object?)bankAccountHolder??DBNull.Value);
        detail.Parameters.AddWithValue("bankAccountNo",(object?)bankAccountNo??DBNull.Value);
        detail.Parameters.AddWithValue("bankIfsc",(object?)bankIfsc??DBNull.Value);
        detail.Parameters.AddWithValue("bankName",(object?)bankName??DBNull.Value);
        detail.Parameters.AddWithValue("bankBranch",(object?)bankBranch??DBNull.Value);
        detail.Parameters.AddWithValue("phoneNo",(object?)phoneNo??DBNull.Value);
        detail.Parameters.AddWithValue("email",(object?)email??DBNull.Value);
        await detail.ExecuteNonQueryAsync();
        await t.CommitAsync();
    }
    public async Task SaveCostCenterAsync(int companyId,int userId,int? id,string name,int? parent,bool active)
    {
        await using var c=_factory.CreateConnection(); await c.OpenAsync(); await using var t=await c.BeginTransactionAsync();
        await using var cmd=new NpgsqlCommand("CALL usp_cost_center_upd(@id,@c,@u,@name,@parent,@active)",c,t);
        cmd.Parameters.AddWithValue("id",(object?)id??DBNull.Value); cmd.Parameters.AddWithValue("c",companyId); cmd.Parameters.AddWithValue("u",userId); cmd.Parameters.AddWithValue("name",name); cmd.Parameters.AddWithValue("parent",(object?)parent??DBNull.Value); cmd.Parameters.AddWithValue("active",active);
        await cmd.ExecuteNonQueryAsync(); await t.CommitAsync();
    }
    public async Task SavePaymentModeAsync(int companyId,int userId,int? id,string name,string modeType,int ledgerId,int displayOrder,bool active)
    {
        await using var c=_factory.CreateConnection(); await c.OpenAsync(); await using var t=await c.BeginTransactionAsync();
        await using var cmd=new NpgsqlCommand("CALL usp_payment_mode_upd(@id,@c,@u,@name,@ledger,@order,@active,@modeType)",c,t);
        cmd.Parameters.Add(new NpgsqlParameter("id",NpgsqlTypes.NpgsqlDbType.Integer){Value=(object?)id??DBNull.Value}); cmd.Parameters.AddWithValue("c",companyId); cmd.Parameters.AddWithValue("u",userId); cmd.Parameters.AddWithValue("name",name??string.Empty); cmd.Parameters.AddWithValue("ledger",ledgerId); cmd.Parameters.AddWithValue("order",displayOrder); cmd.Parameters.AddWithValue("active",active); cmd.Parameters.AddWithValue("modeType",modeType??string.Empty);
        await cmd.ExecuteNonQueryAsync(); await t.CommitAsync();
    }
    public async Task SaveTaxAsync(int companyId,int userId,int? id,string label,decimal gst,decimal cgst,decimal sgst,decimal igst,bool active)
    {
        await using var c=_factory.CreateConnection(); await c.OpenAsync(); await using var t=await c.BeginTransactionAsync();
        await using var cmd=new NpgsqlCommand("CALL usp_tax_rate_upd(@id,@c,@u,@label,@gst,@cgst,@sgst,@igst,@active)",c,t);
        cmd.Parameters.AddWithValue("id",(object?)id??DBNull.Value); cmd.Parameters.AddWithValue("c",companyId); cmd.Parameters.AddWithValue("u",userId); cmd.Parameters.AddWithValue("label",label); cmd.Parameters.AddWithValue("gst",gst); cmd.Parameters.AddWithValue("cgst",cgst); cmd.Parameters.AddWithValue("sgst",sgst); cmd.Parameters.AddWithValue("igst",igst); cmd.Parameters.AddWithValue("active",active);
        await cmd.ExecuteNonQueryAsync(); await t.CommitAsync();
    }
    public async Task SaveBankAsync(int companyId,int userId,int? id,string bank,string? branch,string? account,string? ifsc,string? upi,string? type,int ledger,bool defaulted,bool active)
    {
        await using var c=_factory.CreateConnection(); await c.OpenAsync(); await using var t=await c.BeginTransactionAsync();
        await using var cmd=new NpgsqlCommand("CALL usp_bank_upd(@id,@c,@u,@bank,@branch,@account,@ifsc,@upi,@type,@ledger,@defaulted,@active,NULL::text)",c,t);
        cmd.Parameters.AddWithValue("id",(object?)id??DBNull.Value); cmd.Parameters.AddWithValue("c",companyId); cmd.Parameters.AddWithValue("u",userId); cmd.Parameters.AddWithValue("bank",bank); cmd.Parameters.AddWithValue("branch",(object?)branch??DBNull.Value); cmd.Parameters.AddWithValue("account",(object?)account??DBNull.Value); cmd.Parameters.AddWithValue("ifsc",(object?)ifsc??DBNull.Value); cmd.Parameters.AddWithValue("upi",(object?)upi??DBNull.Value); cmd.Parameters.AddWithValue("type",(object?)type??DBNull.Value); cmd.Parameters.AddWithValue("ledger",ledger); cmd.Parameters.AddWithValue("defaulted",defaulted); cmd.Parameters.AddWithValue("active",active);
        await cmd.ExecuteNonQueryAsync(); await t.CommitAsync();
    }
}
