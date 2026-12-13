using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

public sealed class ItemRepository
{
    private readonly ConnectionFactory _factory;
    public ItemRepository(ConnectionFactory factory) { _factory=factory; }

    public async Task<(IReadOnlyList<ItemEntity> Items,int Total,int Filtered)> SearchAsync(
        int companyId, string? search, int start, int length, string? itemType, string? bcode)
    {
        await using var c=_factory.CreateConnection(); await c.OpenAsync();
        var filter="i.company_id=@companyId";
        if (!string.IsNullOrWhiteSpace(itemType))
            filter += " AND i.item_type=@itemType";
        if(!string.IsNullOrWhiteSpace(search))
            filter+=" AND (i.item_name ILIKE @search OR COALESCE(category.category_name,'') ILIKE @search OR COALESCE(i.hsn_sac_code,'') ILIKE @search)";
        var typeFilter = string.IsNullOrWhiteSpace(itemType) ? "" : " AND item_type=@itemType";
        await using var totalCmd=new NpgsqlCommand($"SELECT count(*) FROM tbl_item_master WHERE company_id=@companyId{typeFilter}",c);
        totalCmd.Parameters.AddWithValue("companyId",companyId);
        AddItemType(totalCmd, itemType);
        var total=Convert.ToInt32(await totalCmd.ExecuteScalarAsync());
        await using var filteredCmd=new NpgsqlCommand($"""
            SELECT count(*) FROM tbl_item_master i
            LEFT JOIN tbl_item_category category
              ON category.company_id=i.company_id AND category.category_id=i.category_id
            WHERE {filter}
            """,c);
        filteredCmd.Parameters.AddWithValue("companyId",companyId);
        AddItemType(filteredCmd, itemType);
        if(!string.IsNullOrWhiteSpace(search))filteredCmd.Parameters.AddWithValue("search",$"%{search.Trim()}%");
        var filtered=Convert.ToInt32(await filteredCmd.ExecuteScalarAsync());

        await using var cmd=new NpgsqlCommand($"""
            SELECT i.item_id,i.item_name,i.item_description,category.category_name,i.hsn_sac_code,
                   i.primary_unit,i.secondary_unit,i.conversion_factor,i.tax_rate_id,
                   t.tax_type_label,i.purchase_rate,i.sale_rate,i.opening_stock,i.reorder_level,i.is_active,
                   fn_get_stock_on(i.company_id,i.item_id,DATE '9999-12-31',@bcode),
                   i.item_type,i.category_id,i.subcategory_id,NULL::text,
                   i.opening_stock,i.opening_rate,i.gst_nature,i.primary_unit,i.primary_unit
            FROM tbl_item_master i
            LEFT JOIN acc_tax_rate_master t ON t.tax_rate_id=i.tax_rate_id
            LEFT JOIN tbl_item_category category
              ON category.company_id=i.company_id AND category.category_id=i.category_id
            WHERE {filter}
            ORDER BY i.item_name OFFSET @start LIMIT @length
            """,c);
        cmd.Parameters.AddWithValue("companyId",companyId);
        cmd.Parameters.AddWithValue("start",start);
        cmd.Parameters.AddWithValue("length",length>0?length:10);
        cmd.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Text)
            { Value = (object?)bcode ?? DBNull.Value });
        AddItemType(cmd, itemType);
        if(!string.IsNullOrWhiteSpace(search))cmd.Parameters.AddWithValue("search",$"%{search.Trim()}%");
        var items=new List<ItemEntity>(); await using var r=await cmd.ExecuteReaderAsync();
        while(await r.ReadAsync())items.Add(Map(r));
        return(items,total,filtered);
    }

    public async Task<ItemEntity?> GetAsync(int companyId,int itemId,string? itemType = null,string? bcode = null)
    {
        await using var c=_factory.CreateConnection(); await c.OpenAsync();
        await using var cmd=new NpgsqlCommand("""
            SELECT i.item_id,i.item_name,i.item_description,category.category_name,i.hsn_sac_code,
                   i.primary_unit,i.secondary_unit,i.conversion_factor,i.tax_rate_id,
                   t.tax_type_label,i.purchase_rate,i.sale_rate,i.opening_stock,i.reorder_level,i.is_active,
                   fn_get_stock_on(i.company_id,i.item_id,DATE '9999-12-31',@bcode),
                   i.item_type,i.category_id,i.subcategory_id,NULL::text,
                   i.opening_stock,i.opening_rate,i.gst_nature,
                   COALESCE(purchase_unit.unit_symbol,i.primary_unit),
                   COALESCE(sale_unit.unit_symbol,i.primary_unit)
            FROM tbl_item_master i
            LEFT JOIN acc_tax_rate_master t ON t.tax_rate_id=i.tax_rate_id
            LEFT JOIN tbl_unit_master purchase_unit
              ON purchase_unit.company_id=i.company_id
             AND purchase_unit.unit_id=COALESCE(i.purchase_rate_unit_id,i.primary_unit_id)
            LEFT JOIN tbl_unit_master sale_unit
              ON sale_unit.company_id=i.company_id
             AND sale_unit.unit_id=COALESCE(i.sale_rate_unit_id,i.primary_unit_id)
            LEFT JOIN tbl_item_category category
              ON category.company_id=i.company_id AND category.category_id=i.category_id
            WHERE i.company_id=@companyId AND i.item_id=@itemId
              AND (@itemType IS NULL OR i.item_type=@itemType)
            """,c);
        cmd.Parameters.AddWithValue("companyId",companyId);cmd.Parameters.AddWithValue("itemId",itemId);
        cmd.Parameters.Add(new NpgsqlParameter("itemType", NpgsqlDbType.Text)
            { Value = string.IsNullOrWhiteSpace(itemType) ? DBNull.Value : itemType });
        cmd.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Text)
            { Value = (object?)bcode ?? DBNull.Value });
        await using var r=await cmd.ExecuteReaderAsync();
        return await r.ReadAsync()?Map(r):null;
    }

    public async Task<IReadOnlyList<ItemUnitPackRecord>> GetUnitPacksAsync(int companyId, int itemId)
    {
        await using var c = _factory.CreateConnection();
        await c.OpenAsync();
        await using var cmd = new NpgsqlCommand("""
            SELECT pack.unit_id, u.unit_symbol, pack.base_qty, pack.sort_rank,
                   u.decimal_places, pack.is_default_sale_unit, pack.is_default_purchase_unit
              FROM tbl_item_unit_pack pack
              JOIN tbl_unit_master u
                ON u.company_id=pack.company_id AND u.unit_id=pack.unit_id
             WHERE pack.company_id=@companyId AND pack.item_id=@itemId
             ORDER BY pack.sort_rank, pack.base_qty, u.unit_symbol
            """, c);
        cmd.Parameters.AddWithValue("companyId", companyId);
        cmd.Parameters.AddWithValue("itemId", itemId);
        var rows = new List<ItemUnitPackRecord>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            rows.Add(new ItemUnitPackRecord(
                r.GetInt32(0), r.GetString(1), r.GetDecimal(2), r.GetInt32(3),
                r.GetInt16(4), r.GetBoolean(5), r.GetBoolean(6)));
        }
        return rows;
    }

    /// <summary>
    /// Gives an item that has no unit-pack rows the default packs (same rule as
    /// DBScript/14_step3_item_unit_packs.sql): with a secondary unit and conversion factor >= 1 the
    /// secondary unit is the base and the primary unit a pack of that many; otherwise the primary unit
    /// is the base. Billing needs these rows. Does nothing when the item already has packs.
    /// </summary>
    public async Task EnsureDefaultUnitPacksAsync(int companyId, int itemId)
    {
        await using var c = _factory.CreateConnection();
        await c.OpenAsync();
        await using var command = new NpgsqlCommand("""
            WITH item AS (
                SELECT i.company_id, i.item_id, i.primary_unit_id, i.secondary_unit_id,
                       i.conversion_factor AS factor, i.sale_rate_unit_id, i.purchase_rate_unit_id
                  FROM tbl_item_master i
                 WHERE i.company_id = @companyId AND i.item_id = @itemId
                   AND NOT EXISTS (SELECT 1 FROM tbl_item_unit_pack p
                                    WHERE p.company_id = i.company_id AND p.item_id = i.item_id)),
            packs AS (
                SELECT company_id, item_id, secondary_unit_id AS unit_id, 1::numeric AS base_qty, 1 AS sort_rank,
                       sale_rate_unit_id, purchase_rate_unit_id
                  FROM item WHERE secondary_unit_id IS NOT NULL AND factor >= 1
                UNION ALL
                SELECT company_id, item_id, primary_unit_id, factor, 20, sale_rate_unit_id, purchase_rate_unit_id
                  FROM item WHERE secondary_unit_id IS NOT NULL AND factor > 1
                UNION ALL
                SELECT company_id, item_id, primary_unit_id, 1, 1, sale_rate_unit_id, purchase_rate_unit_id
                  FROM item WHERE primary_unit_id IS NOT NULL
                                  AND NOT (secondary_unit_id IS NOT NULL AND factor >= 1)
                UNION ALL
                SELECT company_id, item_id, secondary_unit_id, round(1 / factor, 4), 20, sale_rate_unit_id, purchase_rate_unit_id
                  FROM item WHERE secondary_unit_id IS NOT NULL AND factor > 0 AND factor < 1)
            INSERT INTO tbl_item_unit_pack (
                company_id, item_id, unit_id, base_qty, sort_rank, is_default_sale_unit, is_default_purchase_unit)
            SELECT company_id, item_id, unit_id, base_qty, sort_rank,
                   COALESCE(sale_rate_unit_id = unit_id, FALSE) OR (sale_rate_unit_id IS NULL AND base_qty = 1),
                   COALESCE(purchase_rate_unit_id = unit_id, FALSE) OR (purchase_rate_unit_id IS NULL AND base_qty = 1)
              FROM packs
            ON CONFLICT (company_id, item_id, unit_id) DO NOTHING
            """, c);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("itemId", itemId);
        await command.ExecuteNonQueryAsync();
    }

    public async Task SaveUnitPacksAsync(
        int companyId, int itemId, IReadOnlyList<ItemUnitPackRecord> packs)
    {
        await using var c = _factory.CreateConnection();
        await c.OpenAsync();
        await using var t = await c.BeginTransactionAsync();
        await using var delete = new NpgsqlCommand(
            "DELETE FROM tbl_item_unit_pack WHERE company_id=@companyId AND item_id=@itemId", c, t);
        delete.Parameters.AddWithValue("companyId", companyId);
        delete.Parameters.AddWithValue("itemId", itemId);
        await delete.ExecuteNonQueryAsync();

        foreach (var pack in packs)
        {
            await using var insert = new NpgsqlCommand("""
                INSERT INTO tbl_item_unit_pack (
                    company_id,item_id,unit_id,base_qty,sort_rank,
                    is_default_sale_unit,is_default_purchase_unit)
                VALUES (
                    @companyId,@itemId,@unitId,@baseQty,@sortRank,
                    @saleDefault,@purchaseDefault)
                """, c, t);
            insert.Parameters.AddWithValue("companyId", companyId);
            insert.Parameters.AddWithValue("itemId", itemId);
            insert.Parameters.AddWithValue("unitId", pack.UnitId);
            insert.Parameters.AddWithValue("baseQty", pack.BaseQty);
            insert.Parameters.AddWithValue("sortRank", pack.SortRank);
            insert.Parameters.AddWithValue("saleDefault", pack.IsDefaultSaleUnit);
            insert.Parameters.AddWithValue("purchaseDefault", pack.IsDefaultPurchaseUnit);
            await insert.ExecuteNonQueryAsync();
        }
        await t.CommitAsync();
    }

    public async Task<IReadOnlyList<(int Id,string Name)>> TaxOptionsAsync(int companyId)
    {
        await using var c=_factory.CreateConnection();await c.OpenAsync();
        await using var cmd=new NpgsqlCommand("SELECT tax_rate_id,tax_type_label FROM acc_tax_rate_master WHERE company_id=@companyId AND is_active ORDER BY tax_type_label",c);
        cmd.Parameters.AddWithValue("companyId",companyId);
        var list=new List<(int,string)>();await using var r=await cmd.ExecuteReaderAsync();
        while(await r.ReadAsync())list.Add((r.GetInt32(0),r.GetString(1)));
        return list;
    }

    public async Task<int> UpsertAsync(int companyId,int userId,ItemEntity item)
    {
        await using var c=_factory.CreateConnection();await c.OpenAsync();
        await using var t=await c.BeginTransactionAsync();
        await SetAuditUserAsync(c,t,userId);
        await using var cmd=new NpgsqlCommand("""
            CALL usp_item_upd(
                @itemId,@companyId,@userId,@name,@description,@category,@hsn,
                @primaryUnit,@secondaryUnit,@conversion,@taxRateId,@purchaseRate,
                @saleRate,@openingStock,@reorderLevel,@isActive,@itemType,@categoryId,@subcategoryId,@gstNature)
            """,c,t);
        cmd.Parameters.AddWithValue("itemId", item.ItemId == 0 ? (object)DBNull.Value : item.ItemId);
        cmd.Parameters.AddWithValue("companyId",companyId);cmd.Parameters.AddWithValue("userId",userId);
        AddText(cmd,"name",item.Name);AddText(cmd,"description",item.Description);
        AddText(cmd,"category",item.Category);AddText(cmd,"hsn",item.Hsn);
        AddText(cmd,"primaryUnit",item.PrimaryUnit);AddText(cmd,"secondaryUnit",item.SecondaryUnit);
        cmd.Parameters.Add(new NpgsqlParameter("conversion",NpgsqlDbType.Numeric){Value=(object?)item.ConversionFactor??DBNull.Value});
        cmd.Parameters.Add(new NpgsqlParameter("taxRateId",NpgsqlDbType.Integer){Value=(object?)item.TaxRateId??DBNull.Value});
        cmd.Parameters.AddWithValue("purchaseRate",item.PurchaseRate);cmd.Parameters.AddWithValue("saleRate",item.SaleRate);
        cmd.Parameters.AddWithValue("openingStock",item.OpeningStock);cmd.Parameters.AddWithValue("reorderLevel",item.ReorderLevel);
        cmd.Parameters.AddWithValue("isActive",item.IsActive);
        cmd.Parameters.AddWithValue("itemType",item.ItemType);
        cmd.Parameters.Add(new NpgsqlParameter("categoryId",NpgsqlDbType.Integer)
            {Value=(object?)item.CategoryId??DBNull.Value});
        cmd.Parameters.Add(new NpgsqlParameter("subcategoryId",NpgsqlDbType.Integer)
            {Value=(object?)item.SubcategoryId??DBNull.Value});
        cmd.Parameters.AddWithValue("gstNature",(object?)item.Taxability??"TAXABLE");
        await cmd.ExecuteNonQueryAsync();
        await using var tallyCommand=new NpgsqlCommand("""
            UPDATE tbl_item_master
               SET stock_group_id=COALESCE(@categoryId,stock_group_id),
                   opening_rate=@openingRate,
                   purchase_rate_unit_id=COALESCE(
                       (SELECT unit_id FROM tbl_unit_master
                         WHERE company_id=@companyId
                           AND unit_symbol=@purchaseRateUnit
                           AND unit_symbol IN (@primaryUnit,@secondaryUnit)),
                       primary_unit_id),
                   sale_rate_unit_id=COALESCE(
                       (SELECT unit_id FROM tbl_unit_master
                         WHERE company_id=@companyId
                           AND unit_symbol=@saleRateUnit
                           AND unit_symbol IN (@primaryUnit,@secondaryUnit)),
                       primary_unit_id),
                   primary_unit_id=(SELECT unit_id FROM tbl_unit_master
                                     WHERE company_id=@companyId
                                       AND upper(unit_symbol)=upper(@primaryUnit)
                                       AND is_active),
                   secondary_unit_id=(SELECT unit_id FROM tbl_unit_master
                                       WHERE company_id=@companyId
                                         AND upper(unit_symbol)=upper(@secondaryUnit)
                                         AND is_active)
             WHERE company_id=@companyId AND item_name=@name
               AND (@purchaseRateUnit IS NULL OR EXISTS (
                   SELECT 1 FROM tbl_unit_master
                   WHERE company_id=@companyId
                     AND unit_symbol=@purchaseRateUnit
                     AND unit_symbol IN (@primaryUnit,@secondaryUnit)))
               AND (@saleRateUnit IS NULL OR EXISTS (
                   SELECT 1 FROM tbl_unit_master
                   WHERE company_id=@companyId
                     AND unit_symbol=@saleRateUnit
                     AND unit_symbol IN (@primaryUnit,@secondaryUnit)))
            """,c,t);
        tallyCommand.Parameters.AddWithValue("companyId",companyId);
        tallyCommand.Parameters.AddWithValue("name",item.Name);
        tallyCommand.Parameters.Add(new NpgsqlParameter("categoryId",NpgsqlDbType.Integer){Value=(object?)item.CategoryId??DBNull.Value});
        tallyCommand.Parameters.AddWithValue("openingRate",item.OpeningRate);
        tallyCommand.Parameters.AddWithValue("purchaseRateUnit",(object?)item.PurchaseRateUnit??DBNull.Value);
        tallyCommand.Parameters.AddWithValue("saleRateUnit",(object?)item.SaleRateUnit??DBNull.Value);
        tallyCommand.Parameters.AddWithValue("primaryUnit",item.PrimaryUnit);
        tallyCommand.Parameters.AddWithValue("secondaryUnit",(object?)item.SecondaryUnit??DBNull.Value);
        if (await tallyCommand.ExecuteNonQueryAsync() != 1)
            throw new ArgumentException("Purchase and selling units must match the item's stock or alternate unit.");
        await t.CommitAsync();
        await using var lookup=new NpgsqlCommand("SELECT item_id FROM tbl_item_master WHERE company_id=@companyId AND lower(item_name)=lower(@name)",c);
        lookup.Parameters.AddWithValue("companyId",companyId);lookup.Parameters.AddWithValue("name",item.Name);
        return Convert.ToInt32(await lookup.ExecuteScalarAsync());
    }

    public async Task SetOpeningStockAsync(int companyId,int userId,int itemId,DateTime date,decimal qty,decimal? rate,string? bcode)
    {
        await using var c=_factory.CreateConnection();await c.OpenAsync();
        await using var t=await c.BeginTransactionAsync();
        await SetAuditUserAsync(c,t,userId);
        await using var cmd=new NpgsqlCommand("CALL usp_opening_stock_ins(NULL,@companyId,@userId,@itemId,@date,@qty,@rate,@bcode)",c,t);
        cmd.Parameters.AddWithValue("companyId",companyId);cmd.Parameters.AddWithValue("userId",userId);
        cmd.Parameters.AddWithValue("itemId",itemId);cmd.Parameters.Add(new NpgsqlParameter("date",NpgsqlDbType.Date){Value=date.Date});
        cmd.Parameters.AddWithValue("qty",qty);cmd.Parameters.Add(new NpgsqlParameter("rate",NpgsqlDbType.Numeric){Value=(object?)rate??DBNull.Value});
        cmd.Parameters.Add(new NpgsqlParameter("bcode",NpgsqlDbType.Text){Value=(object?)bcode??DBNull.Value});
        await cmd.ExecuteNonQueryAsync();await t.CommitAsync();
    }

    public async Task AdjustStockAsync(int companyId,int userId,int itemId,DateTime date,decimal qty,decimal? rate,string? bcode)
    {
        await using var c=_factory.CreateConnection();await c.OpenAsync();
        await using var t=await c.BeginTransactionAsync();
        await SetAuditUserAsync(c,t,userId);
        await using var cmd=new NpgsqlCommand("CALL usp_stock_adjust_ins(NULL,@companyId,@userId,@itemId,@date,@qty,@rate,@bcode)",c,t);
        cmd.Parameters.AddWithValue("companyId",companyId);cmd.Parameters.AddWithValue("userId",userId);
        cmd.Parameters.AddWithValue("itemId",itemId);cmd.Parameters.Add(new NpgsqlParameter("date",NpgsqlDbType.Date){Value=date.Date});
        cmd.Parameters.AddWithValue("qty",qty);cmd.Parameters.Add(new NpgsqlParameter("rate",NpgsqlDbType.Numeric){Value=(object?)rate??DBNull.Value});
        cmd.Parameters.Add(new NpgsqlParameter("bcode",NpgsqlDbType.Text){Value=(object?)bcode??DBNull.Value});
        await cmd.ExecuteNonQueryAsync();await t.CommitAsync();
    }

    public async Task<IReadOnlyList<(DateTime Date,string? Voucher,string Type,decimal? InQty,decimal? OutQty,decimal Balance,decimal? Rate)>> StockRegisterAsync(
        int companyId,int itemId,DateTime from,DateTime to,string? bcode)
    {
        await using var c=_factory.CreateConnection();await c.OpenAsync();
        await using var cmd=new NpgsqlCommand("SELECT sr_date,sr_voucher_no,sr_type,sr_in,sr_out,sr_balance,sr_rate FROM fn_rpt_stock_register(@companyId,@itemId,@from,@to,@bcode)",c);
        cmd.Parameters.AddWithValue("companyId",companyId);cmd.Parameters.AddWithValue("itemId",itemId);
        cmd.Parameters.Add(new NpgsqlParameter("from",NpgsqlDbType.Date){Value=from.Date});
        cmd.Parameters.Add(new NpgsqlParameter("to",NpgsqlDbType.Date){Value=to.Date});
        cmd.Parameters.Add(new NpgsqlParameter("bcode",NpgsqlDbType.Text){Value=(object?)bcode??DBNull.Value});
        var list=new List<(DateTime,string?,string,decimal?,decimal?,decimal,decimal?)>();
        await using var r=await cmd.ExecuteReaderAsync();
        while(await r.ReadAsync())list.Add((r.GetDateTime(0),r.IsDBNull(1)?null:r.GetString(1),r.GetString(2),
            r.IsDBNull(3)?null:r.GetDecimal(3),r.IsDBNull(4)?null:r.GetDecimal(4),r.GetDecimal(5),r.IsDBNull(6)?null:r.GetDecimal(6)));
        return list;
    }

    private static ItemEntity Map(NpgsqlDataReader r)=>new(
        r.GetInt32(0),r.GetString(1),r.IsDBNull(2)?null:r.GetString(2),r.IsDBNull(3)?null:r.GetString(3),
        r.IsDBNull(4)?null:r.GetString(4),r.GetString(5),r.IsDBNull(6)?null:r.GetString(6),
        r.IsDBNull(7)?null:r.GetDecimal(7),r.IsDBNull(8)?null:r.GetInt32(8),r.IsDBNull(9)?null:r.GetString(9),
        r.GetDecimal(10),r.GetDecimal(11),r.IsDBNull(20)?r.GetDecimal(12):r.GetDecimal(20),r.GetDecimal(13),r.GetBoolean(14),r.GetDecimal(15),
        r.GetString(16),r.IsDBNull(17)?null:r.GetInt32(17),r.IsDBNull(18)?null:r.GetInt32(18),
        r.IsDBNull(19)?null:r.GetString(19),r.IsDBNull(21)?0:r.GetDecimal(21),
        r.IsDBNull(22)? "TAXABLE":r.GetString(22),
        r.IsDBNull(24)?r.GetString(5):r.GetString(24),
        r.IsDBNull(23)?r.GetString(5):r.GetString(23));
    private static void AddItemType(NpgsqlCommand cmd, string? itemType)
    {
        if (!string.IsNullOrWhiteSpace(itemType))
            cmd.Parameters.AddWithValue("itemType", itemType);
    }
    private static void AddText(NpgsqlCommand cmd,string name,string? value){cmd.Parameters.Add(new NpgsqlParameter(name,NpgsqlDbType.Text){Value=(object?)value??DBNull.Value});}
    private static async Task SetAuditUserAsync(NpgsqlConnection c,NpgsqlTransaction t,int userId)
    {
        await using var cmd=new NpgsqlCommand("SELECT set_config('app.user_id',@userId,true)",c,t);
        cmd.Parameters.AddWithValue("userId",userId.ToString());await cmd.ExecuteNonQueryAsync();
    }
}
