using Microsoft.Extensions.DependencyInjection;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Common.Infrastructure.Core.Services;

namespace Querify.Common.Infrastructure.Core.Extensions;

public static class SessionServiceCollectionExtension
{
    public static IServiceCollection AddSessionService(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<IClaimService, ClaimService>();
        services.AddScoped<ISessionService, SessionService>();
        return services;
    }
}
