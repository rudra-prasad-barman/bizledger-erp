using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

public sealed class DashboardRepository
{
    private readonly ConnectionFactory _factory;

    public DashboardRepository(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<DashboardAccess> GetPermissionsAsync(int companyId, int userId)
    {
        // Every flag is read from the sub-menus this user can see. Locked menus, menus under a
        // locked main menu and pages of a locked module are not in visible_menu, so switching a
        // menu off in tbl_manu (islock = TRUE) also removes its part of the dashboard.
        var sql = $"""
            WITH actor_context AS (
                SELECT u.company_id, u.user_id, u.user_type_id,
                       upper(btrim(u.user_role)) = 'ADMIN' AS is_admin
                  FROM tbl_user_master u
                 WHERE u.company_id = @companyId
                   AND u.user_id = @userId
            ),
            visible_menu AS (
                SELECT lower(btrim(m.menu_name)) AS name,
                       lower(COALESCE(m.menu_api_endpoint, '')) AS url
                  FROM actor_context u
                  JOIN tbl_manu m
                    ON m.manu_code IS NULL
                   AND NOT m.islock
                   AND EXISTS (
                       SELECT 1
                         FROM tbl_manu parent
                        WHERE parent.manu_code = m.menu_upper_code
                          AND parent.menu_upper_code = 0
                          AND NOT parent.islock
                   )
                  LEFT JOIN tbl_user_type_menupermission p
                    ON p.company_id = u.company_id
                   AND p.user_type_id = u.user_type_id
                   AND p.menu_id = m.menu_id
                 WHERE (u.is_admin OR COALESCE(p.can_view, FALSE))
                   AND {MenuVisibilitySql.NotInLockedModule("m")}
            ),
            flags AS (
                SELECT
                    COALESCE(bool_or(url LIKE '/billing/%billtype=sale%'
                        OR name IN ('sales bills', 'sale entry', 'sale entry list')), FALSE) AS sales,
                    COALESCE(bool_or(url LIKE '/billing/%billtype=purchase%'
                        OR name IN ('purchase bills', 'purchase entry', 'purchase entry list')), FALSE) AS purchases,
                    COALESCE(bool_or(name IN ('partner master', 'add partner', 'add / manage partners')
                        OR url LIKE '/partner/partner/index%'), FALSE) AS partners,
                    COALESCE(bool_or(name IN ('customer master', 'add distributor', 'add / manage distributors')
                        OR url LIKE '/distributor/party/index%'), FALSE) AS distributors,
                    COALESCE(bool_or(url LIKE '/customer/%' OR url LIKE '/parties/%'
                        OR url LIKE '%partytype=customer%'), FALSE) AS customers,
                    COALESCE(bool_or(name IN ('vendor master', 'add vendor', 'add / manage vendors')
                        OR url LIKE '/vendor/%' OR url LIKE '%partytype=vendor%'), FALSE) AS vendors,
                    COALESCE(bool_or(name = 'employee registration'
                        OR url LIKE '/hrm/employee/%'), FALSE) AS employees,
                    COALESCE(bool_or(url LIKE '/stocks/%'), FALSE) AS stock,
                    COALESCE(bool_or(url LIKE '%reporttype=profit-loss%'), FALSE) AS profit,
                    COALESCE(bool_or(url LIKE '%reporttype=cash-book%' OR url LIKE '%reporttype=bank-book%'
                        OR url LIKE '%section=bank%' OR url LIKE '/accounting/bankreconciliation%'), FALSE) AS cash_bank
                  FROM visible_menu
            )
            SELECT EXISTS (SELECT 1 FROM actor_context),
                   f.sales OR f.purchases, f.partners, f.customers OR f.distributors, f.vendors, f.employees,
                   f.sales, f.purchases, f.distributors, f.stock, f.profit, f.cash_bank
              FROM flags f
            """;

        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("userId", userId);

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            throw new InvalidOperationException("Dashboard permissions could not be read.");
        }

        return new DashboardAccess(
            reader.GetBoolean(0),
            reader.GetBoolean(1),
            reader.GetBoolean(2),
            reader.GetBoolean(3),
            reader.GetBoolean(4),
            reader.GetBoolean(5),
            reader.GetBoolean(6),
            reader.GetBoolean(7),
            reader.GetBoolean(8),
            reader.GetBoolean(9),
            reader.GetBoolean(10),
            reader.GetBoolean(11));
    }

    public async Task<DashboardFinancialYear?> GetFinancialYearAsync(
        int companyId,
        DateOnly today)
    {
        const string sql = """
            SELECT start_date, end_date
              FROM acc_financial_year
             WHERE company_id = @companyId
               AND @today BETWEEN start_date AND end_date
             ORDER BY start_date DESC
             LIMIT 1
            """;

        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        AddDate(command, "today", today);

        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync()
            ? new DashboardFinancialYear(ReadDate(reader, 0), ReadDate(reader, 1))
            : null;
    }

    public async Task<DashboardSnapshot> GetDataAsync(
        int companyId,
        DateOnly from,
        DateOnly to,
        DateOnly asOn,
        string interval,
        DashboardAccess access,
        string? bcode)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();

        var kpis = await ReadKpisAsync(connection, companyId, from, to, asOn, bcode);
        var counts = await ReadCountsAsync(connection, companyId, from, to, bcode);
        var salesPurchase = access.CanViewBilling
            ? await ReadSalesPurchaseAsync(connection, companyId, from, to, interval, bcode)
            : Array.Empty<DashboardSalesPurchase>();
        var categorySales = access.CanViewSales
            ? await ReadCategorySalesAsync(connection, companyId, from, to, bcode)
            : Array.Empty<DashboardCategorySales>();
        var profitTrend = access.CanViewProfit
            ? await ReadProfitTrendAsync(connection, companyId, from, to, interval, bcode)
            : Array.Empty<DashboardProfitTrend>();
        var bankBalances = access.CanViewCashBank
            ? await ReadBankBalancesAsync(connection, companyId, asOn, bcode)
            : Array.Empty<DashboardBankBalance>();
        var inventory = access.CanViewStock
            ? await ReadInventoryAsync(connection, companyId, asOn, bcode)
            : Array.Empty<DashboardInventoryItem>();
        var recentVouchers = await ReadRecentVouchersAsync(
            connection, companyId, access.CanViewSales, access.CanViewPurchases,
            access.CanViewCustomers, access.CanViewVendors, bcode);
        var profit = access.CanViewProfit
            ? await ReadProfitBreakdownAsync(connection, companyId, from, to, bcode)
            : null;
        var products = access.CanViewSales
            ? await ReadProductProfitAsync(connection, companyId, from, to, bcode)
            : Array.Empty<DashboardProductProfit>();

        return new DashboardSnapshot(
            kpis, counts, salesPurchase, categorySales, profitTrend, bankBalances, inventory, recentVouchers,
            profit, products);
    }

    /// <summary>Reads the same trading P&amp;L as the Profit &amp; Loss report, so the two always agree.</summary>
    private static async Task<DashboardProfitBreakdown> ReadProfitBreakdownAsync(
        NpgsqlConnection connection,
        int companyId,
        DateOnly from,
        DateOnly to,
        string? bcode)
    {
        const string sql = """
            SELECT pl_section, pl_group, pl_amount
              FROM fn_rpt_trading_pl(@companyId, @bcode, @from, @to)
            """;
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        AddDate(command, "from", from);
        AddDate(command, "to", to);
        AddBCode(command, bcode);

        var values = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var section = reader.GetString(0);
            var group = reader.GetString(1);
            // Only the total rows; 'Indirect Expenses' (plural) are the per-ledger detail rows.
            if (section is "TRADING" or "NET PROFIT"
                || (section == "PROFIT & LOSS" && group is "Indirect Expense" or "Indirect Income"))
            {
                values[group] = reader.IsDBNull(2) ? 0m : reader.GetDecimal(2);
            }
        }

        decimal Value(string key) => values.TryGetValue(key, out var value) ? value : 0m;
        return new DashboardProfitBreakdown(
            Value("Sales"),
            Value("Direct Income") + Value("Indirect Income"),
            Value("COGS"),
            Value("Gross Profit"),
            Value("Indirect Expense"),
            Value("Net Profit"),
            Value("Opening Stock"),
            Value("Purchases"),
            Value("Closing Stock"));
    }

    /// <summary>
    /// Product-wise profit: net sales (sale minus sale return, taxable value without GST) less the
    /// stock cost booked on those same bills (tbl_stock_tran.cost_value, weighted average).
    /// </summary>
    private static async Task<IReadOnlyList<DashboardProductProfit>> ReadProductProfitAsync(
        NpgsqlConnection connection,
        int companyId,
        DateOnly from,
        DateOnly to,
        string? bcode)
    {
        const string sql = """
            WITH sold AS (
                SELECT d.voucher_id, d.item_id, v.voucher_type,
                       SUM(COALESCE(d.taxable_value, 0)) AS amount
                  FROM tbl_voucher_item_details d
                  JOIN tbl_voucher_master v
                    ON v.voucher_id = d.voucher_id
                   AND v.company_id = d.company_id
                 WHERE d.company_id = @companyId
                   AND v.voucher_status = 'POSTED'
                   AND v.voucher_type IN ('SALE', 'SALE_RETURN')
                   AND v.voucher_date BETWEEN @from AND @to
                   AND (@bcode IS NULL OR v.bcode = @bcode)
                 GROUP BY d.voucher_id, d.item_id, v.voucher_type
            ),
            booked AS (
                SELECT st.voucher_id, st.item_id,
                       SUM(COALESCE(st.cost_value, 0)) AS cost,
                       SUM(st.qty) AS qty
                  FROM tbl_stock_tran st
                 WHERE st.company_id = @companyId
                   AND st.voucher_id IN (SELECT voucher_id FROM sold)
                 GROUP BY st.voucher_id, st.item_id
            )
            SELECT i.item_id, i.item_name::TEXT,
                   COALESCE(base_unit.unit_symbol, i.primary_unit, '')::TEXT,
                   -SUM(COALESCE(b.qty, 0)) AS qty_sold,
                   SUM(CASE WHEN s.voucher_type = 'SALE' THEN s.amount ELSE -s.amount END) AS sales,
                   SUM(CASE WHEN s.voucher_type = 'SALE' THEN COALESCE(b.cost, 0)
                            ELSE -COALESCE(b.cost, 0) END) AS cost
              FROM sold s
              LEFT JOIN booked b
                ON b.voucher_id = s.voucher_id
               AND b.item_id = s.item_id
              JOIN tbl_item_master i
                ON i.item_id = s.item_id
               AND i.company_id = @companyId
              LEFT JOIN tbl_item_unit_pack pack
                ON pack.company_id = i.company_id
               AND pack.item_id = i.item_id
               AND pack.base_qty = 1
              LEFT JOIN tbl_unit_master base_unit
                ON base_unit.company_id = i.company_id
               AND base_unit.unit_id = pack.unit_id
             GROUP BY i.item_id, i.item_name, base_unit.unit_symbol, i.primary_unit
             ORDER BY sales DESC, i.item_name
             LIMIT 25
            """;
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        AddDate(command, "from", from);
        AddDate(command, "to", to);
        AddBCode(command, bcode);

        var rows = new List<DashboardProductProfit>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new DashboardProductProfit(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetDecimal(3),
                reader.GetDecimal(4),
                reader.GetDecimal(5)));
        }

        return rows;
    }

    private static async Task<DashboardKpis> ReadKpisAsync(
        NpgsqlConnection connection,
        int companyId,
        DateOnly from,
        DateOnly to,
        DateOnly asOn,
        string? bcode)
    {
        const string sql = """
            SELECT sales, purchases, income, expenses, net_profit,
                   cash_bank, receivables, payables
              FROM fn_dash_kpis(@companyId, @from, @to, @asOn, @bcode)
            """;
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        AddDate(command, "from", from);
        AddDate(command, "to", to);
        AddDate(command, "asOn", asOn);
        AddBCode(command, bcode);

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            throw new InvalidOperationException("Dashboard KPI data was not returned.");
        }

        return new DashboardKpis(
            reader.GetDecimal(0),
            reader.GetDecimal(1),
            reader.GetDecimal(2),
            reader.GetDecimal(3),
            reader.GetDecimal(4),
            reader.GetDecimal(5),
            reader.GetDecimal(6),
            reader.GetDecimal(7));
    }

    private static async Task<DashboardCounts> ReadCountsAsync(
        NpgsqlConnection connection,
        int companyId,
        DateOnly from,
        DateOnly to,
        string? bcode)
    {
        const string sql = """
            SELECT
                (SELECT COUNT(*) FROM tbl_partner_master
                  WHERE company_id = @companyId AND is_active),
                (SELECT COUNT(*) FROM tbl_customer_master
                  WHERE company_id = @companyId
                    AND party_category = 'DISTRIBUTOR' AND is_active),
                (SELECT COUNT(*) FROM tbl_vendor_master
                  WHERE company_id = @companyId AND is_active),
                (SELECT COUNT(*) FROM tbl_employee_master
                  WHERE company_id = @companyId AND is_active),
                (SELECT COUNT(*) FROM tbl_voucher_master
                  WHERE company_id = @companyId AND voucher_type = 'SALE'
                    AND voucher_status = 'POSTED' AND voucher_date BETWEEN @from AND @to
                    AND (@bcode IS NULL OR bcode = @bcode)),
                (SELECT COUNT(*) FROM tbl_voucher_master
                  WHERE company_id = @companyId AND voucher_type = 'PURCHASE'
                    AND voucher_status = 'POSTED' AND voucher_date BETWEEN @from AND @to
                    AND (@bcode IS NULL OR bcode = @bcode))
            """;
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        AddDate(command, "from", from);
        AddDate(command, "to", to);
        AddBCode(command, bcode);

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            throw new InvalidOperationException("Dashboard count data was not returned.");
        }

        return new DashboardCounts(
            reader.GetInt64(0),
            reader.GetInt64(1),
            reader.GetInt64(2),
            reader.GetInt64(3),
            reader.GetInt64(4),
            reader.GetInt64(5));
    }

    private static async Task<IReadOnlyList<DashboardSalesPurchase>> ReadSalesPurchaseAsync(
        NpgsqlConnection connection,
        int companyId,
        DateOnly from,
        DateOnly to,
        string interval,
        string? bcode)
    {
        const string sql = """
            SELECT period_start, sales, purchases
              FROM fn_dash_sales_purchase(@companyId, @from, @to, @interval, @bcode)
             ORDER BY period_start
            """;
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        AddDate(command, "from", from);
        AddDate(command, "to", to);
        command.Parameters.AddWithValue("interval", interval);
        AddBCode(command, bcode);

        var rows = new List<DashboardSalesPurchase>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new DashboardSalesPurchase(
                ReadDate(reader, 0),
                reader.GetDecimal(1),
                reader.GetDecimal(2)));
        }

        return rows;
    }

    private static async Task<IReadOnlyList<DashboardCategorySales>> ReadCategorySalesAsync(
        NpgsqlConnection connection,
        int companyId,
        DateOnly from,
        DateOnly to,
        string? bcode)
    {
        const string sql = """
            SELECT COALESCE(
                       NULLIF(BTRIM(category.category_name), ''),
                       'Uncategorised') AS category_name,
                   SUM(details.line_total) AS sales
              FROM tbl_voucher_item_details details
              JOIN tbl_voucher_master voucher
                ON voucher.voucher_id = details.voucher_id
               AND voucher.company_id = details.company_id
              JOIN tbl_item_master item
                ON item.item_id = details.item_id
               AND item.company_id = details.company_id
              LEFT JOIN tbl_item_category category
                ON category.category_id = item.category_id
               AND category.company_id = item.company_id
             WHERE details.company_id = @companyId
               AND voucher.voucher_type = 'SALE'
               AND voucher.voucher_status = 'POSTED'
               AND voucher.voucher_date BETWEEN @from AND @to
               AND (@bcode IS NULL OR voucher.bcode = @bcode)
             GROUP BY 1
             ORDER BY SUM(details.line_total) DESC, category_name
            """;
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        AddDate(command, "from", from);
        AddDate(command, "to", to);
        AddBCode(command, bcode);

        var rows = new List<DashboardCategorySales>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new DashboardCategorySales(reader.GetString(0), reader.GetDecimal(1)));
        }

        return rows;
    }

    private static async Task<IReadOnlyList<DashboardProfitTrend>> ReadProfitTrendAsync(
        NpgsqlConnection connection,
        int companyId,
        DateOnly from,
        DateOnly to,
        string interval,
        string? bcode)
    {
        const string sql = """
            SELECT ps_period_start, ps_income, ps_expense, ps_net
              FROM fn_rpt_period_summary(@companyId, @from, @to, @interval, @bcode)
             ORDER BY ps_period_start
            """;
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        AddDate(command, "from", from);
        AddDate(command, "to", to);
        command.Parameters.AddWithValue("interval", interval);
        AddBCode(command, bcode);

        var rows = new List<DashboardProfitTrend>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new DashboardProfitTrend(
                ReadDate(reader, 0),
                reader.GetDecimal(1),
                reader.GetDecimal(2),
                reader.GetDecimal(3)));
        }

        return rows;
    }

    private static async Task<IReadOnlyList<DashboardBankBalance>> ReadBankBalancesAsync(
        NpgsqlConnection connection,
        int companyId,
        DateOnly asOn,
        string? bcode)
    {
        const string sql = """
            SELECT account_id, bank_name, account_no, balance, dr_cr
              FROM fn_dash_bank_balances(@companyId, @asOn, @bcode)
             ORDER BY bank_name, account_no, account_id
            """;
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        AddDate(command, "asOn", asOn);
        AddBCode(command, bcode);

        var rows = new List<DashboardBankBalance>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new DashboardBankBalance(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetDecimal(3),
                reader.GetString(4)));
        }

        return rows;
    }

    private static async Task<IReadOnlyList<DashboardInventoryItem>> ReadInventoryAsync(
        NpgsqlConnection connection,
        int companyId,
        DateOnly asOn,
        string? bcode)
    {
        // fn_stock_valuation is the weighted-average valuation used by the P&L closing stock.
        const string sql = """
            SELECT v.item_id, v.item_name, COALESCE(v.base_unit, ''),
                   COALESCE(v.base_qty, 0), COALESCE(i.reorder_level, 0),
                   COALESCE(i.reorder_level, 0) > 0 AND COALESCE(v.base_qty, 0) <= i.reorder_level,
                   COALESCE(v.stock_value, 0), v.pack_text, i.item_type::TEXT
              FROM fn_stock_valuation(@companyId, @bcode, @asOn) v
              JOIN tbl_item_master i
                ON i.item_id = v.item_id
               AND i.company_id = @companyId
             WHERE i.is_active
             ORDER BY v.item_name
            """;
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        AddDate(command, "asOn", asOn);
        AddBCode(command, bcode);

        var rows = new List<DashboardInventoryItem>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new DashboardInventoryItem(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetDecimal(3),
                reader.GetDecimal(4),
                reader.GetBoolean(5),
                reader.GetDecimal(6),
                reader.IsDBNull(7) ? null : reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetString(8)));
        }

        return rows;
    }

    private static async Task<IReadOnlyList<DashboardRecentVoucher>> ReadRecentVouchersAsync(
        NpgsqlConnection connection,
        int companyId,
        bool canViewSales,
        bool canViewPurchases,
        bool canViewCustomers,
        bool canViewVendors,
        string? bcode)
    {
        const string sql = """
            SELECT v.voucher_no, v.voucher_type, v.voucher_date,
                   CASE
                       WHEN v.party_type = 'CUSTOMER' AND NOT @canViewCustomers THEN 'Restricted'
                       WHEN v.party_type = 'VENDOR' AND NOT @canViewVendors THEN 'Restricted'
                       ELSE COALESCE(c.customer_name, vd.vendor_name, '—')
                   END AS party,
                   v.transaction_amount, v.voucher_status
              FROM tbl_voucher_master v
              LEFT JOIN tbl_customer_master c
                ON c.customer_id = v.customer_id AND c.company_id = v.company_id
              LEFT JOIN tbl_vendor_master vd
                ON vd.vendor_id = v.vendor_id AND vd.company_id = v.company_id
             WHERE v.company_id = @companyId
               AND (@bcode IS NULL OR v.bcode = @bcode)
               AND (@canViewSales OR v.voucher_type NOT IN ('SALE', 'SALE_RETURN'))
               AND (@canViewPurchases OR v.voucher_type NOT IN ('PURCHASE', 'PURCHASE_RETURN'))
             ORDER BY v.voucher_date DESC, v.voucher_created_timestamp DESC, v.voucher_id DESC
             LIMIT 10
            """;
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("canViewSales", canViewSales);
        command.Parameters.AddWithValue("canViewPurchases", canViewPurchases);
        command.Parameters.AddWithValue("canViewCustomers", canViewCustomers);
        command.Parameters.AddWithValue("canViewVendors", canViewVendors);
        AddBCode(command, bcode);

        var rows = new List<DashboardRecentVoucher>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new DashboardRecentVoucher(
                reader.GetString(0),
                reader.GetString(1),
                ReadDate(reader, 2),
                reader.GetString(3),
                reader.GetDecimal(4),
                reader.GetString(5)));
        }

        return rows;
    }

    private static void AddDate(NpgsqlCommand command, string name, DateOnly value)
    {
        command.Parameters.Add(new NpgsqlParameter(name, NpgsqlDbType.Date) { Value = value });
    }

    private static void AddBCode(NpgsqlCommand command, string? bcode)
    {
        command.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Text)
        {
            Value = (object?)bcode ?? DBNull.Value
        });
    }

    private static DateOnly ReadDate(NpgsqlDataReader reader, int ordinal) =>
        reader.GetFieldValue<DateOnly>(ordinal);
}
