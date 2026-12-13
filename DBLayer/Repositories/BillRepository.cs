using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

public sealed class BillRepository
{
    private readonly ConnectionFactory _factory;

    public BillRepository(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<IReadOnlyList<BillParty>> GetPartiesAsync(int companyId, string billType)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        var sql = billType is "SALE" or "SALE_RETURN"
            ? """
              SELECT m.customer_id, m.customer_name, d.state_code, d.shipping_address
                FROM tbl_customer_master m
                LEFT JOIN tbl_customer_details d
                  ON d.customer_id=m.customer_id AND d.company_id=m.company_id
              WHERE m.company_id=@companyId AND m.is_active ORDER BY m.customer_name
              """
            : """
              SELECT m.vendor_id, m.vendor_name, d.state_code, d.address
                FROM tbl_vendor_master m
                LEFT JOIN tbl_vendor_details d
                  ON d.vendor_id=m.vendor_id AND d.company_id=m.company_id
              WHERE m.company_id=@companyId AND m.is_active ORDER BY m.vendor_name
              """;
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        var parties = new List<BillParty>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            parties.Add(new BillParty(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3)));
        }

        return parties;
    }

    public async Task<IReadOnlyList<BillReturnSourceRow>> GetReturnSourcesAsync(
        int companyId, string returnType, int partyId, string bcode)
    {
        var (originalType, partyColumn, partyNameColumn) = returnType switch
        {
            "SALE_RETURN" => ("SALE", "customer_id", "customer_name"),
            "PURCHASE_RETURN" => ("PURCHASE", "vendor_id", "vendor_name"),
            _ => throw new ArgumentException("Choose a sale or purchase return.", nameof(returnType))
        };
        var partyTable = originalType == "SALE" ? "tbl_customer_master" : "tbl_vendor_master";
        var sql = $"""
            SELECT v.voucher_id,v.voucher_no,v.voucher_date,p.{partyNameColumn},
                   v.transaction_amount,v.balance_due,v.is_interstate
              FROM tbl_voucher_master v
              JOIN {partyTable} p ON p.{partyColumn}=v.{partyColumn}
             WHERE v.company_id=@companyId AND v.bcode=@bcode AND v.voucher_type=@originalType
               AND v.voucher_status='POSTED' AND v.{partyColumn}=@partyId
               AND EXISTS (
                   SELECT 1
                     FROM tbl_voucher_item_details original_line
                    WHERE original_line.company_id=v.company_id
                      AND original_line.voucher_id=v.voucher_id
                      AND original_line.qty_primary>COALESCE((
                          SELECT SUM(return_line.qty_primary)
                            FROM tbl_voucher_item_details return_line
                            JOIN tbl_voucher_master returned_bill
                              ON returned_bill.voucher_id=return_line.voucher_id
                           WHERE returned_bill.company_id=v.company_id
                             AND returned_bill.original_voucher_id=v.voucher_id
                             AND returned_bill.voucher_type=@returnType
                             AND returned_bill.voucher_status='POSTED'
                             AND return_line.item_id=original_line.item_id
                      ),0)
               )
             ORDER BY v.voucher_date DESC,v.voucher_id DESC
            """;
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Varchar) { Value = bcode });
        command.Parameters.AddWithValue("originalType", originalType);
        command.Parameters.AddWithValue("returnType", returnType);
        command.Parameters.AddWithValue("partyId", partyId);
        var sources = new List<BillReturnSourceRow>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            sources.Add(new BillReturnSourceRow(
                reader.GetInt64(0), reader.GetString(1), reader.GetDateTime(2),
                reader.GetString(3), reader.GetDecimal(4), reader.GetDecimal(5), reader.GetBoolean(6)));
        }

        return sources;
    }

    public async Task<IReadOnlyList<BillReturnLineRow>> GetReturnLinesAsync(
        int companyId, string returnType, int partyId, long originalVoucherId, string bcode)
    {
        var (originalType, partyColumn) = returnType switch
        {
            "SALE_RETURN" => ("SALE", "customer_id"),
            "PURCHASE_RETURN" => ("PURCHASE", "vendor_id"),
            _ => throw new ArgumentException("Choose a sale or purchase return.", nameof(returnType))
        };
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"""
            WITH original_lines AS (
                SELECT d.item_id,SUM(d.qty_primary) AS quantity,
                       SUM(d.rate*d.qty_primary)/NULLIF(SUM(d.qty_primary),0) AS rate,
                       SUM(d.discount_amount) AS discount_amount,
                       AVG(d.cgst_rate) AS cgst_rate,AVG(d.sgst_rate) AS sgst_rate,
                       AVG(d.igst_rate) AS igst_rate
                  FROM tbl_voucher_item_details d
                 WHERE d.company_id=@companyId AND d.voucher_id=@originalVoucherId
                 GROUP BY d.item_id
            ), returned AS (
                SELECT d.item_id,SUM(d.qty_primary) AS quantity
                  FROM tbl_voucher_item_details d
                  JOIN tbl_voucher_master r ON r.voucher_id=d.voucher_id
                 WHERE r.company_id=@companyId AND r.original_voucher_id=@originalVoucherId
                   AND r.voucher_status='POSTED'
                 GROUP BY d.item_id
            )
            SELECT o.item_id,i.item_name,o.quantity-COALESCE(r.quantity,0),o.quantity,o.rate,
                   o.discount_amount,o.cgst_rate,o.sgst_rate,o.igst_rate,
                   COALESCE(primary_pack.base_qty,1)
              FROM original_lines o
              JOIN tbl_item_master i ON i.item_id=o.item_id AND i.company_id=@companyId
              LEFT JOIN tbl_item_unit_pack primary_pack
                ON primary_pack.company_id=i.company_id AND primary_pack.item_id=i.item_id
               AND primary_pack.unit_id=i.primary_unit_id
              LEFT JOIN returned r ON r.item_id=o.item_id
              JOIN tbl_voucher_master v ON v.voucher_id=@originalVoucherId
              WHERE v.company_id=@companyId AND v.bcode=@bcode AND v.{partyColumn}=@partyId
                AND v.voucher_type=@originalType
               AND v.voucher_status='POSTED'
               AND o.quantity>COALESCE(r.quantity,0)
             ORDER BY i.item_name
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("partyId", partyId);
        command.Parameters.AddWithValue("originalVoucherId", originalVoucherId);
        command.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Varchar) { Value = bcode });
        command.Parameters.AddWithValue("originalType", originalType);
        var lines = new List<BillReturnLineRow>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            lines.Add(new BillReturnLineRow(
                reader.GetInt32(0), reader.GetString(1), reader.GetDecimal(2), reader.GetDecimal(3),
                reader.GetDecimal(4), reader.GetDecimal(5), reader.GetDecimal(6), reader.GetDecimal(7),
                reader.GetDecimal(8), reader.GetDecimal(9)));
        }

        return lines;
    }

    public async Task<IReadOnlyList<BillItemUnitPack>> GetItemUnitPacksAsync(int companyId, int itemId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT pack.unit_id,u.unit_symbol,pack.base_qty,u.decimal_places
              FROM tbl_item_unit_pack pack
              JOIN tbl_unit_master u
                ON u.company_id=pack.company_id AND u.unit_id=pack.unit_id
             WHERE pack.company_id=@companyId AND pack.item_id=@itemId
             ORDER BY pack.base_qty DESC
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("itemId", itemId);
        var list = new List<BillItemUnitPack>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new BillItemUnitPack(
                reader.GetInt32(0), reader.GetString(1),
                reader.GetDecimal(2), reader.GetInt16(3)));
        }
        return list;
    }

    public async Task<IReadOnlyList<BillItem>> GetItemsAsync(
        int companyId, string? bcode, bool includeInactive = false)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT i.item_id, i.item_name, i.primary_unit, i.secondary_unit,
                   i.conversion_factor, i.sale_rate, i.purchase_rate,
                   fn_get_stock_on(i.company_id, i.item_id, DATE '9999-12-31', @bcode),
                   COALESCE(t.cgst_rate, 0), COALESCE(t.sgst_rate, 0),
                   COALESCE(sale_unit.unit_symbol,i.primary_unit),
                   COALESCE(t.igst_rate, 0),
                   COALESCE(purchase_unit.unit_symbol,i.primary_unit),
                   i.primary_unit_id,
                   i.secondary_unit_id,
                   COALESCE(primary_pack.base_qty,1),
                   secondary_pack.base_qty,
                   COALESCE(sale_rate_pack.base_qty,primary_pack.base_qty,1),
                   COALESCE(purchase_rate_pack.base_qty,primary_pack.base_qty,1)
              FROM tbl_item_master i
              LEFT JOIN acc_tax_rate_master t
                ON t.tax_rate_id = i.tax_rate_id AND t.company_id = i.company_id
              LEFT JOIN tbl_unit_master sale_unit
                ON sale_unit.company_id=i.company_id
               AND sale_unit.unit_id=COALESCE(i.sale_rate_unit_id,i.primary_unit_id)
              LEFT JOIN tbl_unit_master purchase_unit
                ON purchase_unit.company_id=i.company_id
               AND purchase_unit.unit_id=COALESCE(i.purchase_rate_unit_id,i.primary_unit_id)
              LEFT JOIN tbl_item_unit_pack primary_pack
                ON primary_pack.company_id=i.company_id AND primary_pack.item_id=i.item_id
               AND primary_pack.unit_id=i.primary_unit_id
              LEFT JOIN tbl_item_unit_pack secondary_pack
                ON secondary_pack.company_id=i.company_id AND secondary_pack.item_id=i.item_id
               AND secondary_pack.unit_id=i.secondary_unit_id
              LEFT JOIN tbl_item_unit_pack sale_rate_pack
                ON sale_rate_pack.company_id=i.company_id AND sale_rate_pack.item_id=i.item_id
               AND sale_rate_pack.unit_id=COALESCE(i.sale_rate_unit_id,i.primary_unit_id)
              LEFT JOIN tbl_item_unit_pack purchase_rate_pack
                ON purchase_rate_pack.company_id=i.company_id AND purchase_rate_pack.item_id=i.item_id
               AND purchase_rate_pack.unit_id=COALESCE(i.purchase_rate_unit_id,i.primary_unit_id)
             WHERE i.company_id=@companyId AND (i.is_active OR @includeInactive)
             ORDER BY i.item_name
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("includeInactive", includeInactive);
        command.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Text)
            { Value = (object?)bcode ?? DBNull.Value });
        var items = new List<BillItem>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            items.Add(new BillItem(
                reader.GetInt32(0), reader.GetString(1), reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetDecimal(4),
                reader.GetDecimal(5), reader.GetDecimal(6), reader.GetDecimal(7),
                reader.GetDecimal(8), reader.GetDecimal(9), reader.GetDecimal(11),
                reader.IsDBNull(10) ? reader.GetString(2) : reader.GetString(10),
                reader.IsDBNull(12) ? reader.GetString(2) : reader.GetString(12),
                reader.IsDBNull(13) ? null : reader.GetInt32(13),
                reader.IsDBNull(14) ? null : reader.GetInt32(14),
                reader.GetDecimal(15),
                reader.IsDBNull(16) ? null : reader.GetDecimal(16),
                reader.GetDecimal(17),
                reader.GetDecimal(18)));
        }

        return items;
    }

    public async Task<BillOptions> GetFormOptionsAsync(int companyId, string? bcode)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();

        var paymentModes = new List<BillLookup>();
        await using (var command = new NpgsqlCommand("""
            SELECT mode_id, mode_name, mode_type
              FROM tbl_payment_mode
             WHERE company_id=@companyId AND is_active
             ORDER BY display_order, mode_name
            """, connection))
        {
            command.Parameters.AddWithValue("companyId", companyId);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                paymentModes.Add(new BillLookup(reader.GetInt32(0), reader.GetString(1), false, reader.IsDBNull(2) ? null : reader.GetString(2)));
            }
        }

        var banks = new List<BillLookup>();
        await using (var command = new NpgsqlCommand("""
            SELECT account_id,
                   bank_name || CASE WHEN NULLIF(account_no, '') IS NULL THEN ''
                                     ELSE ' (' || account_no || ')' END,
                   is_default
              FROM acc_company_bank
              WHERE company_id=@companyId AND is_active
                AND (@bcode IS NULL OR bcode=@bcode)
             ORDER BY is_default DESC, bank_name
            """, connection))
        {
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Text)
                { Value = (object?)bcode ?? DBNull.Value });
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                banks.Add(new BillLookup(
                    reader.GetInt32(0), reader.GetString(1), reader.GetBoolean(2)));
            }
        }

        var vehicles = new List<BillLookup>();
        await using (var command = new NpgsqlCommand("""
            SELECT vehicle_id, vehicle_no
              FROM tbl_vehicle_master
             WHERE company_id=@companyId AND is_active
             ORDER BY vehicle_no
            """, connection))
        {
            command.Parameters.AddWithValue("companyId", companyId);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                vehicles.Add(new BillLookup(reader.GetInt32(0), reader.GetString(1)));
            }
        }

        string? companyStateCode;
        string? companyGstin;
        string? companyAddress;
        await using (var command = new NpgsqlCommand(
            """
            SELECT d.state_code, d.gstin_uin, c.address
              FROM tbl_company_profile c
              LEFT JOIN tbl_company_details d ON d.company_id=c.company_id
             WHERE c.company_id=@companyId
            """, connection))
        {
            command.Parameters.AddWithValue("companyId", companyId);
            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new InvalidOperationException($"Company {companyId} does not exist.");
            }

            companyStateCode = GetNullableString(reader, 0);
            companyGstin = GetNullableString(reader, 1);
            companyAddress = GetNullableString(reader, 2);
        }

        return new BillOptions(paymentModes, banks, vehicles, companyStateCode, companyGstin, companyAddress);
    }

    public Task<bool> IsActivePaymentModeAsync(int companyId, int id) =>
        IsActiveCompanyOptionAsync(
            "SELECT EXISTS (SELECT 1 FROM tbl_payment_mode WHERE company_id=@companyId AND mode_id=@id AND is_active)",
            companyId, id);

    public Task<bool> IsActiveBankAsync(int companyId, int id) =>
        IsActiveCompanyOptionAsync(
            "SELECT EXISTS (SELECT 1 FROM acc_company_bank WHERE company_id=@companyId AND account_id=@id AND is_active)",
            companyId, id);

    public Task<bool> IsActiveVehicleAsync(int companyId, int id) =>
        IsActiveCompanyOptionAsync(
            "SELECT EXISTS (SELECT 1 FROM tbl_vehicle_master WHERE company_id=@companyId AND vehicle_id=@id AND is_active)",
            companyId, id);

    private async Task<bool> IsActiveCompanyOptionAsync(string sql, int companyId, int id)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("id", id);
        return (bool)(await command.ExecuteScalarAsync() ?? false);
    }

    public async Task<(IReadOnlyList<BillRow> Rows, int Total, int Filtered)> SearchAsync(
        int companyId, string billType, string? search, int start, int length, string? bcode)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var totalCommand = new NpgsqlCommand("""
            SELECT count(*) FROM tbl_voucher_master
             WHERE company_id=@companyId AND voucher_type=@billType
               AND (@bcode IS NULL OR bcode=@bcode)
            """, connection);
        totalCommand.Parameters.AddWithValue("companyId", companyId);
        totalCommand.Parameters.AddWithValue("billType", billType);
        AddBranchCodeParameter(totalCommand, bcode);
        var total = Convert.ToInt32(await totalCommand.ExecuteScalarAsync());

        var filter = "v.company_id=@companyId AND v.voucher_type=@billType AND (@bcode IS NULL OR v.bcode=@bcode)";
        if (!string.IsNullOrWhiteSpace(search))
        {
            filter += " AND (v.voucher_no ILIKE @search OR COALESCE(c.customer_name,ven.vendor_name,'') ILIKE @search)";
        }

        await using var filteredCommand = new NpgsqlCommand($"""
            SELECT count(*)
              FROM tbl_voucher_master v
              LEFT JOIN tbl_customer_master c ON c.customer_id=v.customer_id
              LEFT JOIN tbl_vendor_master ven ON ven.vendor_id=v.vendor_id
             WHERE {filter}
            """, connection);
        AddListParameters(filteredCommand, companyId, billType, search, bcode);
        var filtered = Convert.ToInt32(await filteredCommand.ExecuteScalarAsync());

        await using var command = new NpgsqlCommand($"""
            SELECT v.voucher_id,v.voucher_no,v.voucher_date,
                   COALESCE(c.customer_name,ven.vendor_name,''),
                   v.voucher_status,v.taxable_amount,v.cgst_amount,v.sgst_amount,
                   v.igst_amount,v.transaction_amount
              FROM tbl_voucher_master v
              LEFT JOIN tbl_customer_master c ON c.customer_id=v.customer_id
              LEFT JOIN tbl_vendor_master ven ON ven.vendor_id=v.vendor_id
             WHERE {filter}
             ORDER BY v.voucher_date DESC,v.voucher_id DESC
             OFFSET @start LIMIT @length
            """, connection);
        AddListParameters(command, companyId, billType, search, bcode);
        command.Parameters.AddWithValue("start", Math.Max(0, start));
        command.Parameters.AddWithValue("length", length > 0 ? Math.Min(length, 100) : 10);
        var rows = new List<BillRow>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new BillRow(
                reader.GetInt64(0), reader.GetString(1), reader.GetDateTime(2),
                reader.GetString(3), reader.GetString(4), reader.GetDecimal(5),
                reader.GetDecimal(6), reader.GetDecimal(7), reader.GetDecimal(8),
                reader.GetDecimal(9)));
        }

        return (rows, total, filtered);
    }

    public async Task<BillPostResult> PostAsync(
        int companyId, int userId, string billType, DateTime date, int partyId,
        string subType, int? paymentModeId, int? bankAccountId, int? vehicleId,
        string? referenceNo, DateTime? referenceDate, string? narration,
        string itemsJson, string paymentSplitsJson, string dispatchJson, long? originalVoucherId,
        string? bcode)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await using (var auditCommand = new NpgsqlCommand(
                "SELECT set_config('app.user_id', @userId, true)", connection, transaction))
            {
                auditCommand.Parameters.AddWithValue("userId", userId.ToString());
                await auditCommand.ExecuteNonQueryAsync();
            }

            var procedureName = billType switch
            {
                "SALE" => "usp_sale_post",
                "PURCHASE" => "usp_purchase_post",
                "SALE_RETURN" => "usp_sale_return_post",
                "PURCHASE_RETURN" => "usp_purchase_return_post",
                _ => throw new ArgumentException("Choose a valid bill or return type.", nameof(billType))
            };
            await using var command = new NpgsqlCommand($"""
                CALL {procedureName}(
                    p_voucher_id => @voucherId,
                    p_company_id => @companyId,
                    p_user_id => @userId,
                    p_voucher_date => @voucherDate,
                    p_party_id => @partyId,
                    p_items => @items,
                    p_sub_type => @subType,
                    p_payment_mode_id => @paymentModeId,
                    p_bank_account_id => @bankAccountId,
                    p_vehicle_id => @vehicleId,
                    p_reference_no => @referenceNo,
                    p_reference_date => @referenceDate,
                    p_dispatch => @dispatch,
                    p_payment_splits => @paymentSplits,
                    p_original_voucher_id => @originalVoucherId,
                    p_bcode => @bcode,
                    p_narration => @narration)
                """, connection, transaction);
            command.Parameters.Add(new NpgsqlParameter("voucherId", NpgsqlDbType.Bigint) { Value = 0L });
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("userId", userId);
            command.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Text)
                { Value = (object?)bcode ?? DBNull.Value });
            command.Parameters.AddWithValue("billType", billType);
            command.Parameters.Add(new NpgsqlParameter("voucherDate", NpgsqlDbType.Date) { Value = date.Date });
            command.Parameters.AddWithValue("partyId", partyId);
            command.Parameters.Add(new NpgsqlParameter("items", NpgsqlDbType.Jsonb) { Value = itemsJson });
            command.Parameters.AddWithValue("subType", subType);
            command.Parameters.Add(new NpgsqlParameter("paymentModeId", NpgsqlDbType.Integer)
            {
                Value = (object?)paymentModeId ?? DBNull.Value
            });
            command.Parameters.Add(new NpgsqlParameter("bankAccountId", NpgsqlDbType.Integer)
            {
                Value = (object?)bankAccountId ?? DBNull.Value
            });
            command.Parameters.Add(new NpgsqlParameter("vehicleId", NpgsqlDbType.Integer)
            {
                Value = (object?)vehicleId ?? DBNull.Value
            });
            command.Parameters.AddWithValue("referenceNo", (object?)referenceNo ?? DBNull.Value);
            command.Parameters.Add(new NpgsqlParameter("dispatch", NpgsqlDbType.Jsonb) { Value = dispatchJson });
            command.Parameters.Add(new NpgsqlParameter("paymentSplits", NpgsqlDbType.Jsonb)
            {
                Value = paymentSplitsJson
            });
            command.Parameters.Add(new NpgsqlParameter("originalVoucherId", NpgsqlDbType.Bigint)
            {
                Value = (object?)originalVoucherId ?? DBNull.Value
            });
            command.Parameters.Add(new NpgsqlParameter("referenceDate", NpgsqlDbType.Date)
            {
                Value = referenceDate.HasValue ? referenceDate.Value.Date : DBNull.Value
            });
            command.Parameters.AddWithValue("narration", (object?)narration ?? DBNull.Value);

            long voucherId;
            await using (var reader = await command.ExecuteReaderAsync())
            {
                if (!await reader.ReadAsync())
                {
                    throw new InvalidOperationException("The billing procedure returned no voucher ID.");
                }

                voucherId = reader.GetInt64(0);
            }

            string voucherNumber;
            await using (var numberCommand = new NpgsqlCommand(
                "SELECT voucher_no FROM tbl_voucher_master WHERE company_id=@companyId AND voucher_id=@voucherId",
                connection, transaction))
            {
                numberCommand.Parameters.AddWithValue("companyId", companyId);
                numberCommand.Parameters.AddWithValue("voucherId", voucherId);
                voucherNumber = (string?)await numberCommand.ExecuteScalarAsync()
                    ?? throw new InvalidOperationException("The posted bill has no voucher number.");
            }

            await using (var consigneeCommand = new NpgsqlCommand("""
                UPDATE tbl_voucher_master
                   SET consignee_name=NULLIF(@dispatch->>'ship_to_name',''),
                       consignee_address=NULLIF(@dispatch->>'ship_to_addr',''),
                       consignee_gstin=NULLIF(@dispatch->>'ship_to_gstin',''),
                       consignee_state=NULLIF(@dispatch->>'ship_to_state','')
                 WHERE company_id=@companyId AND voucher_id=@voucherId
                """, connection, transaction))
            {
                consigneeCommand.Parameters.AddWithValue("companyId", companyId);
                consigneeCommand.Parameters.AddWithValue("voucherId", voucherId);
                consigneeCommand.Parameters.Add(new NpgsqlParameter("dispatch", NpgsqlDbType.Jsonb)
                {
                    Value = dispatchJson
                });
                if (await consigneeCommand.ExecuteNonQueryAsync() != 1)
                {
                    throw new InvalidOperationException("The consignee details were not saved with the bill.");
                }
            }

            await transaction.CommitAsync();
            return new BillPostResult(voucherId, voucherNumber);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> UpdateDispatchAsync(
        int companyId, long voucherId, string billType, string dispatchJson)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO tbl_bill_dispatch_eway (
                company_id, voucher_id, buyers_order_no, buyers_order_date,
                delivery_note_no, delivery_note_date, dispatch_doc_no, dispatched_through,
                lr_rr_no, lr_rr_date, destination, motor_vehicle_no, dispatch_remarks,
                bill_details_text, eway_bill_no, eway_doc_no, eway_mode_code,
                eway_generated_at, eway_generated_by_gstin, approx_distance_km, eway_valid_upto,
                supply_type, transaction_type, dispatch_from_addr, ship_to_addr,
                ship_to_name, ship_to_gstin, ship_to_pan, ship_to_state,
                transporter_id, transporter_name, transporter_doc_no, transporter_doc_date,
                eway_vehicle_no, from_place, cewb_no
            )
            SELECT @companyId, v.voucher_id,
                   @dispatch->>'buyers_order_no', (@dispatch->>'buyers_order_date')::DATE,
                   @dispatch->>'delivery_note_no', (@dispatch->>'delivery_note_date')::DATE,
                   @dispatch->>'dispatch_doc_no', @dispatch->>'dispatched_through',
                   @dispatch->>'lr_rr_no', (@dispatch->>'lr_rr_date')::DATE,
                   @dispatch->>'destination', @dispatch->>'motor_vehicle_no',
                   @dispatch->>'dispatch_remarks', @dispatch->>'bill_details_text',
                   @dispatch->>'eway_bill_no', @dispatch->>'eway_doc_no',
                   (@dispatch->>'eway_mode_code')::SMALLINT,
                   (@dispatch->>'eway_generated_at')::TIMESTAMP,
                   @dispatch->>'eway_generated_by_gstin',
                   (@dispatch->>'approx_distance_km')::INT,
                   (@dispatch->>'eway_valid_upto')::TIMESTAMP,
                   @dispatch->>'supply_type',
                   COALESCE(NULLIF(@dispatch->>'transaction_type',''), 'Regular'),
                   @dispatch->>'dispatch_from_addr', @dispatch->>'ship_to_addr',
                   @dispatch->>'ship_to_name', @dispatch->>'ship_to_gstin',
                   @dispatch->>'ship_to_pan', @dispatch->>'ship_to_state',
                   @dispatch->>'transporter_id', @dispatch->>'transporter_name',
                   @dispatch->>'transporter_doc_no', (@dispatch->>'transporter_doc_date')::DATE,
                   @dispatch->>'eway_vehicle_no', @dispatch->>'from_place',
                   @dispatch->>'cewb_no'
              FROM tbl_voucher_master v
             WHERE v.company_id=@companyId AND v.voucher_id=@voucherId
               AND v.voucher_type=@billType AND v.voucher_status='POSTED'
            ON CONFLICT (voucher_id) DO UPDATE SET
                company_id=EXCLUDED.company_id,
                buyers_order_no=EXCLUDED.buyers_order_no,
                buyers_order_date=EXCLUDED.buyers_order_date,
                delivery_note_no=EXCLUDED.delivery_note_no,
                delivery_note_date=EXCLUDED.delivery_note_date,
                dispatch_doc_no=EXCLUDED.dispatch_doc_no,
                dispatched_through=EXCLUDED.dispatched_through,
                lr_rr_no=EXCLUDED.lr_rr_no,
                lr_rr_date=EXCLUDED.lr_rr_date,
                destination=EXCLUDED.destination,
                motor_vehicle_no=EXCLUDED.motor_vehicle_no,
                dispatch_remarks=EXCLUDED.dispatch_remarks,
                bill_details_text=EXCLUDED.bill_details_text,
                eway_bill_no=EXCLUDED.eway_bill_no,
                eway_doc_no=EXCLUDED.eway_doc_no,
                eway_mode_code=EXCLUDED.eway_mode_code,
                eway_generated_at=EXCLUDED.eway_generated_at,
                eway_generated_by_gstin=EXCLUDED.eway_generated_by_gstin,
                approx_distance_km=EXCLUDED.approx_distance_km,
                eway_valid_upto=EXCLUDED.eway_valid_upto,
                supply_type=EXCLUDED.supply_type,
                transaction_type=EXCLUDED.transaction_type,
                dispatch_from_addr=EXCLUDED.dispatch_from_addr,
                ship_to_addr=EXCLUDED.ship_to_addr,
                ship_to_name=EXCLUDED.ship_to_name,
                ship_to_gstin=EXCLUDED.ship_to_gstin,
                ship_to_pan=EXCLUDED.ship_to_pan,
                ship_to_state=EXCLUDED.ship_to_state,
                transporter_id=EXCLUDED.transporter_id,
                transporter_name=EXCLUDED.transporter_name,
                transporter_doc_no=EXCLUDED.transporter_doc_no,
                transporter_doc_date=EXCLUDED.transporter_doc_date,
                eway_vehicle_no=EXCLUDED.eway_vehicle_no,
                from_place=EXCLUDED.from_place,
                cewb_no=EXCLUDED.cewb_no
            """, connection, transaction);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("voucherId", voucherId);
        command.Parameters.AddWithValue("billType", billType);
        command.Parameters.Add(new NpgsqlParameter("dispatch", NpgsqlDbType.Jsonb) { Value = dispatchJson });
        if (await command.ExecuteNonQueryAsync() != 1)
        {
            return false;
        }

        await using var consigneeCommand = new NpgsqlCommand("""
            UPDATE tbl_voucher_master
               SET consignee_name=NULLIF(@dispatch->>'ship_to_name',''),
                   consignee_address=NULLIF(@dispatch->>'ship_to_addr',''),
                   consignee_gstin=NULLIF(@dispatch->>'ship_to_gstin',''),
                   consignee_state=NULLIF(@dispatch->>'ship_to_state','')
             WHERE company_id=@companyId AND voucher_id=@voucherId
               AND voucher_type=@billType AND voucher_status='POSTED'
            """, connection, transaction);
        consigneeCommand.Parameters.AddWithValue("companyId", companyId);
        consigneeCommand.Parameters.AddWithValue("voucherId", voucherId);
        consigneeCommand.Parameters.AddWithValue("billType", billType);
        consigneeCommand.Parameters.Add(new NpgsqlParameter("dispatch", NpgsqlDbType.Jsonb)
        {
            Value = dispatchJson
        });
        if (await consigneeCommand.ExecuteNonQueryAsync() != 1)
        {
            return false;
        }

        await transaction.CommitAsync();
        return true;
    }

    public async Task<BillInvoice?> GetInvoiceAsync(int companyId, long voucherId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();

        var lines = new List<BillInvoiceLine>();

        await using var lineCommand = new NpgsqlCommand("""
            SELECT ld.sort_order,i.item_name,i.item_description,COALESCE(ld.hsn_sac_code,i.hsn_sac_code),
                   ld.qty_primary,COALESCE(ld.per_unit,i.primary_unit),ld.qty_secondary,i.secondary_unit,
                   NULL::numeric,NULL::text,ld.rate,ld.discount_amount,
                   ld.taxable_value,COALESCE(ld.gst_rate,0),
                   ld.cgst_amount,ld.sgst_amount,ld.igst_amount,ld.line_total
              FROM tbl_voucher_item_details ld
              JOIN tbl_item_master i ON i.item_id=ld.item_id
             WHERE ld.company_id=@companyId AND ld.voucher_id=@voucherId
             ORDER BY ld.sort_order
            """, connection);
        lineCommand.Parameters.AddWithValue("companyId", companyId);
        lineCommand.Parameters.AddWithValue("voucherId", voucherId);
        await using var lineReader = await lineCommand.ExecuteReaderAsync();
        while (await lineReader.ReadAsync())
        {
            lines.Add(new BillInvoiceLine(
                lineReader.GetInt32(0), lineReader.GetString(1), GetNullableString(lineReader, 2),
                GetNullableString(lineReader, 3), lineReader.GetDecimal(4), GetNullableString(lineReader, 5),
                lineReader.IsDBNull(6) ? null : lineReader.GetDecimal(6),
                GetNullableString(lineReader, 7), lineReader.GetDecimal(10), lineReader.GetDecimal(11),
                lineReader.GetDecimal(12), lineReader.GetDecimal(13), lineReader.GetDecimal(14),
                lineReader.GetDecimal(15), lineReader.GetDecimal(16), lineReader.GetDecimal(17)));
        }
        await lineReader.CloseAsync();

        await using var headerCommand = new NpgsqlCommand("""
            SELECT v.voucher_id,v.voucher_no,v.voucher_date,v.voucher_type,
                   COALESCE(v.voucher_sub_type,'BILL_OF_SUPPLY'),
                   c.company_name,c.address,cd.gstin_uin,cd.pan_no,cd.cin_no,cd.fssai_lic_no,
                   cd.state_name,c.company_mobile_no,c.company_email,NULL::text,
                   b.bank_name,b.account_no,b.ifsc_code,b.branch_name,b.upi_id,
                   COALESCE(cm.customer_name,vm.vendor_name,''),
                   COALESCE(cdparty.billing_address,vd.address,''),
                   COALESCE(cdparty.gstin_uin,vd.gstin_uin),COALESCE(cdparty.pan_no,vd.pan_no),
                   COALESCE(cdparty.state_name,vd.state_name),COALESCE(cdparty.state_code,vd.state_code),
                   v.consignee_name,v.consignee_address,v.consignee_gstin,v.consignee_state,
                   COALESCE(v.place_of_supply,''),v.reference_no,v.reference_date,v.terms_of_payment,
                   v.terms_of_delivery,NULL::text,NULL::text,NULL::date,
                   v.cheque_no,v.cheque_date,v.upi_transaction_ref,
                   d.buyers_order_no,d.buyers_order_date,d.delivery_note_no,d.delivery_note_date,
                   d.dispatch_doc_no,d.dispatched_through,d.destination,d.motor_vehicle_no,
                   d.eway_bill_no,d.eway_generated_at,d.eway_valid_upto,d.approx_distance_km,
                   d.supply_type,d.transaction_type,d.dispatch_from_addr,d.ship_to_addr,
                   d.transporter_name,d.transporter_doc_no,
                   v.taxable_amount,v.cgst_amount,v.sgst_amount,v.igst_amount,
                   v.round_off_amount,v.transaction_amount,
                   COALESCE(v.amount_in_words,fn_get_amount_words(v.transaction_amount)),v.remarks,
                   COALESCE(cd.authorised_signatory_name,c.company_owner_name),cd.state_code,
                   NULL::text,
                   d.lr_rr_no,d.lr_rr_date,d.eway_mode_code,d.eway_generated_by_gstin,
                   d.transporter_id,d.transporter_doc_date,d.eway_vehicle_no,d.from_place,d.cewb_no,
                   d.dispatch_remarks,d.bill_details_text,d.eway_qr_image,
                   fn_get_amount_words(v.cgst_amount+v.sgst_amount+v.igst_amount),d.eway_doc_no,
                   d.ship_to_pan
              FROM tbl_voucher_master v
              JOIN tbl_company_profile c ON c.company_id=v.company_id
              LEFT JOIN tbl_company_details cd ON cd.company_id=c.company_id
              LEFT JOIN LATERAL (
                  SELECT account_id,bank_name,account_no,ifsc_code,branch_name,upi_id
                    FROM acc_company_bank
                   WHERE company_id=v.company_id AND is_active
                   ORDER BY (account_id=v.bank_account_id) DESC,is_default DESC,account_id
                   LIMIT 1
              ) b ON TRUE
              LEFT JOIN tbl_customer_master cm ON cm.customer_id=v.customer_id
              LEFT JOIN tbl_customer_details cdparty ON cdparty.customer_id=cm.customer_id
              LEFT JOIN tbl_vendor_master vm ON vm.vendor_id=v.vendor_id
              LEFT JOIN tbl_vendor_details vd ON vd.vendor_id=vm.vendor_id
              LEFT JOIN tbl_bill_dispatch_eway d ON d.voucher_id=v.voucher_id
             WHERE v.company_id=@companyId AND v.voucher_id=@voucherId AND v.voucher_status='POSTED'
            """, connection);
        headerCommand.Parameters.AddWithValue("companyId", companyId);
        headerCommand.Parameters.AddWithValue("voucherId", voucherId);
        await using var headerReader = await headerCommand.ExecuteReaderAsync();
        if (!await headerReader.ReadAsync()) return null;

        return new BillInvoice(
            headerReader.GetInt64(0), headerReader.GetString(1), headerReader.GetDateTime(2),
            headerReader.GetString(3), headerReader.GetString(4),
            headerReader.GetString(5), GetNullableString(headerReader,6), GetNullableString(headerReader,7),
            GetNullableString(headerReader,8), GetNullableString(headerReader,9), GetNullableString(headerReader,10),
            GetNullableString(headerReader,11), GetNullableString(headerReader,12), GetNullableString(headerReader,13),
            GetNullableString(headerReader,15), GetNullableString(headerReader,16),
            GetNullableString(headerReader,17), GetNullableString(headerReader,18), GetNullableString(headerReader,19),
            headerReader.GetString(20), GetNullableString(headerReader,21), GetNullableString(headerReader,22),
            GetNullableString(headerReader,23), GetNullableString(headerReader,24), GetNullableString(headerReader,25),
            GetNullableString(headerReader,26), GetNullableString(headerReader,27), GetNullableString(headerReader,28),
            GetNullableString(headerReader,29), GetNullableString(headerReader,30) ?? "", GetNullableString(headerReader,31),
            GetNullableDate(headerReader,32), GetNullableString(headerReader,33),
            GetNullableString(headerReader,34),
            GetNullableString(headerReader,38), GetNullableDate(headerReader,39),
            GetNullableString(headerReader,40), GetNullableString(headerReader,41),
            GetNullableDate(headerReader,42), GetNullableString(headerReader,43),
            GetNullableDate(headerReader,44), GetNullableString(headerReader,45),
            GetNullableString(headerReader,46), GetNullableString(headerReader,47),
            GetNullableString(headerReader,48), GetNullableString(headerReader,49),
            GetNullableDate(headerReader,50), GetNullableDate(headerReader,51),
            headerReader.IsDBNull(52) ? null : (int?)headerReader.GetInt32(52),
            GetNullableString(headerReader,53), GetNullableString(headerReader,54),
            GetNullableString(headerReader,55), GetNullableString(headerReader,56),
            GetNullableString(headerReader,57), GetNullableString(headerReader,58),
            headerReader.GetDecimal(59), headerReader.GetDecimal(60), headerReader.GetDecimal(61),
            headerReader.GetDecimal(62), headerReader.GetDecimal(63), headerReader.GetDecimal(64),
            headerReader.GetString(65), GetNullableString(headerReader,66), lines,
            GetNullableString(headerReader,67), GetNullableString(headerReader,68),
            GetNullableString(headerReader,70),
            GetNullableDate(headerReader,71),
            headerReader.IsDBNull(72) ? null : headerReader.GetInt16(72),
            GetNullableString(headerReader,73), GetNullableString(headerReader,74),
            GetNullableDate(headerReader,75), GetNullableString(headerReader,76),
            GetNullableString(headerReader,77), GetNullableString(headerReader,78),
            GetNullableString(headerReader,79), GetNullableString(headerReader,80),
            headerReader.IsDBNull(81) ? null : (byte[])headerReader[81],
            GetNullableString(headerReader,82), GetNullableString(headerReader,83),
            GetNullableString(headerReader,84));
    }

    private static string? GetNullableString(NpgsqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static DateTime? GetNullableDate(NpgsqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);

    private static void AddListParameters(
        NpgsqlCommand command, int companyId, string billType, string? search, string? bcode)
    {
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("billType", billType);
        AddBranchCodeParameter(command, bcode);
        if (!string.IsNullOrWhiteSpace(search))
        {
            command.Parameters.AddWithValue("search", $"%{search.Trim()}%");
        }
    }

    private static void AddBranchCodeParameter(NpgsqlCommand command, string? bcode)
    {
        command.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Varchar)
        {
            Value = (object?)bcode ?? DBNull.Value
        });
    }
}
