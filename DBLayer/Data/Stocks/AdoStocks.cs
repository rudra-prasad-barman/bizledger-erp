using System.Data;
using System.Text.Json;
using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Data.Stocks;

public sealed class AdoStocks : IAdoStocks
{
    private readonly ConnectionFactory _factory;

    public AdoStocks(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<IReadOnlyList<ItemOptionRecord>> ItemOptionsAsync(int companyId)
    {
        const string sql = """
            SELECT item_id, item_name
              FROM tbl_item_master
             WHERE company_id = @companyId AND is_active
             ORDER BY item_name
            """;
        var result = new List<ItemOptionRecord>();
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(new ItemOptionRecord(reader.GetInt32(0), reader.GetString(1)));
        }

        return result;
    }

    public async Task<IReadOnlyList<StockEntryRecord>> SearchAsync(
        int companyId, DateTime? from, DateTime? to, string? type, string? bcode)
    {
        const string sql = """
            SELECT e.stock_entry_id, e.entry_no, e.entry_date, e.entry_type,
                   e.reason, e.remarks, i.item_id, i.item_name, i.primary_unit,
                   l.qty, l.rate
              FROM tbl_stock_entry e
              LEFT JOIN tbl_stock_entry_line l
                ON l.company_id = e.company_id AND l.stock_entry_id = e.stock_entry_id
              LEFT JOIN tbl_item_master i
                ON i.company_id = l.company_id AND i.item_id = l.item_id
             WHERE e.company_id = @companyId
               AND (@from IS NULL OR e.entry_date >= @from)
               AND (@to IS NULL OR e.entry_date <= @to)
               AND (@type IS NULL OR e.entry_type = @type)
               AND (@bcode IS NULL OR e.bcode = @bcode)
             ORDER BY e.entry_date DESC, e.stock_entry_id DESC, l.line_id
            """;
        var entries = new List<StockEntryBuilder>();
        var byId = new Dictionary<long, StockEntryBuilder>();
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.Add(new NpgsqlParameter("from", NpgsqlDbType.Date)
            { Value = (object?)from ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("to", NpgsqlDbType.Date)
            { Value = (object?)to ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("type", NpgsqlDbType.Text)
            { Value = string.IsNullOrEmpty(type) ? DBNull.Value : type });
        command.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Text)
            { Value = (object?)bcode ?? DBNull.Value });
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var id = reader.GetInt64(0);
            if (!byId.TryGetValue(id, out var entry))
            {
                entry = new StockEntryBuilder(
                    id, reader.GetString(1), reader.GetDateTime(2), reader.GetString(3),
                    reader.IsDBNull(4) ? null : reader.GetString(4),
                    reader.IsDBNull(5) ? null : reader.GetString(5));
                byId.Add(id, entry);
                entries.Add(entry);
            }

            if (!reader.IsDBNull(6))
            {
                entry.Lines.Add(new StockEntryLineRecord(
                    reader.GetInt32(6), reader.GetString(7), reader.GetString(8),
                    reader.GetDecimal(9), reader.GetDecimal(10)));
            }
        }

        return entries.Select(entry => new StockEntryRecord(
            entry.Id, entry.Number, entry.Date, entry.Type, entry.Reason, entry.Remarks,
            entry.Lines.ToArray())).ToArray();
    }

    public async Task<long> PostAsync(
        int companyId, int userId, DateTime date, string type, string? reason,
        string? remarks, IReadOnlyList<StockEntryLinePostRecord> lines, string? bcode)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await using (var audit = new NpgsqlCommand(
                "SELECT set_config('app.user_id', @userId, true)", connection, transaction))
            {
                audit.Parameters.AddWithValue("userId", userId.ToString(
                    System.Globalization.CultureInfo.InvariantCulture));
                await audit.ExecuteNonQueryAsync();
            }

            await using var command = new NpgsqlCommand("""
                CALL usp_stock_entry_post(
                    p_stock_entry_id => @stockEntryId,
                    p_company_id => @companyId,
                    p_user_id => @userId,
                    p_entry_date => @entryDate,
                    p_entry_type => @entryType,
                    p_reason => @reason,
                    p_remarks => @remarks,
                    p_items => @items,
                    p_bcode => @bcode)
                """, connection, transaction);
            var stockEntryId = new NpgsqlParameter<long>("stockEntryId", NpgsqlDbType.Bigint)
            {
                Direction = ParameterDirection.InputOutput,
                Value = 0L
            };
            command.Parameters.Add(stockEntryId);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("userId", userId);
            command.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Text)
                { Value = (object?)bcode ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("entryDate", NpgsqlDbType.Date)
                { Value = date.Date });
            command.Parameters.AddWithValue("entryType", type);
            command.Parameters.Add(new NpgsqlParameter("reason", NpgsqlDbType.Text)
                { Value = (object?)reason ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("remarks", NpgsqlDbType.Text)
                { Value = (object?)remarks ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("items", NpgsqlDbType.Jsonb)
            {
                Value = JsonSerializer.Serialize(lines.Select(line => new
                {
                    item_id = line.ItemId,
                    qty = line.Quantity,
                    rate = line.Rate
                }))
            });
            await command.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
            return Convert.ToInt64(stockEntryId.Value);
        }
        catch (PostgresException ex) when (
            ex.SqlState == "P0001" &&
            (ex.MessageText.StartsWith("Stock OUT", StringComparison.Ordinal) ||
             ex.MessageText.StartsWith("Stock entry contains an inactive or foreign-company item", StringComparison.Ordinal)))
        {
            await transaction.RollbackAsync();
            throw new InvalidOperationException(ex.MessageText, ex);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private sealed class StockEntryBuilder(
        long id, string number, DateTime date, string type, string? reason, string? remarks)
    {
        public long Id { get; } = id;
        public string Number { get; } = number;
        public DateTime Date { get; } = date;
        public string Type { get; } = type;
        public string? Reason { get; } = reason;
        public string? Remarks { get; } = remarks;
        public List<StockEntryLineRecord> Lines { get; } = [];
    }
}
