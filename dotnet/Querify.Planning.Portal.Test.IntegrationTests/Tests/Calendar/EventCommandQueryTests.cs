using Microsoft.EntityFrameworkCore;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Microsoft.Extensions.DependencyInjection;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Planning.Portal.Business.Calendar.Abstractions;
using Xunit;

namespace Querify.Planning.Portal.Test.IntegrationTests.Tests.Calendar;

public sealed class EventCommandQueryTests
{
    [Fact]
    public async Task RecurringMeetingsKeepLocalTimeAcrossDaylightSaving()
    {
        using var setup = new PlanningFixture();
        using var scope = setup.Open();
        var calendar = scope.GetRequiredService<ICalendarService>();
        var start = new DateTimeOffset(2026, 3, 6, 17, 0, 0, TimeSpan.Zero);
        var id = await calendar.Create(new("Meeting", "", "America/Vancouver",
            StartUtc: start, EndUtc: start.AddHours(1), Recurrence: "weekly", RecurrenceCount: 2,
            ReminderMode: "custom", Reminders: [new("popup", 30)]), default);
        var first = await calendar.GetById(id, default);
        Assert.Equal(start, first.StartUtc);
        Assert.Equal(start.AddHours(1), first.EndUtc);
        Assert.Equal(TimeSpan.Zero, first.StartUtc?.Offset);
        await calendar.SetCompletion(id, first.Etag, true, default);
        var events = (await calendar.GetAll(new() { From = new DateOnly(2026, 3, 1) }, default)).Events;
        Assert.Equal(2, events.Length);
        Assert.True(events[0].Completed);
        Assert.False(events[1].Completed);
        Assert.Equal(start.AddDays(7).AddHours(-1), events[1].StartUtc);
        Assert.Equal(start.AddDays(7), events[1].EndUtc);
        Assert.Equal(TimeSpan.Zero, events[1].EndUtc?.Offset);
        Assert.Equal(30, Assert.Single(events[1].Reminders).Minutes);
    }

    [Fact]
    public async Task MultiDayRecordsIntersectCalendarWithAnExclusiveEnd()
    {
        using var setup = new PlanningFixture();
        using var scope = setup.Open();
        var calendar = scope.GetRequiredService<ICalendarService>();
        var date = new DateOnly(2026, 12, 19);
        await calendar.Create(new("Trip", "", "UTC", date, date.AddDays(3)), default);
        Assert.Single((await calendar.GetAll(new() { From = date.AddDays(2), Days = 1 }, default)).Events);
        Assert.Empty((await calendar.GetAll(new() { From = date.AddDays(3), Days = 1 }, default)).Events);
        await Assert.ThrowsAsync<ApiErrorException>(() => calendar.Create(new("Bad", "", "UTC", date, date), default));
    }

    [Fact]
    public async Task RemindersIncludeOnlyOpenEventsAndRespectTheViewersTimeZone()
    {
        using var setup = new PlanningFixture();
        using var owner = setup.Open();
        var calendar = owner.GetRequiredService<ICalendarService>();
        var start = new DateTimeOffset(2027, 1, 1, 16, 30, 0, TimeSpan.Zero);
        await calendar.Create(new("Daily", "", "Asia/Tokyo", StartUtc: start, EndUtc: start.AddMinutes(30),
            Recurrence: "daily", ReminderMode: "custom", Reminders: [new("popup", 15)]), default);
        var day = new DateOnly(2031, 1, 15);
        await calendar.Create(new("No alert", "", "UTC", day), default);
        var query = new Querify.Models.Planning.Dtos.Calendar.CalendarGetAllRequestDto
            { From = day, Days = 1, Zone = "America/Vancouver", WithReminders = true };
        var meeting = Assert.Single((await calendar.GetAll(query, default)).Events);
        Assert.Equal("Daily", meeting.Title);
        await calendar.SetCompletion(Guid.Parse(meeting.Id), meeting.Etag, true, default);
        Assert.Empty((await calendar.GetAll(query, default)).Events);
        Assert.Equal(2, (await calendar.GetAll(query with { WithReminders = false }, default)).TotalCount);
    }

    [Fact]
    public async Task CheckingRemindersDoesNotExpandUnrelatedSeries()
    {
        using var setup = new PlanningFixture();
        using var owner = setup.Open();
        var calendar = owner.GetRequiredService<ICalendarService>();
        var start = new DateOnly(2027, 1, 1);
        await calendar.Create(new("No alerts", "", "UTC", start, Recurrence: "daily"), default);
        var alerts = await calendar.GetAll(new() { From = start, Days = 33, WithReminders = true }, default);
        Assert.Empty(alerts.Events);
        Assert.Equal(2, await owner.GetRequiredService<PlanningDbContext>().Records.CountAsync());
        var month = await calendar.GetAll(new() { From = start, Days = 31 }, default);
        Assert.Equal(31, month.Events.Length);
    }
}
