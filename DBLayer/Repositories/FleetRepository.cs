using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

public sealed class FleetRepository
{
    private readonly ConnectionFactory _factory;

    public FleetRepository(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task<(IReadOnlyList<Vehicle> Rows, int Total, int Filtered)> SearchVehiclesAsync(
        int companyId, string? search, int start, int length, bool complianceOnly = false)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        var baseFilter = "company_id=@companyId";
        if (complianceOnly)
        {
            baseFilter += """
                 AND (insurance_expiry <= CURRENT_DATE + 60
                   OR permit_expiry <= CURRENT_DATE + 60
                   OR fitness_expiry <= CURRENT_DATE + 60
                   OR puc_expiry <= CURRENT_DATE + 60)
                """;
        }
        var filter = baseFilter;
        if (!string.IsNullOrWhiteSpace(search))
        {
            filter += " AND (vehicle_no ILIKE @search OR COALESCE(vehicle_model,'') ILIKE @search OR COALESCE(owner_name,'') ILIKE @search)";
        }

        await using var totalCommand = new NpgsqlCommand(
            $"SELECT count(*) FROM tbl_vehicle_master WHERE {baseFilter}", connection);
        totalCommand.Parameters.AddWithValue("companyId", companyId);
        var total = Convert.ToInt32(await totalCommand.ExecuteScalarAsync());

        await using var filteredCommand = new NpgsqlCommand(
            $"SELECT count(*) FROM tbl_vehicle_master WHERE {filter}", connection);
        AddSearchParameters(filteredCommand, companyId, search);
        var filtered = Convert.ToInt32(await filteredCommand.ExecuteScalarAsync());

        await using var command = new NpgsqlCommand($"""
            SELECT vehicle_id,vehicle_no,vehicle_model,owner_name,
                   insurance_expiry,permit_expiry,fitness_expiry,puc_expiry,is_active
              FROM tbl_vehicle_master
             WHERE {filter}
             ORDER BY vehicle_no
             OFFSET @start LIMIT @length
            """, connection);
        AddSearchParameters(command, companyId, search);
        command.Parameters.AddWithValue("start", Math.Max(0, start));
        command.Parameters.AddWithValue("length", length > 0 ? Math.Min(length, 100) : 10);
        var rows = new List<Vehicle>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(MapVehicle(reader));
        }

        return (rows, total, filtered);
    }

    public async Task<Vehicle?> GetVehicleAsync(int companyId, int vehicleId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT vehicle_id,vehicle_no,vehicle_model,owner_name,
                   insurance_expiry,permit_expiry,fitness_expiry,puc_expiry,is_active
              FROM tbl_vehicle_master
             WHERE company_id=@companyId AND vehicle_id=@vehicleId
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("vehicleId", vehicleId);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapVehicle(reader) : null;
    }

    public async Task<int> UpsertVehicleAsync(int companyId, int userId, Vehicle vehicle)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, userId);
            await using var command = new NpgsqlCommand("""
                CALL usp_vehicle_upd(
                    @vehicleId,@companyId,@userId,@vehicleNo,@model,@owner,
                    @insuranceExpiry,@permitExpiry,@fitnessExpiry,@pucExpiry,@isActive)
                """, connection, transaction);
            command.Parameters.Add(new NpgsqlParameter("vehicleId", NpgsqlDbType.Integer)
            {
                Value = vehicle.Id > 0 ? vehicle.Id : DBNull.Value
            });
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("userId", userId);
            command.Parameters.AddWithValue("vehicleNo", vehicle.Number);
            AddText(command, "model", vehicle.Model);
            AddText(command, "owner", vehicle.Owner);
            AddDate(command, "insuranceExpiry", vehicle.InsuranceExpiry);
            AddDate(command, "permitExpiry", vehicle.PermitExpiry);
            AddDate(command, "fitnessExpiry", vehicle.FitnessExpiry);
            AddDate(command, "pucExpiry", vehicle.PucExpiry);
            command.Parameters.AddWithValue("isActive", vehicle.IsActive);

            int vehicleId;
            await using (var reader = await command.ExecuteReaderAsync())
            {
                if (!await reader.ReadAsync())
                {
                    throw new InvalidOperationException("The vehicle procedure returned no vehicle ID.");
                }

                vehicleId = reader.GetInt32(0);
            }

            await transaction.CommitAsync();
            return vehicleId;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<FleetOptions> GetOptionsAsync(int companyId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();

        var vehicles = await ReadOptionsAsync(connection, """
            SELECT vehicle_id,vehicle_no FROM tbl_vehicle_master
             WHERE company_id=@companyId AND is_active ORDER BY vehicle_no
            """, companyId);
        var customers = await ReadOptionsAsync(connection, """
            SELECT customer_id,customer_name FROM tbl_customer_master
             WHERE company_id=@companyId AND is_active ORDER BY customer_name
            """, companyId);
        var settlementLedgers = await ReadOptionsAsync(connection, """
            SELECT l.ledger_id,l.ledger_name
              FROM acc_ledger l
              JOIN acc_account_group g ON g.group_id=l.group_id
             WHERE l.company_id=@companyId AND l.is_active
               AND g.group_name IN ('Cash-in-Hand','Bank Accounts')
             ORDER BY g.group_name,l.ledger_name
            """, companyId);
        var paymentModes = await ReadOptionsAsync(connection, """
            SELECT mode_id,mode_name FROM tbl_payment_mode
             WHERE company_id=@companyId AND is_active ORDER BY display_order,mode_name
            """, companyId);
        var banks = await ReadOptionsAsync(connection, """
            SELECT account_id,
                   bank_name || CASE WHEN NULLIF(account_no,'') IS NULL THEN ''
                                     ELSE ' (' || account_no || ')' END
              FROM acc_company_bank
             WHERE company_id=@companyId AND is_active ORDER BY is_default DESC,bank_name
            """, companyId);
        return new FleetOptions(vehicles, customers, settlementLedgers, paymentModes, banks);
    }

    public async Task<(IReadOnlyList<TripRow> Rows, int Total, int Filtered)> SearchTripsAsync(
        int companyId, string? search, int start, int length)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        var filter = "t.company_id=@companyId";
        if (!string.IsNullOrWhiteSpace(search))
        {
            filter += " AND (v.vehicle_no ILIKE @search OR COALESCE(t.from_location,'') ILIKE @search OR COALESCE(t.to_location,'') ILIKE @search OR COALESCE(c.customer_name,'') ILIKE @search)";
        }

        var total = await CountAsync(connection, "SELECT count(*) FROM tbl_vehicle_trip WHERE company_id=@companyId", companyId);
        await using var filteredCommand = new NpgsqlCommand($"""
            SELECT count(*)
              FROM tbl_vehicle_trip t
              JOIN tbl_vehicle_master v ON v.vehicle_id=t.vehicle_id
              LEFT JOIN tbl_customer_master c ON c.customer_id=t.customer_id
             WHERE {filter}
            """, connection);
        AddSearchParameters(filteredCommand, companyId, search);
        var filtered = Convert.ToInt32(await filteredCommand.ExecuteScalarAsync());

        await using var command = new NpgsqlCommand($"""
            SELECT t.trip_id,t.trip_date,v.vehicle_no,t.from_location,t.to_location,
                   c.customer_name,m.voucher_no,t.trip_amount,t.driver_name,
                   t.driver_pay_amount,t.driver_pay_status,t.paid_amount,t.balance_due,t.payment_status
              FROM tbl_vehicle_trip t
              JOIN tbl_vehicle_master v ON v.vehicle_id=t.vehicle_id
              LEFT JOIN tbl_customer_master c ON c.customer_id=t.customer_id
              LEFT JOIN tbl_voucher_master m ON m.voucher_id=t.voucher_id
             WHERE {filter}
             ORDER BY t.trip_date DESC,t.trip_id DESC
             OFFSET @start LIMIT @length
            """, connection);
        AddSearchParameters(command, companyId, search);
        command.Parameters.AddWithValue("start", Math.Max(0, start));
        command.Parameters.AddWithValue("length", length > 0 ? Math.Min(length, 100) : 10);
        var rows = new List<TripRow>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new TripRow(
                reader.GetInt64(0), reader.GetDateTime(1), reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.GetDecimal(7),
                reader.IsDBNull(8) ? null : reader.GetString(8),
                reader.GetDecimal(9), reader.GetString(10),
                reader.GetDecimal(11), reader.GetDecimal(12), reader.GetString(13)));
        }

        return (rows, total, filtered);
    }

    public async Task<(IReadOnlyList<ExpenseRow> Rows, int Total, int Filtered)> SearchExpensesAsync(
        int companyId, string? search, int start, int length)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        var filter = "e.company_id=@companyId";
        if (!string.IsNullOrWhiteSpace(search))
        {
            filter += " AND (v.vehicle_no ILIKE @search OR e.expense_type ILIKE @search OR COALESCE(e.remarks,'') ILIKE @search)";
        }

        var total = await CountAsync(connection, "SELECT count(*) FROM tbl_vehicle_expense WHERE company_id=@companyId", companyId);
        await using var filteredCommand = new NpgsqlCommand($"""
            SELECT count(*)
              FROM tbl_vehicle_expense e
              JOIN tbl_vehicle_master v ON v.vehicle_id=e.vehicle_id
             WHERE {filter}
            """, connection);
        AddSearchParameters(filteredCommand, companyId, search);
        var filtered = Convert.ToInt32(await filteredCommand.ExecuteScalarAsync());

        await using var command = new NpgsqlCommand($"""
            SELECT e.expense_id,e.expense_date,v.vehicle_no,e.expense_type,m.voucher_no,e.amount,e.remarks,
                   e.payment_mode_id,e.bank_account_id,e.driver_name,e.reference_no
              FROM tbl_vehicle_expense e
              JOIN tbl_vehicle_master v ON v.vehicle_id=e.vehicle_id
              LEFT JOIN tbl_voucher_master m ON m.voucher_id=e.voucher_id
             WHERE {filter}
             ORDER BY e.expense_date DESC,e.expense_id DESC
             OFFSET @start LIMIT @length
            """, connection);
        AddSearchParameters(command, companyId, search);
        command.Parameters.AddWithValue("start", Math.Max(0, start));
        command.Parameters.AddWithValue("length", length > 0 ? Math.Min(length, 100) : 10);
        var rows = new List<ExpenseRow>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new ExpenseRow(
                reader.GetInt64(0), reader.GetDateTime(1), reader.GetString(2),
                reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.GetDecimal(5), reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetInt32(7),
                reader.IsDBNull(8) ? null : reader.GetInt32(8),
                reader.IsDBNull(9) ? null : reader.GetString(9),
                reader.IsDBNull(10) ? null : reader.GetString(10)));
        }

        return (rows, total, filtered);
    }

    public Task<long> PostTripAsync(
        int companyId, int userId, DateTime date, int vehicleId, decimal amount,
        int? customerId, int? settlementLedgerId, string? from, string? to, string? remarks,
        string? driverName, string? driverMobile, decimal driverPayAmount, string driverPayStatus,
        string? paymentSplitsJson)
    {
        return ExecuteVoucherAsync(companyId, userId, """
            CALL usp_trip_post(
                p_voucher_id => @voucherId,
                p_company_id => @companyId,
                p_user_id => @userId,
                p_trip_date => @date,
                p_vehicle_id => @vehicleId,
                p_trip_amount => @amount,
                p_customer_id => @customerId,
                p_settlement_ledger_id => @settlementLedgerId,
                p_from_location => @from,
                p_to_location => @to,
                p_remarks => @remarks,
                p_driver_name => @driverName,
                p_driver_mobile => @driverMobile,
                p_driver_pay_amount => @driverPayAmount,
                p_driver_pay_status => @driverPayStatus,
                p_payment_splits => @paymentSplits,
                p_bcode => NULL::text)
            """, command =>
        {
            command.Parameters.Add(new NpgsqlParameter("date", NpgsqlDbType.Date) { Value = date.Date });
            command.Parameters.AddWithValue("vehicleId", vehicleId);
            command.Parameters.AddWithValue("amount", amount);
            AddNullableInt(command, "customerId", customerId);
            AddNullableInt(command, "settlementLedgerId", settlementLedgerId);
            AddText(command, "from", from);
            AddText(command, "to", to);
            AddText(command, "remarks", remarks);
            AddText(command, "driverName", driverName);
            AddText(command, "driverMobile", driverMobile);
            command.Parameters.AddWithValue("driverPayAmount", driverPayAmount);
            command.Parameters.AddWithValue("driverPayStatus", driverPayStatus);
            command.Parameters.Add(new NpgsqlParameter("paymentSplits", NpgsqlDbType.Jsonb)
            {
                Value = (object?)paymentSplitsJson ?? DBNull.Value
            });
        });
    }

    public Task<long> PostExpenseAsync(
        int companyId, int userId, DateTime date, int vehicleId, string expenseType,
        decimal amount, int paymentLedgerId, string? remarks, int? paymentModeId,
        int? bankAccountId, string? driverName, string? referenceNo)
    {
        return ExecuteVoucherAsync(companyId, userId, """
            CALL usp_vehicle_expense_post(
                p_voucher_id => @voucherId,
                p_company_id => @companyId,
                p_user_id => @userId,
                p_expense_date => @date,
                p_vehicle_id => @vehicleId,
                p_expense_type => @expenseType,
                p_amount => @amount,
                p_pay_ledger_id => @paymentLedgerId,
                p_remarks => @remarks,
                p_payment_mode_id => @paymentModeId,
                p_bank_account_id => @bankAccountId,
                p_driver_name => @driverName,
                p_reference_no => @referenceNo,
                p_bcode => NULL::text)
            """, command =>
        {
            command.Parameters.Add(new NpgsqlParameter("date", NpgsqlDbType.Date) { Value = date.Date });
            command.Parameters.AddWithValue("vehicleId", vehicleId);
            command.Parameters.AddWithValue("expenseType", expenseType);
            command.Parameters.AddWithValue("amount", amount);
            command.Parameters.AddWithValue("paymentLedgerId", paymentLedgerId);
            AddText(command, "remarks", remarks);
            AddNullableInt(command, "paymentModeId", paymentModeId);
            AddNullableInt(command, "bankAccountId", bankAccountId);
            AddText(command, "driverName", driverName);
            AddText(command, "referenceNo", referenceNo);
        });
    }

    public async Task<VehicleProfitability?> ProfitabilityAsync(
        int companyId, int vehicleId, DateTime from, DateTime to, string? bcode)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT * FROM fn_rpt_vehicle_profit(@companyId,@vehicleId,@from,@to,@bcode)", connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("vehicleId", vehicleId);
        command.Parameters.Add(new NpgsqlParameter("from", NpgsqlDbType.Date) { Value = from.Date });
        command.Parameters.Add(new NpgsqlParameter("to", NpgsqlDbType.Date) { Value = to.Date });
        command.Parameters.Add(new NpgsqlParameter("bcode", NpgsqlDbType.Text)
            { Value = (object?)bcode ?? DBNull.Value });
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return new VehicleProfitability(
            reader.GetString(0), reader.GetDecimal(1), reader.GetDecimal(2),
            reader.GetDecimal(3), reader.GetDecimal(4), reader.GetDecimal(5),
            reader.GetDecimal(6), reader.GetDecimal(7));
    }

    private async Task<long> ExecuteVoucherAsync(
        int companyId, int userId, string sql, Action<NpgsqlCommand> configure)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, userId);
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            command.Parameters.Add(new NpgsqlParameter("voucherId", NpgsqlDbType.Bigint) { Value = 0L });
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("userId", userId);
            configure(command);

            long voucherId;
            await using (var reader = await command.ExecuteReaderAsync())
            {
                if (!await reader.ReadAsync())
                {
                    throw new InvalidOperationException("The fleet procedure returned no voucher ID.");
                }

                voucherId = reader.GetInt64(0);
            }

            await transaction.CommitAsync();
            return voucherId;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private static async Task SetAuditUserAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, int userId)
    {
        await using var command = new NpgsqlCommand(
            "SELECT set_config('app.user_id', @userId, true)", connection, transaction);
        command.Parameters.AddWithValue("userId", userId.ToString());
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<IReadOnlyList<FleetOption>> ReadOptionsAsync(
        NpgsqlConnection connection, string sql, int companyId)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        var options = new List<FleetOption>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            options.Add(new FleetOption(reader.GetInt32(0), reader.GetString(1)));
        }

        return options;
    }

    private static async Task<int> CountAsync(NpgsqlConnection connection, string sql, int companyId)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    private static void AddSearchParameters(NpgsqlCommand command, int companyId, string? search)
    {
        command.Parameters.AddWithValue("companyId", companyId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            command.Parameters.AddWithValue("search", $"%{search.Trim()}%");
        }
    }

    private static Vehicle MapVehicle(NpgsqlDataReader reader) => new(
        reader.GetInt32(0), reader.GetString(1),
        reader.IsDBNull(2) ? null : reader.GetString(2),
        reader.IsDBNull(3) ? null : reader.GetString(3),
        ReadDate(reader, 4), ReadDate(reader, 5), ReadDate(reader, 6), ReadDate(reader, 7),
        reader.GetBoolean(8));

    private static DateTime? ReadDate(NpgsqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);

    private static void AddText(NpgsqlCommand command, string name, string? value) =>
        command.Parameters.Add(new NpgsqlParameter(name, NpgsqlDbType.Text)
        {
            Value = (object?)value ?? DBNull.Value
        });

    private static void AddDate(NpgsqlCommand command, string name, DateTime? value) =>
        command.Parameters.Add(new NpgsqlParameter(name, NpgsqlDbType.Date)
        {
            Value = value.HasValue ? value.Value.Date : DBNull.Value
        });

    private static void AddNullableInt(NpgsqlCommand command, string name, int? value) =>
        command.Parameters.Add(new NpgsqlParameter(name, NpgsqlDbType.Integer)
        {
            Value = (object?)value ?? DBNull.Value
        });
}
