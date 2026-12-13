using DBLayer.Connection;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Common.Base;

public sealed class DbSession
{
    private readonly ConnectionFactory _connectionFactory;

    public DbSession(ConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<T> InTransactionAsync<T>(
        int userId,
        Func<NpgsqlConnection, NpgsqlTransaction, CancellationToken, Task<T>> work,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(userId);
        ArgumentNullException.ThrowIfNull(work);

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await SetAuditUserAsync(connection, transaction, userId, cancellationToken);

        var result = await work(connection, transaction, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public async Task InTransactionAsync(
        int userId,
        Func<NpgsqlConnection, NpgsqlTransaction, CancellationToken, Task> work,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        await InTransactionAsync(
            userId,
            async (connection, transaction, token) =>
            {
                await work(connection, transaction, token);
                return true;
            },
            cancellationToken);
    }

    private static async Task SetAuditUserAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        int userId,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            "SELECT set_config('app.user_id', @userId, true)",
            connection,
            transaction);
        command.Parameters.Add(new NpgsqlParameter("userId", NpgsqlDbType.Text)
        {
            Value = userId.ToString(System.Globalization.CultureInfo.InvariantCulture)
        });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
