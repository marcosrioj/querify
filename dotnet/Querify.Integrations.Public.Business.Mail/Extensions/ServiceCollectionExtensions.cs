using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Querify.Integrations.Portal.Business.Mail.Extensions;
using Querify.Planning.Portal.Business.TaskItem.Extensions;

namespace Querify.Integrations.Public.Business.Mail.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMailPushBusiness(this IServiceCollection services, IConfiguration configuration) =>
        services.AddPlanningBusiness().AddIntegrationsBusiness(configuration);
}
