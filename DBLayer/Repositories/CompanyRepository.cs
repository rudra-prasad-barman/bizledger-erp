using DBLayer.Connection;
using DBLayer.Entities;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

public sealed class CompanyRepository
{
    private readonly ConnectionFactory _connectionFactory;

    public CompanyRepository(ConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<CompanyProfileRecord?> GetProfileAsync(int companyId)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT c.company_name, c.mailing_name, c.company_short_name, c.address,
                   c.country, c.pincode, c.telephone_no, NULL::text,
                   c.company_email,
                   c.company_owner_name, c.company_mobile_no, NULL::date,
                   c.business_type_label, d.gstin_uin, d.pan_no, d.state_name, d.state_code,
                   NULL::text, d.authorised_signatory_name, d.invoice_footer_note,
                   d.cin_no, d.fssai_lic_no, c.financial_year_from, c.books_beginning_from,
                   c.maintain_accounts, c.maintain_inventory, c.maintain_godowns,
                   COALESCE(c.shop_mode, TRUE),
                   COALESCE(c.show_simple_meanings, TRUE)
              FROM tbl_company_profile c
              LEFT JOIN tbl_company_details d ON d.company_id = c.company_id
             WHERE c.company_id = @companyId AND c.is_active
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return new CompanyProfileRecord(
            reader.GetString(0),
            GetNullableString(reader, 1),
            GetNullableString(reader, 2),
            GetNullableString(reader, 3),
            GetNullableString(reader, 4),
            GetNullableString(reader, 5),
            GetNullableString(reader, 6),
            GetNullableString(reader, 7),
            GetNullableString(reader, 8),
            GetNullableString(reader, 9),
            GetNullableString(reader, 10),
            reader.IsDBNull(11) ? null : reader.GetDateTime(11),
            GetNullableString(reader, 12),
            GetNullableString(reader, 13),
            GetNullableString(reader, 14),
            GetNullableString(reader, 15),
            GetNullableString(reader, 16),
            GetNullableString(reader, 17),
            GetNullableString(reader, 18),
            GetNullableString(reader, 19),
            GetNullableString(reader, 20),
            GetNullableString(reader, 21),
            reader.IsDBNull(22) ? null : reader.GetDateTime(22),
            reader.IsDBNull(23) ? null : reader.GetDateTime(23),
            reader.GetBoolean(24),
            reader.GetBoolean(25),
            reader.GetBoolean(26),
            reader.GetBoolean(27),
            reader.GetBoolean(28));
    }

    public async Task<string?> GetCompanyQrPathAsync(int companyId)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT company_qr_path
              FROM tbl_company_profile
             WHERE company_id = @companyId AND is_active
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        var value = await command.ExecuteScalarAsync();
        return value is string path ? path : null;
    }

    public async Task UpdateCompanyQrPathAsync(int companyId, int userId, string? qrPath)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, userId);
            await using var command = new NpgsqlCommand("""
                UPDATE tbl_company_profile
                   SET company_qr_path = @qrPath
                 WHERE company_id = @companyId AND is_active
                """, connection, transaction);
            command.Parameters.AddWithValue("companyId", companyId);
            AddText(command, "qrPath", qrPath);
            if (await command.ExecuteNonQueryAsync() != 1)
            {
                throw new KeyNotFoundException("The active company profile could not be found.");
            }

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<IReadOnlyList<FinancialYearRecord>> GetFinancialYearsAsync(int companyId)
    {
        var years = new List<FinancialYearRecord>();
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT fy_id, fy_label, start_date, end_date, is_closed, is_current
              FROM acc_financial_year
             WHERE company_id = @companyId
             ORDER BY start_date DESC, fy_id DESC
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            years.Add(new FinancialYearRecord(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetDateTime(2),
                reader.GetDateTime(3),
                reader.GetBoolean(4),
                reader.GetBoolean(5)));
        }

        return years;
    }

    public async Task UpdateProfileAsync(int companyId, int userId, CompanyProfileRecord profile)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, userId);

            await using var command = new NpgsqlCommand("""
                CALL usp_company_profile_upd(
                    @companyId, @userId, @companyName, @shortName, @address, @email,
                    @ownerName, @mobileNumber, @establishDate, @businessType,
                    @gstin, @pan, @stateName, @stateCode, @website, @signatory, @invoiceFooter)
                """, connection, transaction);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("userId", userId);
            AddText(command, "companyName", profile.CompanyName);
            AddText(command, "shortName", profile.ShortName);
            AddText(command, "address", profile.Address);
            AddText(command, "email", profile.Email);
            AddText(command, "ownerName", profile.OwnerName);
            AddText(command, "mobileNumber", profile.MobileNumber);
            command.Parameters.Add(new NpgsqlParameter("establishDate", NpgsqlDbType.Date)
            {
                Value = profile.EstablishDate.HasValue ? profile.EstablishDate.Value.Date : DBNull.Value
            });
            AddText(command, "businessType", profile.BusinessType);
            AddText(command, "gstin", profile.Gstin);
            AddText(command, "pan", profile.Pan);
            AddText(command, "stateName", profile.StateName);
            AddText(command, "stateCode", profile.StateCode);
            AddText(command, "website", profile.Website);
            AddText(command, "signatory", profile.Signatory);
            AddText(command, "invoiceFooter", profile.InvoiceFooter);
            await command.ExecuteNonQueryAsync();

            await using var tallyFields = new NpgsqlCommand("""
                UPDATE tbl_company_profile
                   SET mailing_name = NULLIF(btrim(@mailingName), ''),
                       country = NULLIF(btrim(@country), ''),
                       pincode = NULLIF(btrim(@pincode), ''),
                       telephone_no = NULLIF(btrim(@telephoneNo), ''),
                       financial_year_from = @financialYearFrom,
                       books_beginning_from = @booksBeginningFrom,
                       maintain_accounts = @maintainAccounts,
                       maintain_inventory = @maintainInventory,
                       maintain_godowns = @maintainGodowns,
                       shop_mode = @shopMode,
                       show_simple_meanings = @showSimpleMeanings
                 WHERE company_id = @companyId AND is_active
                """, connection, transaction);
            tallyFields.Parameters.AddWithValue("companyId", companyId);
            AddText(tallyFields, "mailingName", profile.MailingName);
            AddText(tallyFields, "country", profile.Country);
            AddText(tallyFields, "pincode", profile.Pincode);
            AddText(tallyFields, "telephoneNo", profile.TelephoneNo);
            tallyFields.Parameters.Add(new NpgsqlParameter("financialYearFrom", NpgsqlDbType.Date)
                { Value = profile.FinancialYearFrom.HasValue ? profile.FinancialYearFrom.Value.Date : DBNull.Value });
            tallyFields.Parameters.Add(new NpgsqlParameter("booksBeginningFrom", NpgsqlDbType.Date)
                { Value = profile.BooksBeginningFrom.HasValue ? profile.BooksBeginningFrom.Value.Date : DBNull.Value });
            tallyFields.Parameters.AddWithValue("maintainAccounts", profile.MaintainAccounts);
            tallyFields.Parameters.AddWithValue("maintainInventory", profile.MaintainInventory);
            tallyFields.Parameters.AddWithValue("maintainGodowns", profile.MaintainGodowns);
            tallyFields.Parameters.AddWithValue("shopMode", profile.ShopMode);
            tallyFields.Parameters.AddWithValue("showSimpleMeanings", profile.ShowSimpleMeanings);
            await tallyFields.ExecuteNonQueryAsync();

            await using var statutoryCommand = new NpgsqlCommand("""
                UPDATE tbl_company_details
                   SET cin_no = NULLIF(btrim(@cin), ''),
                       fssai_lic_no = NULLIF(btrim(@fssai), '')
                 WHERE company_id = @companyId
                """, connection, transaction);
            AddText(statutoryCommand, "cin", profile.Cin);
            AddText(statutoryCommand, "fssai", profile.Fssai);
            statutoryCommand.Parameters.AddWithValue("companyId", companyId);
            await statutoryCommand.ExecuteNonQueryAsync();

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task CreateFinancialYearAsync(
        int companyId, int userId, string label, DateTime startDate, DateTime endDate)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            await SetAuditUserAsync(connection, transaction, userId);

            await using var command = new NpgsqlCommand("""
                CALL usp_fy_ins(
                    @companyId, @userId, @label, @startDate, @endDate)
                """, connection, transaction);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("userId", userId);
            AddText(command, "label", label);
            command.Parameters.Add(new NpgsqlParameter("startDate", NpgsqlDbType.Date) { Value = startDate.Date });
            command.Parameters.Add(new NpgsqlParameter("endDate", NpgsqlDbType.Date) { Value = endDate.Date });
            await command.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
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

    private static void AddText(NpgsqlCommand command, string name, string? value)
    {
        command.Parameters.Add(new NpgsqlParameter(name, NpgsqlDbType.Text)
        {
            Value = (object?)value ?? DBNull.Value
        });
    }

    private static string? GetNullableString(NpgsqlDataReader reader, int ordinal)
        => reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
}
