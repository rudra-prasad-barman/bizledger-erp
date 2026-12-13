using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;

namespace DBLayer.Repositories;

public sealed class UnitRepository
{
    private readonly ConnectionFactory _factory;

    public UnitRepository(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<IReadOnlyList<UnitRecord>> GetAsync(int companyId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT unit_id, unit_name, unit_symbol, uqc_code, decimal_places, is_active
              FROM tbl_unit_master
             WHERE company_id = @companyId
             ORDER BY unit_name, unit_symbol
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);

        var units = new List<UnitRecord>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            units.Add(new UnitRecord(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetInt16(4),
                reader.GetBoolean(5)));
        }

        return units;
    }

    public async Task SaveAsync(int companyId, UnitRecord unit)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO tbl_unit_master
                (company_id, unit_name, unit_symbol, uqc_code, decimal_places, is_active)
            VALUES
                (@companyId, @name, @symbol, @uqcCode, @decimalPlaces, @isActive)
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("name", unit.Name);
        command.Parameters.AddWithValue("symbol", unit.Symbol);
        command.Parameters.AddWithValue("uqcCode", (object?)unit.UqcCode ?? DBNull.Value);
        command.Parameters.AddWithValue("decimalPlaces", unit.DecimalPlaces);
        command.Parameters.AddWithValue("isActive", unit.IsActive);
        if (unit.UnitId == 0)
        {
            await command.ExecuteNonQueryAsync();
            return;
        }

        await using var update = new NpgsqlCommand("""
            UPDATE tbl_unit_master
               SET unit_name = @name,
                   unit_symbol = @symbol,
                   uqc_code = @uqcCode,
                   decimal_places = @decimalPlaces,
                   is_active = @isActive
             WHERE company_id = @companyId AND unit_id = @unitId
            """, connection);
        update.Parameters.AddWithValue("companyId", companyId);
        update.Parameters.AddWithValue("unitId", unit.UnitId);
        update.Parameters.AddWithValue("name", unit.Name);
        update.Parameters.AddWithValue("symbol", unit.Symbol);
        update.Parameters.AddWithValue("uqcCode", (object?)unit.UqcCode ?? DBNull.Value);
        update.Parameters.AddWithValue("decimalPlaces", unit.DecimalPlaces);
        update.Parameters.AddWithValue("isActive", unit.IsActive);
        if (await update.ExecuteNonQueryAsync() != 1)
        {
            throw new KeyNotFoundException("The unit does not belong to this company.");
        }
    }
}
