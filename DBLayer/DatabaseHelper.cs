using Npgsql;

namespace DBLayer;

public static class DatabaseHelper
{
    public static async Task<NpgsqlTransaction> BeginAuditTransactionAsync(
        NpgsqlConnection connection,
        int userId)
    {
        var transaction = await connection.BeginTransactionAsync();
        await using var command = new NpgsqlCommand(
            "SELECT set_config('app.user_id', @userId, true)",
            connection,
            transaction);
        command.Parameters.AddWithValue("userId", userId.ToString());
        await command.ExecuteNonQueryAsync();
        return transaction;
    }

    public static async Task RollbackAsync(NpgsqlTransaction transaction)
    {
        await transaction.RollbackAsync();
    }
}
