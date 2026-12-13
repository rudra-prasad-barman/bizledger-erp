using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;

namespace DBLayer.Repositories;

public sealed class PartyRepository
{
    private readonly ConnectionFactory _factory;

    public PartyRepository(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<(IReadOnlyList<PartyEntity> Items, int Total, int Filtered)> SearchAsync(
        int companyId, string partyType, string? search, int start, int length)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        if (partyType == "CUSTOMER")
        {
            return await SearchCustomerAsync(connection, companyId, search, start, length);
        }
        return await SearchVendorAsync(connection, companyId, search, start, length);
    }

    public async Task<int> CreateAsync(int companyId, int userId, string partyType, string name, string? code)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await SetAuditUserAsync(connection, transaction, userId);
        await using var command = new NpgsqlCommand(
            "CALL usp_party_ins(@partyId,@companyId,@userId,@partyType,@name,@code,NULL::text)",
            connection, transaction);
        var idParameter = new NpgsqlParameter<int>("partyId", 0)
        {
            Direction = System.Data.ParameterDirection.InputOutput
        };
        command.Parameters.Add(idParameter);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("userId", userId);
        command.Parameters.AddWithValue("partyType", partyType);
        command.Parameters.AddWithValue("name", name);
        command.Parameters.AddWithValue("code", (object?)code ?? DBNull.Value);
        int partyId;
        await using (var reader = await command.ExecuteReaderAsync())
        {
            if (!await reader.ReadAsync())
            {
                throw new InvalidOperationException("Party creation returned no ID.");
            }

            partyId = reader.GetInt32(0);
        }
        await transaction.CommitAsync();
        return partyId;
    }

    public async Task<int> CreateAsync(int companyId, int userId, PartyEntity party)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await SetAuditUserAsync(connection, transaction, userId);
        await using var command = new NpgsqlCommand(
            "CALL usp_party_ins(@partyId,@companyId,@userId,@partyType,@name,@code,NULL::text)",
            connection, transaction);
        var idParameter = new NpgsqlParameter<int>("partyId", 0)
        {
            Direction = System.Data.ParameterDirection.InputOutput
        };
        command.Parameters.Add(idParameter);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("userId", userId);
        command.Parameters.AddWithValue("partyType", party.PartyType);
        command.Parameters.AddWithValue("name", party.Name);
        command.Parameters.AddWithValue("code", (object?)party.Code ?? DBNull.Value);
        int partyId;
        await using (var reader = await command.ExecuteReaderAsync())
        {
            if (!await reader.ReadAsync())
            {
                throw new InvalidOperationException("Party creation returned no ID.");
            }

            partyId = reader.GetInt32(0);
        }

        await UpdatePartyWithinTransactionAsync(
            connection, transaction, companyId, userId, party with { PartyId = partyId });
        await transaction.CommitAsync();
        return partyId;
    }

    public async Task UpdateAsync(
        int companyId, int userId, PartyEntity party,
        decimal creditLimit, int creditDays)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await SetAuditUserAsync(connection, transaction, userId);
        await UpdatePartyWithinTransactionAsync(connection, transaction, companyId, userId, party);
        await transaction.CommitAsync();
    }

    private static async Task UpdatePartyWithinTransactionAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, int companyId,
        int userId, PartyEntity party)
    {
        var details = System.Text.Json.JsonSerializer.Serialize(new
        {
            proprietorName = party.ProprietorName,
            billingAddress = party.BillingAddress,
            shippingAddress = party.ShippingAddress,
            address = party.Address,
            city = party.City,
            pinCode = party.PinCode,
            stateName = party.StateName,
            stateCode = party.StateCode,
            stateId = party.StateId,
            districtId = party.DistrictId,
            gstin = party.Gstin,
            pan = party.Pan,
            mobile = party.Mobile,
            email = party.Email,
            creditLimit = party.CreditLimit,
            creditDays = party.CreditDays,
            bankName = party.BankName,
            accountNo = party.AccountNo,
            ifsc = party.Ifsc,
            upi = party.Upi
        });
        await using var command = new NpgsqlCommand(
            "CALL usp_party_upd(@companyId,@userId,@partyType,@partyId,@name,@code,@active,@details::jsonb)",
            connection, transaction);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("userId", userId);
        command.Parameters.AddWithValue("partyType", party.PartyType);
        command.Parameters.AddWithValue("partyId", party.PartyId);
        command.Parameters.AddWithValue("name", party.Name);
        command.Parameters.AddWithValue("code", (object?)party.Code ?? DBNull.Value);
        command.Parameters.AddWithValue("active", party.IsActive);
        command.Parameters.AddWithValue("details", details);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<PartyEntity?> GetAsync(int companyId, string partyType, int partyId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        if (partyType == "CUSTOMER")
        {
            await using var command = new NpgsqlCommand("""
                SELECT m.customer_id,m.customer_name,m.customer_code,m.is_active,m.linked_ledger_id,
                       NULL::text,d.billing_address,d.shipping_address,d.city,d.pin_code,
                       d.state_name,d.state_code,d.gstin_uin,d.pan_no,d.mobile_no,d.email,
                       d.credit_limit,d.credit_days,d.state_id,d.district_id,dm.district_name
                FROM tbl_customer_master m
                LEFT JOIN tbl_customer_details d ON d.company_id=m.company_id AND d.customer_id=m.customer_id
                LEFT JOIN tbl_district_master dm ON dm.district_id=d.district_id
                WHERE m.company_id=@companyId AND m.customer_id=@partyId
                  AND m.party_category='CUSTOMER'
                """, connection);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("partyId", partyId);
            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) return null;
            return MapCustomer(reader);
        }
        await using var vendorCommand = new NpgsqlCommand("""
            SELECT m.vendor_id,m.vendor_name,m.vendor_code,m.is_active,m.linked_ledger_id,
                   NULL::text,d.address,d.city,d.pin_code,d.state_name,d.state_code,
                   d.gstin_uin,d.pan_no,d.mobile_no,d.email,d.credit_days,d.bank_name,
                   d.account_no,d.ifsc_code,d.upi_id,d.state_id,d.district_id,dm.district_name
            FROM tbl_vendor_master m
            LEFT JOIN tbl_vendor_details d ON d.company_id=m.company_id AND d.vendor_id=m.vendor_id
            LEFT JOIN tbl_district_master dm ON dm.district_id=d.district_id
            WHERE m.company_id=@companyId AND m.vendor_id=@partyId
            """, connection);
        vendorCommand.Parameters.AddWithValue("companyId", companyId);
        vendorCommand.Parameters.AddWithValue("partyId", partyId);
        await using var vendorReader = await vendorCommand.ExecuteReaderAsync();
        if (!await vendorReader.ReadAsync()) return null;
        return MapVendor(vendorReader);
    }

    private async Task<(IReadOnlyList<PartyEntity>, int, int)> SearchCustomerAsync(
        NpgsqlConnection connection, int companyId, string? search, int start, int length)
    {
        var filter = "m.company_id=@companyId";
        if (!string.IsNullOrWhiteSpace(search))
            filter += " AND (m.customer_name ILIKE @search OR COALESCE(m.customer_code,'') ILIKE @search)";
        var total = await CountAsync(
            connection, "tbl_customer_master", companyId, " AND party_category='CUSTOMER'");
        await using var filteredCommand = new NpgsqlCommand(
            $"SELECT count(*) FROM tbl_customer_master m WHERE {filter}", connection);
        filteredCommand.Parameters.AddWithValue("companyId", companyId);
        if (!string.IsNullOrWhiteSpace(search)) filteredCommand.Parameters.AddWithValue("search", $"%{search.Trim()}%");
        var filtered = Convert.ToInt32(await filteredCommand.ExecuteScalarAsync());
        await using var command = new NpgsqlCommand($"""
            SELECT m.customer_id,m.customer_name,m.customer_code,m.is_active,m.linked_ledger_id,
                   NULL::text,d.billing_address,d.shipping_address,d.city,d.pin_code,
                   d.state_name,d.state_code,d.gstin_uin,d.pan_no,d.mobile_no,d.email,
                   d.credit_limit,d.credit_days,d.state_id,d.district_id,dm.district_name
            FROM tbl_customer_master m
            LEFT JOIN tbl_customer_details d ON d.company_id=m.company_id AND d.customer_id=m.customer_id
            LEFT JOIN tbl_district_master dm ON dm.district_id=d.district_id
            WHERE {filter}
            ORDER BY m.customer_name OFFSET @start LIMIT @length
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("start", start);
        command.Parameters.AddWithValue("length", length > 0 ? length : 10);
        if (!string.IsNullOrWhiteSpace(search)) command.Parameters.AddWithValue("search", $"%{search.Trim()}%");
        var items = new List<PartyEntity>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) items.Add(MapCustomer(reader));
        return (items, total, filtered);
    }

    private async Task<(IReadOnlyList<PartyEntity>, int, int)> SearchVendorAsync(
        NpgsqlConnection connection, int companyId, string? search, int start, int length)
    {
        var filter = "m.company_id=@companyId AND m.party_category='CUSTOMER'";
        if (!string.IsNullOrWhiteSpace(search))
            filter += " AND (m.vendor_name ILIKE @search OR COALESCE(m.vendor_code,'') ILIKE @search)";
        var total = await CountAsync(connection, "tbl_vendor_master", companyId);
        await using var filteredCommand = new NpgsqlCommand(
            $"SELECT count(*) FROM tbl_vendor_master m WHERE {filter}", connection);
        filteredCommand.Parameters.AddWithValue("companyId", companyId);
        if (!string.IsNullOrWhiteSpace(search)) filteredCommand.Parameters.AddWithValue("search", $"%{search.Trim()}%");
        var filtered = Convert.ToInt32(await filteredCommand.ExecuteScalarAsync());
        await using var command = new NpgsqlCommand($"""
            SELECT m.vendor_id,m.vendor_name,m.vendor_code,m.is_active,m.linked_ledger_id,
                   NULL::text,d.address,d.city,d.pin_code,d.state_name,d.state_code,
                   d.gstin_uin,d.pan_no,d.mobile_no,d.email,d.credit_days,d.bank_name,
                   d.account_no,d.ifsc_code,d.upi_id,d.state_id,d.district_id,dm.district_name
            FROM tbl_vendor_master m
            LEFT JOIN tbl_vendor_details d ON d.company_id=m.company_id AND d.vendor_id=m.vendor_id
            LEFT JOIN tbl_district_master dm ON dm.district_id=d.district_id
            WHERE {filter}
            ORDER BY m.vendor_name OFFSET @start LIMIT @length
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("start", start);
        command.Parameters.AddWithValue("length", length > 0 ? length : 10);
        if (!string.IsNullOrWhiteSpace(search)) command.Parameters.AddWithValue("search", $"%{search.Trim()}%");
        var items = new List<PartyEntity>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) items.Add(MapVendor(reader));
        return (items, total, filtered);
    }

    private static async Task<int> CountAsync(NpgsqlConnection connection, string table, int companyId)
    {
        await using var command = new NpgsqlCommand($"SELECT count(*) FROM {table} WHERE company_id=@companyId", connection);
        command.Parameters.AddWithValue("companyId", companyId);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public async Task<IReadOnlyList<PartyLocationEntity>> GetStatesAsync()
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT state_id,state_name,state_code
              FROM tbl_state_master
             WHERE is_active
             ORDER BY state_name
            """, connection);
        var rows = new List<PartyLocationEntity>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new PartyLocationEntity(reader.GetInt32(0), reader.GetString(1), reader.GetString(2)));
        }

        return rows;
    }

    public async Task<IReadOnlyList<PartyLocationEntity>> GetDistrictsAsync(int stateId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT district_id,district_name
              FROM tbl_district_master
             WHERE state_id=@stateId AND is_active
             ORDER BY district_name
            """, connection);
        command.Parameters.AddWithValue("stateId", stateId);
        var rows = new List<PartyLocationEntity>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new PartyLocationEntity(reader.GetInt32(0), reader.GetString(1)));
        }

        return rows;
    }

    private static async Task<int> CountAsync(
        NpgsqlConnection connection, string table, int companyId, string filter)
    {
        await using var command = new NpgsqlCommand(
            $"SELECT count(*) FROM {table} WHERE company_id=@companyId{filter}", connection);
        command.Parameters.AddWithValue("companyId", companyId);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }
    private static PartyEntity MapCustomer(NpgsqlDataReader r) => new(
        r.GetInt32(0),"CUSTOMER",r.GetString(1),r.IsDBNull(2)?null:r.GetString(2),r.GetBoolean(3),r.GetInt32(4),
        r.IsDBNull(5)?null:r.GetString(5),null,r.IsDBNull(6)?null:r.GetString(6),r.IsDBNull(7)?null:r.GetString(7),
        r.IsDBNull(8)?null:r.GetString(8),r.IsDBNull(9)?null:r.GetString(9),r.IsDBNull(10)?null:r.GetString(10),
        r.IsDBNull(11)?null:r.GetString(11),r.IsDBNull(12)?null:r.GetString(12),r.IsDBNull(13)?null:r.GetString(13),
        r.IsDBNull(14)?null:r.GetString(14),r.IsDBNull(15)?null:r.GetString(15),
        r.IsDBNull(16)?0:r.GetDecimal(16),r.IsDBNull(17)?0:r.GetInt32(17),
        null,null,null,null,
        r.IsDBNull(18)?null:r.GetInt32(18),r.IsDBNull(19)?null:r.GetInt32(19),
        r.IsDBNull(20)?null:r.GetString(20));
    private static PartyEntity MapVendor(NpgsqlDataReader r) => new(
        r.GetInt32(0),"VENDOR",r.GetString(1),r.IsDBNull(2)?null:r.GetString(2),r.GetBoolean(3),r.GetInt32(4),
        r.IsDBNull(5)?null:r.GetString(5),r.IsDBNull(6)?null:r.GetString(6),null,null,
        r.IsDBNull(7)?null:r.GetString(7),r.IsDBNull(8)?null:r.GetString(8),r.IsDBNull(9)?null:r.GetString(9),
        r.IsDBNull(10)?null:r.GetString(10),r.IsDBNull(11)?null:r.GetString(11),r.IsDBNull(12)?null:r.GetString(12),
        r.IsDBNull(13)?null:r.GetString(13),r.IsDBNull(14)?null:r.GetString(14),0,r.IsDBNull(15)?0:r.GetInt32(15),
        r.IsDBNull(16)?null:r.GetString(16),r.IsDBNull(17)?null:r.GetString(17),
        r.IsDBNull(18)?null:r.GetString(18),r.IsDBNull(19)?null:r.GetString(19),
        r.IsDBNull(20)?null:r.GetInt32(20),r.IsDBNull(21)?null:r.GetInt32(21),
        r.IsDBNull(22)?null:r.GetString(22));
    private static async Task SetAuditUserAsync(NpgsqlConnection connection,NpgsqlTransaction transaction,int userId)
    {
        await using var command=new NpgsqlCommand("SELECT set_config('app.user_id',@userId,true)",connection,transaction);
        command.Parameters.AddWithValue("userId",userId.ToString());
        await command.ExecuteNonQueryAsync();
    }
}
