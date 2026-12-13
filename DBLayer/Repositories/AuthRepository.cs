using DBLayer.Connection;
using DBLayer.Entities;
using DBLayer.Security;
using Npgsql;

namespace DBLayer.Repositories;

public sealed class AuthRepository
{
    private readonly ConnectionFactory _connectionFactory;

    public AuthRepository(ConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<LoginResult?> AuthenticateAsync(string userName, string password, int companyId)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();

        // The password is never compared in SQL: the stored salted hash is read and verified in C#.
        await using var command = new NpgsqlCommand("""
            SELECT u.user_id, u.company_id, u.user_name, COALESCE(u.full_name, u.user_name),
                   c.company_name, c.logo_url, c.login_background_url, 0.15::numeric,
                   COALESCE(u.user_role, 'User'), p.password_text
            FROM tbl_user_master u
            JOIN pass_master p ON p.user_id = u.user_id
            JOIN tbl_company_profile c ON c.company_id = u.company_id
            WHERE u.user_name = @userName
              AND u.company_id = @companyId
              AND u.is_active
              AND NOT u.islock
              AND c.is_active
            """, connection);
        command.Parameters.AddWithValue("userName", userName.Trim());
        command.Parameters.AddWithValue("companyId", companyId);

        LoginResult result;
        string stored;
        await using (var reader = await command.ExecuteReaderAsync())
        {
            if (!await reader.ReadAsync())
            {
                return null;
            }

            stored = reader.GetString(9);
            if (!PasswordHasher.Verify(password, stored))
            {
                return null;
            }

            result = new LoginResult(
                reader.GetInt32(0),
                reader.GetInt32(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.IsDBNull(7) ? 0.85m : reader.GetDecimal(7),
                reader.GetString(8));
        }

        // Upgrade legacy plain-text (or weaker) rows to a salted hash on the first successful login.
        if (PasswordHasher.NeedsRehash(stored))
        {
            await using var upgrade = new NpgsqlCommand(
                "UPDATE pass_master SET password_text = @hash, updated_at = now() WHERE user_id = @userId", connection);
            upgrade.Parameters.AddWithValue("hash", PasswordHasher.Hash(password));
            upgrade.Parameters.AddWithValue("userId", result.UserId);
            await upgrade.ExecuteNonQueryAsync();
        }

        return result;
    }
}
