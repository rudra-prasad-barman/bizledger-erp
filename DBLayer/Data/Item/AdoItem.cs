using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Data.Item;

public sealed class AdoItem : IAdoItem
{
    private readonly ConnectionFactory _factory;

    public AdoItem(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<IReadOnlyList<ItemCategoryRecord>> CategoriesAsync(int companyId)
    {
        const string sql = """
            SELECT category_id, category_name, is_active
              FROM tbl_item_category
             WHERE company_id = @companyId
             ORDER BY category_name
            """;
        var result = new List<ItemCategoryRecord>();
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(new ItemCategoryRecord(reader.GetInt32(0), reader.GetString(1), reader.GetBoolean(2)));
        }

        return result;
    }

    public async Task<IReadOnlyList<ItemSubcategoryRecord>> SubcategoriesAsync(int companyId)
    {
        const string sql = """
            SELECT s.subcategory_id, s.category_id, c.category_name,
                   s.subcategory_name, s.is_active
              FROM tbl_item_subcategory s
              JOIN tbl_item_category c
                ON c.company_id = s.company_id AND c.category_id = s.category_id
             WHERE s.company_id = @companyId
             ORDER BY c.category_name, s.subcategory_name
            """;
        var result = new List<ItemSubcategoryRecord>();
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(new ItemSubcategoryRecord(
                reader.GetInt32(0), reader.GetInt32(1), reader.GetString(2),
                reader.GetString(3), reader.GetBoolean(4)));
        }

        return result;
    }

    public Task<IReadOnlyList<ItemOptionRecord>> CategoryOptionsAsync(int companyId, int? selectedId) =>
        ReadOptionsAsync(
            """
            SELECT category_id, category_name
              FROM tbl_item_category
             WHERE company_id = @companyId AND (is_active OR category_id = @selectedId)
             ORDER BY category_name
            """,
            companyId,
            selectedId);

    public Task<IReadOnlyList<ItemOptionRecord>> SubcategoryOptionsAsync(
        int companyId, int? categoryId, int? selectedId) =>
        ReadOptionsAsync(
            """
            SELECT subcategory_id, subcategory_name
              FROM tbl_item_subcategory
             WHERE company_id = @companyId
               AND (@categoryId IS NULL OR category_id = @categoryId)
               AND (is_active OR subcategory_id = @selectedId)
             ORDER BY subcategory_name
            """,
            companyId,
            selectedId,
            categoryId);

    public async Task SaveCategoryAsync(int companyId, int userId, int? id, string name, bool isActive)
    {
        const string insertSql = """
            INSERT INTO tbl_item_category (company_id, category_name, is_active)
            VALUES (@companyId, @name, @isActive)
            """;
        const string updateSql = """
            UPDATE tbl_item_category
               SET category_name = @name, is_active = @isActive
             WHERE company_id = @companyId AND category_id = @id
            """;
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, userId);
            await using var command = new NpgsqlCommand(id.HasValue ? updateSql : insertSql, connection, transaction);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("name", name);
            command.Parameters.AddWithValue("isActive", isActive);
            if (id.HasValue)
            {
                command.Parameters.AddWithValue("id", id.Value);
            }

            var affected = await command.ExecuteNonQueryAsync();
            if (id.HasValue && affected == 0)
            {
                throw new InvalidOperationException("The selected category does not belong to this company.");
            }

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task SaveSubcategoryAsync(
        int companyId, int userId, int? id, int categoryId, string name, bool isActive)
    {
        const string insertSql = """
            INSERT INTO tbl_item_subcategory
                (company_id, category_id, subcategory_name, is_active)
            VALUES (@companyId, @categoryId, @name, @isActive)
            """;
        const string updateSql = """
            UPDATE tbl_item_subcategory
               SET category_id = @categoryId, subcategory_name = @name, is_active = @isActive
             WHERE company_id = @companyId AND subcategory_id = @id
            """;
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, userId);
            await using var categoryCommand = new NpgsqlCommand("""
                SELECT c.is_active
                  FROM tbl_item_category c
                 WHERE c.company_id = @companyId AND c.category_id = @categoryId
                """, connection, transaction);
            categoryCommand.Parameters.AddWithValue("companyId", companyId);
            categoryCommand.Parameters.AddWithValue("categoryId", categoryId);
            var categoryActive = await categoryCommand.ExecuteScalarAsync();
            if (categoryActive is null)
            {
                throw new InvalidOperationException("The selected category does not belong to this company.");
            }

            if (categoryActive is false && (!id.HasValue ||
                !await IsCurrentSubcategoryCategoryAsync(connection, transaction, companyId, id.Value, categoryId)))
            {
                throw new InvalidOperationException("Choose an active category.");
            }

            await using var command = new NpgsqlCommand(id.HasValue ? updateSql : insertSql, connection, transaction);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("categoryId", categoryId);
            command.Parameters.AddWithValue("name", name);
            command.Parameters.AddWithValue("isActive", isActive);
            if (id.HasValue)
            {
                command.Parameters.AddWithValue("id", id.Value);
            }

            var affected = await command.ExecuteNonQueryAsync();
            if (id.HasValue && affected == 0)
            {
                throw new InvalidOperationException("The selected subcategory does not belong to this company.");
            }

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<IReadOnlyList<ItemOptionRecord>> ItemOptionsAsync(int companyId, string itemType)
    {
        const string sql = """
            SELECT item_id, item_name
              FROM tbl_item_master
             WHERE company_id = @companyId AND item_type = @itemType AND is_active
             ORDER BY item_name
            """;
        var result = new List<ItemOptionRecord>();
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("itemType", itemType);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(new ItemOptionRecord(reader.GetInt32(0), reader.GetString(1)));
        }

        return result;
    }

    public async Task<IReadOnlyList<ProductRawMaterialMapRecord>> ProductRawMaterialMapsAsync(int companyId)
    {
        const string sql = """
            SELECT m.map_id, m.product_item_id, p.item_name,
                   m.raw_item_id, r.item_name, m.qty_per_unit
              FROM tbl_product_raw_material_map m
              JOIN tbl_item_master p
                ON p.company_id = m.company_id AND p.item_id = m.product_item_id
              JOIN tbl_item_master r
                ON r.company_id = m.company_id AND r.item_id = m.raw_item_id
             WHERE m.company_id = @companyId
             ORDER BY p.item_name, r.item_name
            """;
        var result = new List<ProductRawMaterialMapRecord>();
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(new ProductRawMaterialMapRecord(
                reader.GetInt64(0), reader.GetInt32(1), reader.GetString(2),
                reader.GetInt32(3), reader.GetString(4), reader.GetDecimal(5)));
        }

        return result;
    }

    public async Task SaveProductRawMaterialMapAsync(
        int companyId, int userId, long? id, int productId, int rawMaterialId, decimal quantityPerUnit)
    {
        const string insertSql = """
            INSERT INTO tbl_product_raw_material_map
                (company_id, product_item_id, raw_item_id, qty_per_unit, created_by)
            VALUES (@companyId, @productId, @rawMaterialId, @quantity, @userId)
            """;
        const string updateSql = """
            UPDATE tbl_product_raw_material_map
               SET product_item_id = @productId, raw_item_id = @rawMaterialId,
                   qty_per_unit = @quantity
             WHERE company_id = @companyId AND map_id = @id
            """;
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, userId);
            await ValidateMappedItemAsync(connection, transaction, companyId, productId, "PRODUCT");
            await ValidateMappedItemAsync(connection, transaction, companyId, rawMaterialId, "RAW_MATERIAL");
            await using var command = new NpgsqlCommand(id.HasValue ? updateSql : insertSql, connection, transaction);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("productId", productId);
            command.Parameters.AddWithValue("rawMaterialId", rawMaterialId);
            command.Parameters.AddWithValue("quantity", quantityPerUnit);
            if (id.HasValue)
            {
                command.Parameters.AddWithValue("id", id.Value);
            }
            else
            {
                command.Parameters.AddWithValue("userId", userId);
            }

            var affected = await command.ExecuteNonQueryAsync();
            if (id.HasValue && affected == 0)
            {
                throw new InvalidOperationException("The selected product-material mapping does not belong to this company.");
            }

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<IReadOnlyList<CompanyJarStockRecord>> CompanyJarStockAsync(int companyId)
    {
        const string sql = """
            WITH balances AS (
                SELECT s.jar_stock_id, s.item_id, i.item_name, s.tran_date,
                       s.qty_in, s.qty_out, s.remarks,
                       SUM(s.qty_in - s.qty_out) OVER (
                           PARTITION BY s.item_id ORDER BY s.tran_date, s.jar_stock_id
                           ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW) AS balance
                  FROM tbl_company_jar_stock s
                  JOIN tbl_item_master i
                    ON i.company_id = s.company_id AND i.item_id = s.item_id
                 WHERE s.company_id = @companyId
            )
            SELECT jar_stock_id, item_id, item_name, tran_date, qty_in, qty_out, balance, remarks
              FROM balances
             ORDER BY tran_date DESC, jar_stock_id DESC
            """;
        var result = new List<CompanyJarStockRecord>();
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(new CompanyJarStockRecord(
                reader.GetInt64(0), reader.GetInt32(1), reader.GetString(2), reader.GetDateTime(3),
                reader.GetDecimal(4), reader.GetDecimal(5), reader.GetDecimal(6),
                reader.IsDBNull(7) ? null : reader.GetString(7)));
        }

        return result;
    }

    public async Task SaveCompanyJarStockAsync(
        int companyId, int userId, int itemId, DateTime date, string direction, decimal quantity, string? remarks)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, userId);
            await using var itemLock = new NpgsqlCommand("""
                SELECT item_id
                  FROM tbl_item_master
                 WHERE company_id = @companyId AND item_id = @itemId AND is_active
                 FOR UPDATE
                """, connection, transaction);
            itemLock.Parameters.AddWithValue("companyId", companyId);
            itemLock.Parameters.AddWithValue("itemId", itemId);
            if (await itemLock.ExecuteScalarAsync() is null)
            {
                throw new InvalidOperationException("The selected active item does not belong to this company.");
            }

            if (direction == "OUT")
            {
                await using var balanceCommand = new NpgsqlCommand("""
                    SELECT COALESCE(SUM(qty_in - qty_out), 0)
                      FROM tbl_company_jar_stock
                     WHERE company_id = @companyId AND item_id = @itemId
                    """, connection, transaction);
                balanceCommand.Parameters.AddWithValue("companyId", companyId);
                balanceCommand.Parameters.AddWithValue("itemId", itemId);
                var balance = Convert.ToDecimal(await balanceCommand.ExecuteScalarAsync());
                if (quantity > balance)
                {
                    throw new InvalidOperationException("Jar stock out quantity cannot exceed the available balance.");
                }
            }

            await using var insert = new NpgsqlCommand("""
                INSERT INTO tbl_company_jar_stock
                    (company_id, item_id, tran_date, qty_in, qty_out, remarks, created_by)
                VALUES
                    (@companyId, @itemId, @date, @qtyIn, @qtyOut, @remarks, @userId)
                """, connection, transaction);
            insert.Parameters.AddWithValue("companyId", companyId);
            insert.Parameters.AddWithValue("itemId", itemId);
            insert.Parameters.Add(new NpgsqlParameter("date", NpgsqlDbType.Date) { Value = date.Date });
            insert.Parameters.AddWithValue("qtyIn", direction == "IN" ? quantity : 0m);
            insert.Parameters.AddWithValue("qtyOut", direction == "OUT" ? quantity : 0m);
            insert.Parameters.Add(new NpgsqlParameter("remarks", NpgsqlDbType.Text)
                { Value = (object?)remarks ?? DBNull.Value });
            insert.Parameters.AddWithValue("userId", userId);
            await insert.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private async Task<IReadOnlyList<ItemOptionRecord>> ReadOptionsAsync(
        string sql, int companyId, int? selectedId, int? categoryId = null)
    {
        var result = new List<ItemOptionRecord>();
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.Add(new NpgsqlParameter("selectedId", NpgsqlDbType.Integer)
            { Value = (object?)selectedId ?? DBNull.Value });
        if (sql.Contains("@categoryId", StringComparison.Ordinal))
        {
            command.Parameters.Add(new NpgsqlParameter("categoryId", NpgsqlDbType.Integer)
                { Value = (object?)categoryId ?? DBNull.Value });
        }

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(new ItemOptionRecord(reader.GetInt32(0), reader.GetString(1)));
        }

        return result;
    }

    private static async Task<bool> IsCurrentSubcategoryCategoryAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, int companyId, int id, int categoryId)
    {
        await using var command = new NpgsqlCommand("""
            SELECT EXISTS (
                SELECT 1 FROM tbl_item_subcategory
                 WHERE company_id = @companyId AND subcategory_id = @id AND category_id = @categoryId)
            """, connection, transaction);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("categoryId", categoryId);
        return (bool)(await command.ExecuteScalarAsync() ?? false);
    }

    private static async Task ValidateMappedItemAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, int companyId, int itemId, string itemType)
    {
        await using var command = new NpgsqlCommand("""
            SELECT 1 FROM tbl_item_master
             WHERE company_id = @companyId AND item_id = @itemId
               AND item_type = @itemType AND is_active
            """, connection, transaction);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("itemId", itemId);
        command.Parameters.AddWithValue("itemType", itemType);
        if (await command.ExecuteScalarAsync() is null)
        {
            throw new InvalidOperationException($"The selected active {itemType.Replace('_', ' ').ToLowerInvariant()} does not belong to this company.");
        }
    }

    private static async Task SetAuditUserAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, int userId)
    {
        await using var command = new NpgsqlCommand("SELECT set_config('app.user_id', @userId, true)", connection, transaction);
        command.Parameters.AddWithValue("userId", userId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync();
    }
}
