using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Planning.Common.Domain.BusinessRules.Schedule;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;

namespace Querify.Planning.Common.Persistence.PlanningDb.Projections;

// Materialize only the requested part of the schedule. The read model uses a dedicated context,
// so filling it cannot commit a command's pending edits. Tombstones prevent deleted days returning.
public sealed class ScheduleWindow(IServiceProvider provider, IEventReminderQueue? reminders = null)
{
    public async Task Ensure(string kind, DateOnly from, DateOnly to, CancellationToken token,
        Guid? seriesId = null, bool withReminders = false)
    {
        if (to <= from || to.DayNumber - from.DayNumber > 366)
            throw new ApiErrorException("Check the calendar date range.", 422);
        for (var attempt = 0; ; attempt++)
        {
            await using var db = ActivatorUtilities.CreateInstance<PlanningDbContext>(provider);
            try
            {
                await Populate(db, kind, from, to, token, seriesId, withReminders);
                return;
            }
            catch (DbUpdateException ex) when (attempt < 2 && ex.InnerException is PostgresException
                { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "UX_Planning_Occurrence" })
            {
                // An overlapping calendar request filled part of the window. Read its committed dates.
            }
        }
    }

    private async Task Populate(PlanningDbContext db, string kind, DateOnly from, DateOnly to,
        CancellationToken token, Guid? seriesId, bool withReminders)
    {
        var records = db.Records.AsNoTracking().IgnoreQueryFilters(["SoftDelete"])
            .Where(r => r.Kind == kind && r.SeriesId != null);
        if (seriesId != null) records = records.Where(r => r.SeriesId == seriesId);
        var upper = kind == "event" ? to.AddDays(Math.Min(2, DateOnly.MaxValue.DayNumber - to.DayNumber)) : to;
        var templates = await records.Where(r => r.ScheduleJson != null && r.OccurrenceDate < upper)
            .Select(r => r.ScheduleJson!).ToListAsync(token);

        // The Portal requests reminders at sign-in. Avoid creating dates for unrelated series.
        var windows = templates.Select(json => JsonSerializer.Deserialize<SchedulePattern>(json)!)
            .Where(p => !withReminders || p.Original.ReminderMode == "custom")
            .Select(p => (Pattern: p, Dates: p.Dates(from, to).ToArray()))
            .Where(w => w.Dates.Length != 0).ToArray();
        if (windows.Length == 0) return;

        // A yearly task may have its next date years beyond the requested window.
        // Fetch only the dates that could be inserted, including any deleted occurrences.
        var days = windows.SelectMany(w => w.Dates).Distinct().ToArray();
        var dates = await records.Where(r => r.OccurrenceDate.HasValue && days.Contains(r.OccurrenceDate.Value))
            .Select(r => new { r.SeriesId, r.OccurrenceDate }).ToListAsync(token);
        var existing = dates.Select(r => (r.SeriesId, r.OccurrenceDate)).ToHashSet();
        db.IsProjectingOccurrences = true;
        foreach (var (pattern, occurrences) in windows)
        {
            var missing = occurrences.Where(day => !existing.Contains((pattern.Original.SeriesId, day)));
            db.Records.AddRange(missing.Select(pattern.AtDate));
        }
        if (!db.ChangeTracker.HasChanges()) return;
        if (kind == "event" && reminders != null)
            await reminders.Save(db, () => db.SaveChangesAsync(token), token);
        else
            await db.SaveChangesAsync(token);
    }
}
