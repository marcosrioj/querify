using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Portal.Business.Calendar.Abstractions;
using Querify.Planning.Portal.Business.TaskItem.Abstractions;
using Querify.Planning.Portal.Business.TaskItem.Extensions;

namespace Querify.Tools.Seed.Application;

internal static class PlanningSeedService
{
    public static async Task<bool> SeedIfEmpty(PlanningDbContext db, string timeZone)
    {
        // The owner's normal tenant and user filters apply. Keep edits and deletions on repeat runs.
        if (await db.Records.IgnoreQueryFilters(["SoftDelete"]).AnyAsync() ||
            await db.Lists.IgnoreQueryFilters(["SoftDelete"]).AnyAsync())
            return false;

        // Use the application's commands so list ownership, dates, revisions and activity stay consistent.
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(db)
            .AddPlanningBusiness()
            .BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();
        var tasks = scope.ServiceProvider.GetRequiredService<ITaskItemService>();
        var calendar = scope.ServiceProvider.GetRequiredService<ICalendarService>();
        var zone = TimeZoneInfo.FindSystemTimeZoneById(timeZone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone));
        var tomorrow = today.AddDays(1);
        var start = TimeZoneInfo.ConvertTimeToUtc(tomorrow.ToDateTime(new TimeOnly(10, 0)), zone);

        await using var transaction = await db.Database.BeginTransactionAsync();
        var list = (await tasks.CreateList("Product launch", default)).ToString();
        await tasks.Create(new("inbox", "Review customer feedback", "Group common questions by topic.", null, false),
            default, "seed");
        var parent = await tasks.Create(new(list, "Prepare the launch FAQ", "Review the draft before the team meeting.",
            today, false, Deadline: tomorrow), default, "seed");
        await tasks.Create(new(list, "Collect support questions", "", today, true, ParentId: parent.ToString()),
            default, "seed");
        await calendar.Create(new("Launch review", "Agree on the final answers and their owners.", timeZone,
            StartUtc: start, EndUtc: start.AddMinutes(30), ReminderMode: "none"), default, "seed");
        await transaction.CommitAsync();
        return true;
    }
}
