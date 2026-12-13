namespace DBLayer.Data.Vendor;

using System.Data;
using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

public sealed class AdoVendor : IAdoVendor
{
    private readonly ConnectionFactory _factory;

    public AdoVendor(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<IReadOnlyList<VendorRecord>> SearchAsync(int companyId, string? search)
    {
        const string sql = """
            SELECT m.vendor_id,m.vendor_name,m.vendor_code,m.is_active,m.linked_ledger_id,
                   NULL::text,d.address,d.city,d.pin_code,d.state_name,d.state_code,
                   d.gstin_uin,d.pan_no,d.mobile_no,d.email,d.bank_name,d.account_no,
                   d.ifsc_code,d.upi_id,d.credit_days,NULL::text
              FROM tbl_vendor_master m
              LEFT JOIN tbl_vendor_details d
                ON d.company_id=m.company_id AND d.vendor_id=m.vendor_id
             WHERE m.company_id=@companyId
               AND (@search IS NULL OR m.vendor_name ILIKE @search
                    OR COALESCE(m.vendor_code,'') ILIKE @search
                    OR COALESCE(d.mobile_no,'') ILIKE @search)
             ORDER BY m.vendor_name
            """;
        var records = new List<VendorRecord>();
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.Add(new NpgsqlParameter("search", NpgsqlDbType.Text)
        {
            Value = string.IsNullOrWhiteSpace(search) ? DBNull.Value : $"%{search.Trim()}%"
        });
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) records.Add(ReadVendor(reader));
        return records;
    }

    public async Task<VendorRecord?> GetAsync(int companyId, int vendorId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT m.vendor_id,m.vendor_name,m.vendor_code,m.is_active,m.linked_ledger_id,
                   NULL::text,d.address,d.city,d.pin_code,d.state_name,d.state_code,
                   d.gstin_uin,d.pan_no,d.mobile_no,d.email,d.bank_name,d.account_no,
                   d.ifsc_code,d.upi_id,d.credit_days,NULL::text
              FROM tbl_vendor_master m
              LEFT JOIN tbl_vendor_details d
                ON d.company_id=m.company_id AND d.vendor_id=m.vendor_id
             WHERE m.company_id=@companyId AND m.vendor_id=@vendorId
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("vendorId", vendorId);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadVendor(reader) : null;
    }

    public async Task<int> UpsertAsync(int companyId, int userId, VendorRecord vendor)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await using var command = new NpgsqlCommand("""
                CALL usp_vendor_upsert(
                    p_vendor_id=>@vendorId,p_company_id=>@companyId,p_user_id=>@userId,
                    p_name=>@name,p_proprietor_name=>@proprietor,p_address=>@address,
                    p_city=>@city,p_pin_code=>@pinCode,p_state_name=>@stateName,
                    p_state_code=>@stateCode,p_gstin=>@gstin,p_pan=>@pan,
                    p_mobile=>@mobile,p_email=>@email,p_bank_name=>@bankName,
                    p_account_no=>@accountNo,p_ifsc=>@ifsc,p_upi=>@upi,
                    p_credit_days=>@creditDays,p_photo_path=>@photo,p_is_active=>@active)
                """, connection, transaction);
            var vendorId = new NpgsqlParameter<int>("vendorId", vendor.VendorId)
            {
                Direction = ParameterDirection.InputOutput
            };
            command.Parameters.Add(vendorId);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("userId", userId);
            command.Parameters.AddWithValue("name", vendor.Name);
            command.Parameters.AddWithValue("proprietor", (object?)vendor.ProprietorName ?? DBNull.Value);
            command.Parameters.AddWithValue("address", (object?)vendor.Address ?? DBNull.Value);
            command.Parameters.AddWithValue("city", (object?)vendor.City ?? DBNull.Value);
            command.Parameters.AddWithValue("pinCode", (object?)vendor.PinCode ?? DBNull.Value);
            command.Parameters.AddWithValue("stateName", (object?)vendor.StateName ?? DBNull.Value);
            command.Parameters.AddWithValue("stateCode", (object?)vendor.StateCode ?? DBNull.Value);
            command.Parameters.AddWithValue("gstin", (object?)vendor.Gstin ?? DBNull.Value);
            command.Parameters.AddWithValue("pan", (object?)vendor.Pan ?? DBNull.Value);
            command.Parameters.AddWithValue("mobile", (object?)vendor.Mobile ?? DBNull.Value);
            command.Parameters.AddWithValue("email", (object?)vendor.Email ?? DBNull.Value);
            command.Parameters.AddWithValue("bankName", (object?)vendor.BankName ?? DBNull.Value);
            command.Parameters.AddWithValue("accountNo", (object?)vendor.AccountNo ?? DBNull.Value);
            command.Parameters.AddWithValue("ifsc", (object?)vendor.Ifsc ?? DBNull.Value);
            command.Parameters.AddWithValue("upi", (object?)vendor.Upi ?? DBNull.Value);
            command.Parameters.AddWithValue("creditDays", vendor.CreditDays);
            command.Parameters.AddWithValue("photo", (object?)vendor.PhotoPath ?? DBNull.Value);
            command.Parameters.AddWithValue("active", vendor.IsActive);
            await command.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
            return Convert.ToInt32(vendorId.Value);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private static VendorRecord ReadVendor(NpgsqlDataReader reader) => new(
        reader.GetInt32(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2),
        reader.GetBoolean(3), reader.GetInt32(4),
        reader.IsDBNull(5) ? null : reader.GetString(5),
        reader.IsDBNull(6) ? null : reader.GetString(6),
        reader.IsDBNull(7) ? null : reader.GetString(7),
        reader.IsDBNull(8) ? null : reader.GetString(8),
        reader.IsDBNull(9) ? null : reader.GetString(9),
        reader.IsDBNull(10) ? null : reader.GetString(10),
        reader.IsDBNull(11) ? null : reader.GetString(11),
        reader.IsDBNull(12) ? null : reader.GetString(12),
        reader.IsDBNull(13) ? null : reader.GetString(13),
        reader.IsDBNull(14) ? null : reader.GetString(14),
        reader.IsDBNull(15) ? null : reader.GetString(15),
        reader.IsDBNull(16) ? null : reader.GetString(16),
        reader.IsDBNull(17) ? null : reader.GetString(17),
        reader.IsDBNull(18) ? null : reader.GetString(18),
        reader.GetInt32(19),
        reader.IsDBNull(20) ? null : reader.GetString(20));
}
