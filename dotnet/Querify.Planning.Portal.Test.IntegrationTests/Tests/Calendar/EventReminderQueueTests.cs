using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Database;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Session;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Tenancy;
using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Entities;
using Querify.Common.EntityFramework.Tenant.Enums;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Models.Common.Enums;
using Querify.Models.Planning.Dtos.Calendar;
using Querify.Models.Tenant.Enums;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Portal.Business.Calendar.Abstractions;
using Querify.Planning.Portal.Business.TaskItem.Extensions;
using Xunit;

namespace Querify.Planning.Portal.Test.IntegrationTests.Tests.Calendar;

public sealed class EventReminderQueueTests : IDisposable
{
    private readonly SqliteInMemoryDatabase planning = new();
    private readonly SqliteInMemoryDatabase control = new();
    private readonly ServiceProvider provider;
    private readonly TenantDbContext tenant;
    private readonly ICalendarService calendar;
    private readonly TenantUser owner;
    private readonly DateTimeOffset start = new(DateTime.UtcNow.Date.AddDays(10).AddHours(18));

    public EventReminderQueueTests()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpContextAccessor();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddScoped<ISessionService>(_ => new IntegrationTestSessionService(tenantId, userId));
        services.AddDbContext<PlanningDbContext>(options => options.UseSqlite(planning.Connection));
        services.AddDbContext<TenantDbContext>(options => options.UseSqlite(control.Connection));
        services.AddPlanningBusiness();
        provider = services.BuildServiceProvider();
        provider.GetRequiredService<PlanningDbContext>().Database.EnsureCreated();
        tenant = provider.GetRequiredService<TenantDbContext>();
        tenant.Database.EnsureCreated();
        owner = new TenantUser
        {
            Id = Guid.NewGuid(), TenantId = tenantId, UserId = userId, Role = TenantUserRoleType.Member,
            User = new User { Id = userId, GivenName = "User", Email = "owner@example.test", ExternalId = "owner" },
            Tenant = new Querify.Common.EntityFramework.Tenant.Entities.Tenant
            {
                Id = tenantId, Name = "My workspace", Slug = "workspace", Module = ModuleEnum.Planning,
                Edition = TenantEdition.Free, ConnectionString = "memory"
            }
        };
        tenant.TenantUsers.Add(owner);
        tenant.SaveChanges();
        calendar = provider.GetRequiredService<ICalendarService>();
    }

    [Fact]
    public async Task DescriptionPatchDoesNotRequeueMailOrRewriteOtherOccurrences()
    {
        var id = await calendar.Create(new("Review", "- [ ] Step", "UTC",
            StartUtc: start, EndUtc: start.AddHours(1), Recurrence: "daily", RecurrenceCount: 2,
            Location: "Room A", ReminderMode: "custom", Reminders: [new("email", 5)]), default);
        var first = await calendar.GetById(id, default);
        var mail = await Pending().OrderBy(m => m.NextAttemptDateUtc).FirstAsync();
        // Rebuilding pending mail would pick up this new address.
        owner.User.Email = "updated@example.test";
        await tenant.SaveChangesAsync();
        await calendar.UpdateDescription(id, new(first.Etag, "- [x] Step"), default);

        var result = await calendar.GetAll(new() { From = DateOnly.FromDateTime(start.UtcDateTime), Days = 2 }, default);
        Assert.Equal(2, result.Events.Length);
        Assert.Equal("- [x] Step", result.Events[0].Description);
        Assert.Equal("- [ ] Step", result.Events[1].Description);
        Assert.Equal(first.StartUtc, result.Events[0].StartUtc);
        Assert.Equal(first.EndUtc, result.Events[0].EndUtc);
        Assert.Equal("Room A", result.Events[0].Location);
        Assert.Equal(first.Reminders, result.Events[0].Reminders);
        Assert.False(result.Events[0].Completed);
        var original = await Pending().SingleAsync(m => m.Id == mail.Id);
        Assert.Equal(mail.RecipientEmail, original.RecipientEmail);
        Assert.Equal(mail.NextAttemptDateUtc, original.NextAttemptDateUtc);
    }

    [Fact]
    public async Task SchedulesOnlyDistinctEmailOffsetsAndCancelsSupersededWork()
    {
        var dto = new CalendarCreateRequestDto("Meeting <script>", "private notes", "UTC",
            StartUtc: start, EndUtc: start.AddHours(1), ReminderMode: "custom",
            Reminders: [new("email", 5), new("email", 5), new("popup", 10)]);
        var id = await calendar.Create(dto, default, externalId: "mail/abc");
        Assert.Equal(id, await calendar.Create(dto, default, externalId: "mail/abc"));
        var mail = await Pending().SingleAsync();
        Assert.Equal(start.UtcDateTime.AddMinutes(-5), mail.NextAttemptDateUtc);
        Assert.Equal(start.UtcDateTime, mail.ExpiresDateUtc);
        Assert.Equal(owner.Id, mail.TenantUserId);
        Assert.Equal(owner.User.Email, mail.RecipientEmail);
        Assert.Contains("&lt;script&gt;", mail.HtmlBody);
        Assert.DoesNotContain("private notes", mail.HtmlBody);

        var original = await calendar.GetById(id, default);
        await calendar.Update(id, new(original.Etag, "Moved", "", "UTC", StartUtc: start.AddHours(1),
            EndUtc: start.AddHours(2)), default);
        var moved = await Pending().SingleAsync();
        Assert.NotEqual(mail.Id, moved.Id);
        Assert.Equal(start.UtcDateTime.AddMinutes(55), moved.NextAttemptDateUtc);
        await Assert.ThrowsAsync<ApiErrorException>(() => calendar.Delete(id, original.Etag, default));
        Assert.Equal(moved.Id, (await Pending().SingleAsync()).Id);

        await calendar.SetCompletion(id, (await calendar.GetById(id, default)).Etag, true, default);
        Assert.Empty(await Pending().ToListAsync());
        await calendar.SetCompletion(id, (await calendar.GetById(id, default)).Etag, false, default);
        Assert.Equal(moved.Id, (await Pending().SingleAsync()).Id);
        await calendar.Delete(id, (await calendar.GetById(id, default)).Etag, default);
        Assert.Empty(await Pending().ToListAsync());
    }

    [Fact]
    public async Task AllDayAndProjectedOccurrencesUseLocalMidnightAndDoNotDuplicate()
    {
        var first = new DateOnly(2040, 3, 7);
        await calendar.Create(new("Meeting", "", "America/Vancouver", first, Recurrence: "weekly",
            RecurrenceCount: 4, ReminderMode: "custom", Reminders: [new("email", 0)]), default);
        var query = new CalendarGetAllRequestDto { From = first, Days = 32, Zone = "America/Vancouver" };
        await calendar.GetAll(query, default);
        await calendar.GetAll(query, default);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(query.Zone);
        var reminders = await Pending().OrderBy(m => m.NextAttemptDateUtc).ToListAsync();
        Assert.Equal(4, reminders.Count);
        for (var i = 0; i < reminders.Count; i++)
            Assert.Equal(TimeZoneInfo.ConvertTimeToUtc(first.AddDays(i * 7).ToDateTime(TimeOnly.MinValue), zone),
                reminders[i].NextAttemptDateUtc);
    }

    [Fact]
    public async Task MembershipRequiredForQueueAndRejectedWriteRollsBack()
    {
        owner.Tenant.IsActive = false;
        await tenant.SaveChangesAsync();
        await Assert.ThrowsAsync<ApiErrorException>(() => calendar.Create(new("Meeting", "", "UTC",
            StartUtc: start, EndUtc: start.AddHours(1), ReminderMode: "custom", Reminders: [new("email", 5)]), default));
        Assert.Empty(await Pending().ToListAsync());
        Assert.Empty(await provider.GetRequiredService<PlanningDbContext>().Records.AsNoTracking().ToListAsync());
    }

    private IQueryable<EmailOutbox> Pending() =>
        tenant.EmailOutboxes.AsNoTracking().Where(mail => mail.Status == ControlPlaneMessageStatus.Pending);

    public void Dispose()
    {
        provider.Dispose();
        planning.Dispose();
        control.Dispose();
    }
}
