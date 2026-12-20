using Querify.Common.EntityFramework.Core;
using Querify.Models.Common.Enums;
using Querify.Planning.Common.Persistence.PlanningDb.Projections;
using Microsoft.Extensions.DependencyInjection;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Portal.Business.Activity.Extensions;
using Querify.Planning.Portal.Business.Calendar.Extensions;
using Querify.Planning.Portal.Business.TaskItem.Abstractions;
using Querify.Planning.Portal.Business.TaskItem.Service;

namespace Querify.Planning.Portal.Business.TaskItem.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPlanningBusiness(this IServiceCollection services)
    {
        services.AddWorkspaceDatabase<PlanningDbContext>(ModuleEnum.Planning, PlanningDbContext.ConfigurePostgres);
        services.AddScoped<ScheduleWindow>();
        services.AddActivityBusiness();
        services.AddCalendarBusiness();
        services.AddScoped<ITaskItemService, TaskItemService>();
        services.AddMediatR(config => config.RegisterServicesFromAssemblyContaining<TaskItemService>());
        return services;
    }
}
