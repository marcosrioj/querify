using Querify.Common.EntityFramework.Core;
using Querify.Models.Common.Enums;
using Querify.QnA.Common.Persistence.QnADb.DbContext;
using Microsoft.Extensions.DependencyInjection;

namespace Querify.QnA.Common.Persistence.QnADb.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddQnADb(this IServiceCollection services)
    {
        services.AddWorkspaceDatabase<QnADbContext>(ModuleEnum.QnA);

        return services;
    }
}
