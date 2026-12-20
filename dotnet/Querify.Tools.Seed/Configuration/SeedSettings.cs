using Microsoft.Extensions.Configuration;
using Querify.Common.EntityFramework.Core;

namespace Querify.Tools.Seed.Configuration;

public sealed record SeedSettings(
    string TenantConnectionString,
    string QnAConnectionString,
    string PlanningConnectionString)
{
    public static SeedSettings From(IConfiguration configuration) => new(
        PostgresConnections.Read(configuration, "TenantDb").ConnectionString,
        PostgresConnections.Read(configuration, "QnADb").ConnectionString,
        PostgresConnections.Read(configuration, "PlanningDb").ConnectionString);
}
