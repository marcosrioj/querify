using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Querify.Common.EntityFramework.Core;

public static class PostgresConnections
{
    public static NpgsqlConnectionStringBuilder Read(IConfiguration configuration, string name)
    {
        var value = configuration.GetConnectionString(name);
        if (name == "PlanningDb" && string.IsNullOrWhiteSpace(value))
            value = configuration.GetConnectionString("QnADb");

        return Parse(value, $"ConnectionStrings:{name}");
    }

    public static NpgsqlConnectionStringBuilder Parse(string? value, string source)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"Missing {source}.");

        NpgsqlConnectionStringBuilder connection;
        try
        {
            connection = new NpgsqlConnectionStringBuilder(value);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException)
        {
            throw new InvalidOperationException($"Invalid PostgreSQL connection in {source}.");
        }

        if (string.IsNullOrWhiteSpace(connection.Database))
            throw new InvalidOperationException($"{source} must specify a database name.");

        return connection;
    }
}
