using System.Data;
using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Data.Distributor;

public sealed class AdoDistributor : IAdoDistributor
{
    private readonly ConnectionFactory _factory;

    public AdoDistributor(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<IReadOnlyList<DistributorRecord>> SearchAsync(int companyId, string? search)
    {
        const string sql = """
            SELECT m.customer_id, m.customer_name, m.customer_code, m.is_active, m.linked_ledger_id,
                   NULL::text, d.billing_address, d.city, d.pin_code, d.state_name, d.state_code,
                   d.gstin_uin, d.pan_no, d.mobile_no, d.email, NULL::text, NULL::text, NULL::date
              FROM tbl_customer_master m
              LEFT JOIN tbl_customer_details d
                ON d.company_id=m.company_id AND d.customer_id=m.customer_id
             WHERE m.company_id=@companyId AND m.party_category='DISTRIBUTOR'
               AND (@search IS NULL OR m.customer_name ILIKE @search
                    OR COALESCE(m.customer_code,'') ILIKE @search
                    OR COALESCE(d.mobile_no,'') ILIKE @search)
             ORDER BY m.customer_name
            """;
        var records = new List<DistributorRecord>();
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.Add(new NpgsqlParameter("search", NpgsqlDbType.Text)
        {
            Value = string.IsNullOrWhiteSpace(search) ? DBNull.Value : $"%{search.Trim()}%"
        });
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            records.Add(ReadDistributor(reader));
        }

        return records;
    }

    public async Task<DistributorRecord?> GetAsync(int companyId, int customerId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT m.customer_id, m.customer_name, m.customer_code, m.is_active, m.linked_ledger_id,
                   NULL::text, d.billing_address, d.city, d.pin_code, d.state_name, d.state_code,
                   d.gstin_uin, d.pan_no, d.mobile_no, d.email, NULL::text, NULL::text, NULL::date
              FROM tbl_customer_master m
              LEFT JOIN tbl_customer_details d
                ON d.company_id=m.company_id AND d.customer_id=m.customer_id
             WHERE m.company_id=@companyId AND m.customer_id=@customerId
               AND m.party_category='DISTRIBUTOR'
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("customerId", customerId);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadDistributor(reader) : null;
    }

    public async Task<int> UpsertAsync(int companyId, int userId, DistributorRecord distributor)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await using var command = new NpgsqlCommand("""
                CALL usp_distributor_upsert(
                    p_customer_id=>@customerId,p_company_id=>@companyId,p_user_id=>@userId,
                    p_name=>@name,p_code=>@code,p_proprietor_name=>@proprietor,
                    p_address=>@address,p_city=>@city,p_pin_code=>@pinCode,
                    p_state_name=>@stateName,p_state_code=>@stateCode,p_gstin=>@gstin,
                    p_pan=>@pan,p_mobile=>@mobile,p_email=>@email,p_photo_path=>@photo,
                    p_icard_no=>@icard,p_icard_valid_till=>@validTill,p_is_active=>@active,p_bcode=>NULL::text)
                """, connection, transaction);
            var customerId = new NpgsqlParameter<int>("customerId", distributor.CustomerId)
            {
                Direction = ParameterDirection.InputOutput
            };
            command.Parameters.Add(customerId);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("userId", userId);
            command.Parameters.AddWithValue("name", distributor.Name);
            command.Parameters.AddWithValue("code", (object?)distributor.Code ?? DBNull.Value);
            command.Parameters.AddWithValue("proprietor", (object?)distributor.ProprietorName ?? DBNull.Value);
            command.Parameters.AddWithValue("address", (object?)distributor.Address ?? DBNull.Value);
            command.Parameters.AddWithValue("city", (object?)distributor.City ?? DBNull.Value);
            command.Parameters.AddWithValue("pinCode", (object?)distributor.PinCode ?? DBNull.Value);
            command.Parameters.AddWithValue("stateName", (object?)distributor.StateName ?? DBNull.Value);
            command.Parameters.AddWithValue("stateCode", (object?)distributor.StateCode ?? DBNull.Value);
            command.Parameters.AddWithValue("gstin", (object?)distributor.Gstin ?? DBNull.Value);
            command.Parameters.AddWithValue("pan", (object?)distributor.Pan ?? DBNull.Value);
            command.Parameters.AddWithValue("mobile", (object?)distributor.Mobile ?? DBNull.Value);
            command.Parameters.AddWithValue("email", (object?)distributor.Email ?? DBNull.Value);
            command.Parameters.AddWithValue("photo", (object?)distributor.PhotoPath ?? DBNull.Value);
            command.Parameters.AddWithValue("icard", (object?)distributor.ICardNo ?? DBNull.Value);
            command.Parameters.Add(new NpgsqlParameter("validTill", NpgsqlDbType.Date)
            {
                Value = distributor.ICardValidTill.HasValue
                    ? DateOnly.FromDateTime(distributor.ICardValidTill.Value)
                    : DBNull.Value
            });
            command.Parameters.AddWithValue("active", distributor.IsActive);
            await command.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
            return Convert.ToInt32(customerId.Value);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private static DistributorRecord ReadDistributor(NpgsqlDataReader reader) => new(
        reader.GetInt32(0),
        reader.GetString(1),
        reader.IsDBNull(2) ? null : reader.GetString(2),
        reader.GetBoolean(3),
        reader.GetInt32(4),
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
        reader.IsDBNull(17) ? null : reader.GetDateTime(17));
}
