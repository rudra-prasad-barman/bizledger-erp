using Microsoft.Extensions.Configuration;
using Npgsql;

namespace DBLayer.Common.Base;

public sealed class DbSettings
{
    public DbSettings(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString("ErpDb");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = configuration["ErpDb"];
        }
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = configuration.GetConnectionString("Erp");
        }
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("The ErpDb or Erp connection string is not configured.");
        }

        var password = configuration["ERP_DB_PASSWORD"]
            ?? Environment.GetEnvironmentVariable("ERP_DB_PASSWORD");

        if (!string.IsNullOrWhiteSpace(password))
        {
            var builder = new NpgsqlConnectionStringBuilder(connectionString)
            {
                Password = password
            };
            connectionString = builder.ConnectionString;
        }

        ConnectionString = connectionString;
    }

    public string ConnectionString { get; }
}
