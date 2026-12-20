using MediatR;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Querify.Integrations.Common.Persistence.IntegrationsDb.DbContext;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;

namespace Querify.Integrations.Common.Persistence.IntegrationsDb.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddIntegrationsDb(this IServiceCollection services, IConfiguration configuration)
    {
        var protection = services.AddDataProtection().SetApplicationName("Querify");
        if (configuration["DataProtection:KeyRingPath"] is { Length: > 0 } path)
            protection.PersistKeysToFileSystem(new DirectoryInfo(path));

        services.AddDbContext<IntegrationsDbContext>(options => options.UseNpgsql(
            configuration.GetConnectionString("TenantDb"),
            IntegrationsDbContext.ConfigurePostgres));
        services.AddScoped<IntegrationVault>();
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(IntegrationScopeBehavior<,>));
        return services;
    }
}
