using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Planning.Common.Domain.Entities;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Portal.Business.Activity.Abstractions;
using Querify.Planning.Portal.Business.Calendar.Abstractions;
using Querify.Planning.Portal.Business.TaskItem.Abstractions;
using Xunit;

namespace Querify.Planning.Portal.Test.IntegrationTests.Tests.TenantIntegrity;

public sealed class PlanningOwnershipTests
{
    [Theory]
    [InlineData("record", true)]
    [InlineData("record", false)]
    [InlineData("list", true)]
    [InlineData("list", false)]
    [InlineData("activity", true)]
    [InlineData("activity", false)]
    public async Task TrackedOwnerMismatchReturnsGenericForbidden(string entity, bool otherWorkspace)
    {
        using var setup = new PlanningFixture();
        using var scope = setup.Open();
        var db = scope.GetRequiredService<PlanningDbContext>();
        var tenant = otherWorkspace ? Guid.NewGuid() : setup.Tenant;
        var user = otherWorkspace ? setup.User : Guid.NewGuid();
        object row = entity switch
        {
            "record" => new PlanningRecord
            {
                TenantId = tenant, UserId = user, Kind = "task", Title = "Task", Description = ""
            },
            "list" => new TaskList { TenantId = tenant, UserId = user, Title = "List" },
            "activity" => new PlanningActivity
            {
                TenantId = tenant, UserId = user, Kind = "task", Title = "Task", Action = "create",
                Details = "", Source = "portal", Status = "success"
            },
            _ => throw new ArgumentOutOfRangeException(nameof(entity))
        };
        db.Add(row);

        var error = await Assert.ThrowsAsync<ApiErrorException>(() => db.SaveChangesAsync());
        Assert.Equal(403, error.ErrorCode);
        Assert.Equal("The selected workspace is not available for the current user.", error.Message);
        foreach (var id in new[] { tenant, user, setup.Tenant, setup.User })
            Assert.DoesNotContain(id.ToString(), error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ServiceMutationsCannotReachForeignRowsEvenWithValidRevisions(bool otherWorkspace)
    {
        using var setup = new PlanningFixture();
        using var owner = setup.Open();
        var tasks = owner.GetRequiredService<ITaskItemService>();
        var calendar = owner.GetRequiredService<ICalendarService>();
        var taskId = await tasks.Create(new("inbox", "Task", "", null, false), default);
        var eventId = await calendar.Create(new("Event", "", "UTC", new DateOnly(2030, 4, 1)), default);
        var task = await tasks.GetById(taskId, default);
        var appointment = await calendar.GetById(eventId, default);

        using var other = otherWorkspace ? setup.Open(tenant: Guid.NewGuid()) : setup.Open(user: Guid.NewGuid());
        foreach (var id in new[] { taskId, Guid.NewGuid() })
            await NotFound(() => other.GetRequiredService<ITaskItemService>().Delete(id, task.Etag, default));
        foreach (var id in new[] { eventId, Guid.NewGuid() })
            await NotFound(() => other.GetRequiredService<ICalendarService>().Delete(id, appointment.Etag, default));

        Assert.Equal(task.Etag, (await tasks.GetById(taskId, default)).Etag);
        Assert.Equal(appointment.Etag, (await calendar.GetById(eventId, default)).Etag);
    }

    [Theory]
    [InlineData("missing", false)]
    [InlineData("workspace", false)]
    [InlineData("workspace", true)]
    [InlineData("user", false)]
    [InlineData("user", true)]
    [InlineData("kind", false)]
    [InlineData("kind", true)]
    public async Task ActivityLinksHideForeignAndMissingRecords(string mismatch, bool tracked)
    {
        using var setup = new PlanningFixture();
        using var owner = setup.Open();
        var id = mismatch == "missing" ? Guid.NewGuid() : await owner.GetRequiredService<ITaskItemService>()
            .Create(new("inbox", "Task", "", null, false), default);
        using var other = setup.Open(mismatch == "workspace" ? Guid.NewGuid() : setup.Tenant,
            mismatch == "user" ? Guid.NewGuid() : setup.User);
        var db = other.GetRequiredService<PlanningDbContext>();
        if (tracked)
            await db.Records.IgnoreQueryFilters().SingleAsync(r => r.Id == id);
        var log = other.GetRequiredService<IActivityService>();
        var kind = mismatch == "kind" ? "event" : "task";
        await NotFound(() => log.Add(id, kind, "Task", "portal", "update", "", default));
    }

    [Fact]
    public async Task ActivityCanStillReferenceTheOwnersDeletedRecordInANewScope()
    {
        using var setup = new PlanningFixture();
        using var owner = setup.Open();
        var tasks = owner.GetRequiredService<ITaskItemService>();
        var id = await tasks.Create(new("inbox", "Task", "", null, false), default);
        await tasks.Delete(id, (await tasks.GetById(id, default)).Etag, default);

        using var history = setup.Open();
        var log = history.GetRequiredService<IActivityService>();
        var entry = await log.Add(id, "task", "Task", "portal", "note", "Archived", default);
        Assert.Contains((await log.GetAll(new() { RecordId = id }, default)).Items, item => item.Id == entry);
    }

    private static async Task NotFound(Func<Task> action)
    {
        var error = await Assert.ThrowsAsync<ApiErrorException>(action);
        Assert.Equal(404, error.ErrorCode);
        Assert.Equal("Planning record was not found.", error.Message);
    }
}
