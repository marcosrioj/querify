using Querify.Planning.Common.Persistence.PlanningDb.Projections;
using Microsoft.Extensions.DependencyInjection;
using Querify.Planning.Portal.Business.Calendar.Abstractions;
using Querify.Planning.Portal.Business.Calendar.Service;

namespace Querify.Planning.Portal.Business.Calendar.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCalendarBusiness(this IServiceCollection services)
    {
        services.AddScoped<ICalendarService, CalendarService>();
        services.AddScoped<IEventReminderQueue, EventReminderQueue>();
        services.AddMediatR(config => config.RegisterServicesFromAssemblyContaining<CalendarService>());
        return services;
    }
}
