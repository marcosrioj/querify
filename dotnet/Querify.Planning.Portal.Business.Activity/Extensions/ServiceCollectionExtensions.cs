using Microsoft.Extensions.DependencyInjection;
using Querify.Planning.Portal.Business.Activity.Abstractions;
using Querify.Planning.Portal.Business.Activity.Service;

namespace Querify.Planning.Portal.Business.Activity.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddActivityBusiness(this IServiceCollection services)
    {
        services.AddScoped<IActivityService, ActivityService>();
        services.AddMediatR(config => config.RegisterServicesFromAssemblyContaining<ActivityService>());
        return services;
    }
}
