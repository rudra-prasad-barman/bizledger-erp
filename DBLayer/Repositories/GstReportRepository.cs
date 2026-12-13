using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

public sealed class GstReportRepository
{
    private readonly ConnectionFactory _factory;

    public GstReportRepository(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public Task<IReadOnlyList<GstInvoiceRecord>> GetSalesAsync(
        int companyId, DateTime from, DateTime to, bool b2b) =>
        ReadInvoicesAsync(companyId, from, to, b2b);

    public Task<IReadOnlyList<GstInvoiceRecord>> GetPurchasesAsync(
        int companyId, DateTime from, DateTime to) =>
        ReadInvoicesAsync(companyId, from, to, null);

    public async Task<IReadOnlyList<GstHsnRecord>> GetSalesHsnAsync(
        int companyId, DateTime from, DateTime to)
    {
        const string sql = """
            SELECT d.gst_nature, COALESCE(i.hsn_sac_code,'NA'), i.item_name, i.primary_unit,
                   SUM(CASE WHEN v.voucher_type='SALE_RETURN' THEN -d.qty_primary ELSE d.qty_primary END)
                       / COALESCE(NULLIF(primary_pack.base_qty,0),1),
                   SUM(CASE WHEN v.voucher_type='SALE_RETURN' THEN -d.taxable_value ELSE d.taxable_value END),
                   SUM(CASE WHEN v.voucher_type='SALE_RETURN' THEN -d.cgst_amount ELSE d.cgst_amount END),
                   SUM(CASE WHEN v.voucher_type='SALE_RETURN' THEN -d.sgst_amount ELSE d.sgst_amount END),
                   SUM(CASE WHEN v.voucher_type='SALE_RETURN' THEN -d.igst_amount ELSE d.igst_amount END)
              FROM tbl_voucher_item_details d
              JOIN tbl_voucher_master v ON v.voucher_id=d.voucher_id
              JOIN tbl_item_master i ON i.item_id=d.item_id
              LEFT JOIN tbl_item_unit_pack primary_pack
                ON primary_pack.company_id=i.company_id
               AND primary_pack.item_id=i.item_id
               AND primary_pack.unit_id=i.primary_unit_id
             WHERE v.company_id=@companyId AND v.voucher_status='POSTED'
               AND v.voucher_type IN ('SALE','SALE_RETURN')
               AND v.voucher_date BETWEEN @from AND @to
             GROUP BY d.gst_nature,i.hsn_sac_code,i.item_name,i.primary_unit,primary_pack.base_qty
             ORDER BY d.gst_nature,i.hsn_sac_code,i.item_name
            """;
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = CreateDateCommand(connection, sql, companyId, from, to);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<GstHsnRecord>();
        while (await reader.ReadAsync())
        {
            rows.Add(new GstHsnRecord(
                reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
                reader.GetDecimal(4), reader.GetDecimal(5), reader.GetDecimal(6),
                reader.GetDecimal(7), reader.GetDecimal(8)));
        }

        return rows;
    }

    public async Task<GstSummaryRecord> GetSummaryAsync(int companyId, DateTime from, DateTime to)
    {
        const string sql = """
            WITH totals AS (
                SELECT CASE
                           WHEN v.voucher_type IN ('SALE','SALE_RETURN') THEN 'SALE'
                           ELSE 'PURCHASE'
                       END AS direction,
                       CASE WHEN v.voucher_type IN ('SALE_RETURN','PURCHASE_RETURN')
                            THEN -1 ELSE 1 END AS sign,
                       d.gst_nature,
                       d.taxable_value,d.cgst_amount,d.sgst_amount,d.igst_amount
                  FROM tbl_voucher_item_details d
                  JOIN tbl_voucher_master v ON v.voucher_id=d.voucher_id
                  JOIN tbl_item_master i ON i.company_id=d.company_id AND i.item_id=d.item_id
                 WHERE v.company_id=@companyId AND v.voucher_status='POSTED'
                   AND v.voucher_type IN ('SALE','SALE_RETURN','PURCHASE','PURCHASE_RETURN')
                   AND v.voucher_date BETWEEN @from AND @to
            )
            SELECT
              COALESCE(SUM(sign*taxable_value) FILTER (WHERE direction='SALE' AND gst_nature='TAXABLE'),0),
              COALESCE(SUM(sign*cgst_amount) FILTER (WHERE direction='SALE'),0),
              COALESCE(SUM(sign*sgst_amount) FILTER (WHERE direction='SALE'),0),
              COALESCE(SUM(sign*igst_amount) FILTER (WHERE direction='SALE'),0),
              COALESCE(SUM(sign*taxable_value) FILTER (WHERE direction='PURCHASE' AND gst_nature='TAXABLE'),0),
              COALESCE(SUM(sign*cgst_amount) FILTER (WHERE direction='PURCHASE'),0),
              COALESCE(SUM(sign*sgst_amount) FILTER (WHERE direction='PURCHASE'),0),
              COALESCE(SUM(sign*igst_amount) FILTER (WHERE direction='PURCHASE'),0)
              FROM totals
            """;
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = CreateDateCommand(connection, sql, companyId, from, to);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            throw new InvalidOperationException("GST summary query returned no result.");
        }

        return new GstSummaryRecord(
            reader.GetDecimal(0), reader.GetDecimal(1), reader.GetDecimal(2), reader.GetDecimal(3),
            reader.GetDecimal(4), reader.GetDecimal(5), reader.GetDecimal(6), reader.GetDecimal(7));
    }

    public async Task<IReadOnlyList<GstSupplyRecord>> GetSupplyBreakdownAsync(
        int companyId, DateTime from, DateTime to, string billType)
    {
        var voucherTypes = billType switch
        {
            "SALE" => "('SALE','SALE_RETURN')",
            "PURCHASE" => "('PURCHASE','PURCHASE_RETURN')",
            _ => throw new ArgumentException("Choose a sale or purchase report.", nameof(billType))
        };
        var sql = $"""
            SELECT d.gst_nature,
                   COALESCE(SUM(CASE WHEN v.voucher_type IN ('SALE_RETURN','PURCHASE_RETURN')
                                     THEN -d.taxable_value ELSE d.taxable_value END),0),
                   COALESCE(SUM(CASE WHEN v.voucher_type IN ('SALE_RETURN','PURCHASE_RETURN')
                                     THEN -d.cgst_amount ELSE d.cgst_amount END),0),
                   COALESCE(SUM(CASE WHEN v.voucher_type IN ('SALE_RETURN','PURCHASE_RETURN')
                                     THEN -d.sgst_amount ELSE d.sgst_amount END),0),
                   COALESCE(SUM(CASE WHEN v.voucher_type IN ('SALE_RETURN','PURCHASE_RETURN')
                                     THEN -d.igst_amount ELSE d.igst_amount END),0)
              FROM tbl_voucher_item_details d
              JOIN tbl_voucher_master v ON v.voucher_id=d.voucher_id
              JOIN tbl_item_master i ON i.company_id=d.company_id AND i.item_id=d.item_id
             WHERE v.company_id=@companyId AND v.voucher_status='POSTED'
               AND v.voucher_type IN {voucherTypes}
               AND v.voucher_date BETWEEN @from AND @to
             GROUP BY d.gst_nature
             ORDER BY d.gst_nature
            """;
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = CreateDateCommand(connection, sql, companyId, from, to);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<GstSupplyRecord>();
        while (await reader.ReadAsync())
        {
            rows.Add(new GstSupplyRecord(
                reader.GetString(0), reader.GetDecimal(1), reader.GetDecimal(2),
                reader.GetDecimal(3), reader.GetDecimal(4)));
        }

        return rows;
    }

    private async Task<IReadOnlyList<GstInvoiceRecord>> ReadInvoicesAsync(
        int companyId, DateTime from, DateTime to, bool? b2b)
    {
        var partyJoin = b2b.HasValue
            ? """
              JOIN tbl_customer_master c ON c.customer_id=v.customer_id
              LEFT JOIN tbl_customer_details cd ON cd.customer_id=c.customer_id
              """
            : """
              JOIN tbl_vendor_master p ON p.vendor_id=v.vendor_id
              LEFT JOIN tbl_vendor_details pd ON pd.vendor_id=p.vendor_id
              """;
        var partyName = b2b.HasValue ? "c.customer_name" : "p.vendor_name";
        var gstin = b2b.HasValue ? "cd.gstin_uin" : "pd.gstin_uin";
        var voucherTypes = b2b.HasValue ? "('SALE','SALE_RETURN')" : "('PURCHASE','PURCHASE_RETURN')";
        var filter = b2b.HasValue
            ? "AND ((@b2b AND cd.gstin_uin IS NOT NULL) OR (NOT @b2b AND cd.gstin_uin IS NULL))"
            : "";
        var sql = $"""
            SELECT v.voucher_no::TEXT,v.voucher_date,{partyName}::TEXT,{gstin}::TEXT,
                   v.place_of_supply::TEXT,v.voucher_type,
                   (CASE WHEN v.voucher_type IN ('SALE_RETURN','PURCHASE_RETURN') THEN -1 ELSE 1 END)
                     * COALESCE(v.taxable_amount,0),
                   (CASE WHEN v.voucher_type IN ('SALE_RETURN','PURCHASE_RETURN') THEN -1 ELSE 1 END)
                     * COALESCE(v.cgst_amount,0),
                   (CASE WHEN v.voucher_type IN ('SALE_RETURN','PURCHASE_RETURN') THEN -1 ELSE 1 END)
                     * COALESCE(v.sgst_amount,0),
                   (CASE WHEN v.voucher_type IN ('SALE_RETURN','PURCHASE_RETURN') THEN -1 ELSE 1 END)
                     * COALESCE(v.igst_amount,0),
                   (CASE WHEN v.voucher_type IN ('SALE_RETURN','PURCHASE_RETURN') THEN -1 ELSE 1 END)
                     * COALESCE(v.transaction_amount,0)
              FROM tbl_voucher_master v
              {partyJoin}
             WHERE v.company_id=@companyId AND v.voucher_status='POSTED'
               AND v.voucher_type IN {voucherTypes}
               AND v.voucher_date BETWEEN @from AND @to
               {filter}
             ORDER BY v.voucher_date,v.voucher_no
            """;
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = CreateDateCommand(connection, sql, companyId, from, to);
        if (b2b.HasValue)
        {
            command.Parameters.AddWithValue("b2b", b2b.Value);
        }

        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<GstInvoiceRecord>();
        while (await reader.ReadAsync())
        {
            rows.Add(new GstInvoiceRecord(
                reader.GetString(0), reader.GetDateTime(1), reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4), reader.GetString(5),
                reader.GetDecimal(6), reader.GetDecimal(7), reader.GetDecimal(8),
                reader.GetDecimal(9), reader.GetDecimal(10)));
        }

        return rows;
    }

    private static NpgsqlCommand CreateDateCommand(
        NpgsqlConnection connection, string sql, int companyId, DateTime from, DateTime to)
    {
        var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.Add(new NpgsqlParameter("from", NpgsqlDbType.Date) { Value = from.Date });
        command.Parameters.Add(new NpgsqlParameter("to", NpgsqlDbType.Date) { Value = to.Date });
        return command;
    }
}
