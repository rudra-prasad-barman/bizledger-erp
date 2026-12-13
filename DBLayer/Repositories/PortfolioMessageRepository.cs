using DBLayer.Connection;
using Npgsql;
using NpgsqlTypes;

namespace DBLayer.Repositories;

/// <summary>A message sent from the public website (booking request, feed price question or general).</summary>
public sealed record PortfolioMessage(
    long Id,
    string Topic,
    string? Subject,
    string SenderName,
    string SenderPhone,
    string? Pickup,
    string? Destination,
    DateTime? TravelDate,
    string? MessageText,
    bool IsRead,
    DateTime CreatedAt);

/// <summary>Messages from the public website, stored in tbl_portfolio_message (DBScript 38).</summary>
public sealed class PortfolioMessageRepository
{
    private readonly ConnectionFactory _factory;

    public PortfolioMessageRepository(ConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task AddAsync(int companyId, string topic, string? subject, string senderName, string senderPhone,
        string? pickup, string? destination, DateTime? travelDate, string? messageText, string? senderIp)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO tbl_portfolio_message (
                company_id, topic, subject, sender_name, sender_phone,
                pickup, destination, travel_date, message_text, sender_ip)
            VALUES (@companyId, @topic, @subject, @senderName, @senderPhone,
                    @pickup, @destination, @travelDate, @messageText, @senderIp)
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("topic", topic);
        command.Parameters.AddWithValue("senderName", senderName);
        command.Parameters.AddWithValue("senderPhone", senderPhone);
        AddText(command, "subject", subject);
        AddText(command, "pickup", pickup);
        AddText(command, "destination", destination);
        AddText(command, "messageText", messageText);
        AddText(command, "senderIp", senderIp);
        command.Parameters.Add(new NpgsqlParameter("travelDate", NpgsqlDbType.Date)
        {
            Value = travelDate.HasValue ? travelDate.Value.Date : DBNull.Value
        });
        await command.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyList<PortfolioMessage>> ListAsync(int companyId, bool unreadOnly, int limit = 300)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT message_id, topic, subject, sender_name, sender_phone, pickup, destination,
                   travel_date, message_text, is_read, created_at
              FROM tbl_portfolio_message
             WHERE company_id = @companyId
               AND (NOT @unreadOnly OR NOT is_read)
             ORDER BY created_at DESC
             LIMIT @limit
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("unreadOnly", unreadOnly);
        command.Parameters.AddWithValue("limit", limit);
        var rows = new List<PortfolioMessage>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new PortfolioMessage(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetDateTime(7),
                reader.IsDBNull(8) ? null : reader.GetString(8),
                reader.GetBoolean(9),
                reader.GetDateTime(10)));
        }

        return rows;
    }

    public async Task<int> CountUnreadAsync(int companyId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM tbl_portfolio_message WHERE company_id = @companyId AND NOT is_read", connection);
        command.Parameters.AddWithValue("companyId", companyId);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    /// <summary>Messages sent from one IP address in the last <paramref name="window"/> (spam guard).</summary>
    public async Task<int> CountRecentFromIpAsync(string ip, TimeSpan window)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT count(*) FROM tbl_portfolio_message
             WHERE sender_ip = @ip AND created_at > now() - @window
            """, connection);
        command.Parameters.AddWithValue("ip", ip);
        command.Parameters.AddWithValue("window", window);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public async Task SetReadAsync(int companyId, long messageId, bool isRead)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            UPDATE tbl_portfolio_message SET is_read = @isRead
             WHERE company_id = @companyId AND message_id = @messageId
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("messageId", messageId);
        command.Parameters.AddWithValue("isRead", isRead);
        await command.ExecuteNonQueryAsync();
    }

    public async Task DeleteAsync(int companyId, long messageId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "DELETE FROM tbl_portfolio_message WHERE company_id = @companyId AND message_id = @messageId", connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("messageId", messageId);
        await command.ExecuteNonQueryAsync();
    }

    private static void AddText(NpgsqlCommand command, string name, string? value) =>
        command.Parameters.Add(new NpgsqlParameter(name, NpgsqlDbType.Varchar)
        {
            Value = string.IsNullOrWhiteSpace(value) ? DBNull.Value : value
        });
}
