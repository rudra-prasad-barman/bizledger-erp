using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

public sealed class GstConfigurationRepository
{
    private readonly ConnectionFactory _factory;

    public GstConfigurationRepository(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<GstConfigurationRecord> GetAsync(int companyId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT COALESCE(d.gst_registration_type, 'REGULAR'),
                   d.gstin_uin, COALESCE(d.enable_gst, TRUE),
                   COALESCE(d.eway_bill_threshold, 50000),
                   COALESCE(d.enable_reverse_charge, FALSE),
                   COALESCE(d.composition_tax_rate, 0)
              FROM tbl_company_profile c
              LEFT JOIN tbl_company_details d ON d.company_id = c.company_id
             WHERE c.company_id = @companyId AND c.is_active
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            throw new KeyNotFoundException("The active company could not be found.");
        }

        return new GstConfigurationRecord(
            reader.GetString(0),
            reader.IsDBNull(1) ? null : reader.GetString(1),
            reader.GetBoolean(2),
            reader.GetDecimal(3),
            reader.GetBoolean(4),
            reader.GetDecimal(5));
    }

    public async Task SaveAsync(int companyId, int userId, GstConfigurationRecord configuration)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await using (var audit = new NpgsqlCommand(
                "SELECT set_config('app.user_id', @userId, true)", connection, transaction))
            {
                audit.Parameters.AddWithValue("userId", userId.ToString());
                await audit.ExecuteNonQueryAsync();
            }

            await using var command = new NpgsqlCommand("""
                INSERT INTO tbl_company_details (
                    company_id, gstin_uin, gst_registration_type, enable_gst,
                    eway_bill_threshold, enable_reverse_charge, composition_tax_rate
                )
                SELECT @companyId, @gstin, @registrationType, @enableGst,
                       @ewayThreshold, @reverseCharge, @compositionRate
                 WHERE EXISTS (
                    SELECT 1 FROM tbl_company_profile
                     WHERE company_id = @companyId AND is_active
                 )
                ON CONFLICT (company_id) DO UPDATE
                   SET gstin_uin = EXCLUDED.gstin_uin,
                       gst_registration_type = EXCLUDED.gst_registration_type,
                       enable_gst = EXCLUDED.enable_gst,
                       eway_bill_threshold = EXCLUDED.eway_bill_threshold,
                       enable_reverse_charge = EXCLUDED.enable_reverse_charge,
                       composition_tax_rate = EXCLUDED.composition_tax_rate
                """, connection, transaction);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.Add(new NpgsqlParameter("gstin", NpgsqlDbType.Varchar)
            {
                Value = (object?)configuration.Gstin ?? DBNull.Value
            });
            command.Parameters.AddWithValue("registrationType", configuration.RegistrationType);
            command.Parameters.AddWithValue("enableGst", configuration.EnableGst);
            command.Parameters.AddWithValue("ewayThreshold", configuration.EwayBillThreshold);
            command.Parameters.AddWithValue("reverseCharge", configuration.EnableReverseCharge);
            command.Parameters.AddWithValue("compositionRate", configuration.CompositionTaxRate);

            if (await command.ExecuteNonQueryAsync() != 1)
            {
                throw new KeyNotFoundException("The active company could not be found.");
            }

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
}
