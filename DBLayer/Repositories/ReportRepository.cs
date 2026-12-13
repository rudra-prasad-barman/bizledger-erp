using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

public sealed class ReportRepository
{
    private readonly ConnectionFactory _factory;

    public ReportRepository(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<(IReadOnlyList<ReportOption> Ledgers, IReadOnlyList<ReportOption> Items,
        IReadOnlyList<ReportOption> BankAccounts)>
        GetOptionsAsync(int companyId, string? bcode)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        var ledgers = await ReadOptionsAsync(connection, """
            SELECT ledger_id,ledger_name FROM acc_ledger
             WHERE company_id=@companyId AND is_active
               AND (@bcode IS NULL OR bcode=@bcode)
             ORDER BY ledger_name
            """, companyId, bcode);
        var items = await ReadOptionsAsync(connection, """
            SELECT item_id,item_name FROM tbl_item_master
             WHERE company_id=@companyId AND is_active
             ORDER BY item_name
            """, companyId);
        var bankAccounts = await ReadOptionsAsync(connection, """
            SELECT account_id, bank_name || COALESCE(' - ' || NULLIF(account_no, ''), '') FROM acc_company_bank
             WHERE company_id=@companyId AND is_active
               AND (@bcode IS NULL OR bcode=@bcode)
             ORDER BY bank_name, account_no
            """, companyId, bcode);
        return (ledgers, items, bankAccounts);
    }

    public async Task<ReportTable> RunAsync(
        int companyId,
        string reportType,
        DateTime from,
        DateTime to,
        DateTime financialYearStart,
        int? ledgerId,
        int? itemId,
        int? bankAccountId,
        string hsnDirection,
        string? bcode)
    {
        var sql = reportType switch
        {
            "day-book" => "SELECT * FROM fn_rpt_day_book(@companyId,@from,@to,@bcode)",
            "ledger" => "SELECT * FROM fn_rpt_ledger(@companyId,@ledgerId,@from,@to,@bcode)",
            "trial-balance" => "SELECT * FROM fn_rpt_trial_balance(@companyId,@from,@to,@bcode)",
            "profit-loss" => "SELECT * FROM fn_rpt_profit_loss(@companyId,@from,@to,@bcode)",
            "balance-sheet" => "SELECT * FROM fn_rpt_balance_sheet(@companyId,@financialYearStart,@to,@bcode)",
            "cash-book" => "SELECT * FROM fn_rpt_cash_book(@companyId,@from,@to,@bcode)",
            "bank-book" => "SELECT * FROM fn_rpt_bank_book(@companyId,@bankAccountId,@from,@to,@bcode)",
            "gst-summary" => "SELECT * FROM fn_rpt_gst_summary(@companyId,@from,@to,@bcode)",
            "hsn" => "SELECT * FROM fn_rpt_gst_hsn(@companyId,@hsnDirection,@from,@to,@bcode)",
            "gstr1-b2b" => "SELECT * FROM fn_rpt_gstr1_b2b(@companyId,@from,@to,@bcode)",
            "receivable-aging" => "SELECT * FROM fn_rpt_receivable_aging(@companyId,@to,@bcode)",
            "stock-register" => "SELECT * FROM fn_rpt_stock_register(@companyId,@itemId,@from,@to,@bcode)",
            "stock-summary" => """
                SELECT stock.item_id AS is_item_id,
                       stock.item_name AS is_item,
                       item.primary_unit::TEXT AS is_unit,
                       stock.pack_text AS is_closing_qty,
                       item.reorder_level AS is_reorder_level,
                       stock.base_qty <= item.reorder_level AS is_below_reorder,
                       stock.stock_value AS is_valuation
                  FROM fn_stock_valuation(@companyId,@bcode,@to) stock
                  JOIN tbl_item_master item
                    ON item.company_id=@companyId
                   AND item.item_id=stock.item_id
                 ORDER BY stock.item_name
                """,
            "sale-register" => "SELECT * FROM fn_rpt_sale_register(@companyId,@from,@to,NULL,@bcode)",
            "sales-daily" => "SELECT * FROM fn_rpt_sales_daily(@companyId,@from,@to,@bcode)",
            "partner-investment" => "SELECT * FROM fn_rpt_partner_investment(@companyId,@from,@to,NULL,@bcode)",
            _ => throw new ArgumentException("Choose a supported report.")
        };

        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        if (sql.Contains("@bcode", StringComparison.Ordinal))
        {
            command.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Text)
            {
                Value = (object?)bcode ?? DBNull.Value
            });
        }
        command.Parameters.Add(new NpgsqlParameter("from", NpgsqlDbType.Date) { Value = from.Date });
        command.Parameters.Add(new NpgsqlParameter("to", NpgsqlDbType.Date) { Value = to.Date });
        command.Parameters.Add(new NpgsqlParameter("financialYearStart", NpgsqlDbType.Date)
        {
            Value = financialYearStart.Date
        });
        if (reportType == "ledger")
        {
            command.Parameters.AddWithValue("ledgerId", ledgerId!.Value);
        }

        if (reportType == "stock-register")
        {
            command.Parameters.AddWithValue("itemId", itemId!.Value);
        }

        if (reportType == "bank-book")
        {
            command.Parameters.AddWithValue("bankAccountId", bankAccountId!.Value);
        }

        if (reportType == "hsn")
        {
            command.Parameters.AddWithValue("hsnDirection", hsnDirection);
        }

        await using var reader = await command.ExecuteReaderAsync();
        var columns = Enumerable.Range(0, reader.FieldCount)
            .Select(i => FormatColumnName(reader.GetName(i))).ToArray();
        var rows = new List<IReadOnlyList<object?>>();
        while (await reader.ReadAsync())
        {
            var row = new object?[reader.FieldCount];
            for (var i = 0; i < reader.FieldCount; i++)
            {
                row[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            }

            rows.Add(row);
        }

        return new ReportTable(columns, rows);
    }

    private static async Task<IReadOnlyList<ReportOption>> ReadOptionsAsync(
        NpgsqlConnection connection, string sql, int companyId, string? bcode = null)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Text)
        {
            Value = (object?)bcode ?? DBNull.Value
        });
        var rows = new List<ReportOption>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new ReportOption(reader.GetInt32(0), reader.GetString(1)));
        }

        return rows;
    }

    private static string FormatColumnName(string name) =>
        string.Concat(name.Split('_', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => char.ToUpperInvariant(part[0]) + part.Substring(1)));
}
