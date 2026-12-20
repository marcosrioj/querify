using Querify.Common.Infrastructure.ApiErrorHandling.Exception;

namespace Querify.Planning.Common.Domain.BusinessRules.Schedule;

public static class ScheduleRules
{
    private static readonly string[] DayNames = ["SU", "MO", "TU", "WE", "TH", "FR", "SA"];

    public static int Offset(int? offset, int page, int size)
    {
        if (offset < 0 || page < 1 || size is < 1 or > 1000 || (long)(page - 1) * size > int.MaxValue)
            throw new ApiErrorException("Invalid page or page size.", 400);
        return offset ?? (page - 1) * size;
    }

    public static void ValidateText(string title, string description)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Length > 1024 || description is not { Length: <= 8192 })
            throw new ApiErrorException("Check the title and description.", 422);
    }

    public static TimeZoneInfo Zone(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || !TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone))
            throw new ApiErrorException("Select a valid time zone.", 422);
        return zone;
    }

    public static DateTime Shift(DateTime instant, int days, TimeZoneInfo zone)
    {
        if (days == 0) return instant;
        var local = TimeZoneInfo.ConvertTimeFromUtc(instant, zone).AddDays(days);
        // A repeated instant inside a spring-forward gap moves forward by the size of that gap.
        if (zone.IsInvalidTime(local))
            local = local.Add(zone.GetUtcOffset(local.AddDays(1)) - zone.GetUtcOffset(local.AddDays(-1)));
        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }

    public static IEnumerable<int> Offsets(DateOnly? first, string rule, int? interval, int? count,
        DateOnly? until, string[]? days, DateOnly? from = null)
    {
        var step = interval ?? 1;
        days ??= [];
        if (rule == "none")
        {
            if (step != 1 || days.Length != 0 || count != null || until != null)
                throw new ApiErrorException("Check the repeat settings.", 422);
            yield return 0;
            yield break;
        }

        if (first is not DateOnly start || start.Year is < 1 or > 9998 ||
            rule is not ("daily" or "weekly" or "monthly" or "yearly") ||
            step is < 1 or > 99 || count is < 2 or > 999 || until < start ||
            count != null && until != null ||
            days.Length > 0 && (rule != "weekly" || days.Length > 7 ||
                days.Distinct().Count() != days.Length || days.Any(day => !DayNames.Contains(day)) ||
                !days.Contains(DayNames[(int)start.DayOfWeek])))
            throw new ApiErrorException("Check the repeat settings.", 422);

        var seen = 0;
        foreach (var date in Dates(start, rule, step, days, count == null ? from : null))
        {
            if (date > until) yield break;
            if (from == null || date >= from) yield return date.DayNumber - start.DayNumber;
            if (++seen == count) yield break;
        }
    }

    private static IEnumerable<DateOnly> Dates(DateOnly start, string rule, int step, string[] days, DateOnly? from)
    {
        // Use the original day every month, so the 31st skips February instead of drifting to the 28th.
        var monday = ((int)start.DayOfWeek + 6) % 7;
        var low = from > start ? from.Value : start;
        var elapsed = rule switch
        {
            "daily" => low.DayNumber - start.DayNumber,
            "weekly" => (low.DayNumber - start.DayNumber) / 7,
            "monthly" => (low.Year - start.Year) * 12 + low.Month - start.Month,
            _ => low.Year - start.Year
        };
        for (var n = elapsed / step * step; ; n += step)
        {
            if (rule is "monthly" or "yearly")
            {
                var months = rule == "monthly" ? n : n * 12;
                if (months > (9999 - start.Year) * 12 + 12 - start.Month) yield break;
                var date = start.AddMonths(months);
                if (date.Day == start.Day) yield return date;
                continue;
            }
            var weekdays = rule == "weekly" && days.Length > 0;
            var delta = rule == "daily" ? n : n * 7 - (weekdays ? monday : 0);
            for (var index = 0; index < (weekdays ? 7 : 1); index++)
            {
                var offset = delta + index;
                if (offset < 0) continue;
                if (offset >= DateOnly.MaxValue.DayNumber - start.DayNumber) yield break;
                var date = start.AddDays(offset);
                if (!weekdays || days.Contains(DayNames[(int)date.DayOfWeek])) yield return date;
            }
        }
    }
}
