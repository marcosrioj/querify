using Microsoft.EntityFrameworkCore;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Microsoft.Extensions.DependencyInjection;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Planning.Dtos.TaskItem;
using Querify.Planning.Portal.Business.Activity.Abstractions;
using Querify.Planning.Portal.Business.TaskItem.Abstractions;
using Xunit;

namespace Querify.Planning.Portal.Test.IntegrationTests.Tests.TaskItem;

public sealed class TaskCommandQueryTests
{
    private static readonly DateOnly Today = new(2026, 12, 19);

    [Fact]
    public async Task DescriptionPatchPreservesCompletionAndDeadlineAndRecordsOnlyRealChanges()
    {
        using var setup = new PlanningFixture();
        using var scope = setup.Open();
        var tasks = scope.GetRequiredService<ITaskItemService>();
        var log = scope.GetRequiredService<IActivityService>();
        var id = await tasks.Create(new("inbox", "Review", "- [x] Step", Today, true,
            Deadline: Today.AddDays(1)), default);
        var before = await tasks.GetById(id, default);
        foreach (var invalid in new[] { "bad\0data", new string('a', 8193) })
            Assert.Equal(422, (await Assert.ThrowsAsync<ApiErrorException>(() =>
                tasks.UpdateDescription(id, new(before.Etag, invalid), default))).ErrorCode);

        await tasks.UpdateDescription(id, new(before.Etag, "- [ ] Step"), default);
        var after = await tasks.GetById(id, default);
        Assert.True(after.Completed);
        Assert.Equal(before.CompletedUtc, after.CompletedUtc);
        Assert.Equal(before.DueDate, after.DueDate);
        Assert.Equal(before.Deadline, after.Deadline);
        Assert.Equal(before.ListId, after.ListId);
        Assert.Equal("- [ ] Step", after.Description);
        await tasks.UpdateDescription(id, new(after.Etag, after.Description), default);
        Assert.Equal(after.Etag, (await tasks.GetById(id, default)).Etag);
        var update = Assert.Single((await log.GetAll(new() { RecordId = id, Action = "update" }, default)).Items);
        Assert.Equal("portal", update.Source);
        Assert.Equal("Description: - [x] Step → - [ ] Step", update.Details);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MembershipAloneDoesNotExposeAnotherPlanner(bool otherTenant)
    {
        using var setup = new PlanningFixture();
        using var owner = setup.Open();
        var tasks = owner.GetRequiredService<ITaskItemService>();
        var list = await tasks.CreateList("Personal", default);
        var id = await tasks.Create(new(list.ToString(), "Private", "", Today, false), default);
        var record = await tasks.GetById(id, default);

        using var guest = setup.Open(otherTenant ? Guid.NewGuid() : setup.Tenant, otherTenant ? setup.User : Guid.NewGuid());
        var denied = guest.GetRequiredService<ITaskItemService>();
        Assert.Empty((await denied.GetAll(new(), default)).Tasks);
        Assert.Empty((await guest.GetRequiredService<IActivityService>().GetAll(new(), default)).Items);
        Assert.Equal(404, (await Assert.ThrowsAsync<ApiErrorException>(() =>
            denied.Delete(id, record.Etag, default))).ErrorCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<ApiErrorException>(() =>
            denied.Create(new(list.ToString(), "Foreign list", "", Today, false), default))).ErrorCode);
    }

    [Fact]
    public async Task DashboardCountsEarlierDateOnceAndPagesBeforeReadingDetails()
    {
        using var setup = new PlanningFixture();
        using var scope = setup.Open();
        var tasks = scope.GetRequiredService<ITaskItemService>();
        await tasks.Create(new("inbox", "A", "", Today, false, Deadline: Today.AddDays(-1)), default);
        await tasks.Create(new("inbox", "B", "", null, true, Deadline: Today), default);
        await tasks.Create(new("inbox", "C", "", Today.AddDays(7), false), default);
        await tasks.Create(new("inbox", "D", "", Today.AddDays(8), false), default);
        var page = await tasks.GetAll(new() { Today = Today, PageSize = 1, Page = 2 }, default);
        Assert.Equal(4, page.TotalCount);
        var completed = Assert.Single(page.Tasks);
        Assert.Equal("B", completed.Title);
        Assert.Equal(TimeSpan.Zero, completed.UpdatedUtc?.Offset);
        Assert.Equal(TimeSpan.Zero, completed.CompletedUtc?.Offset);
        Assert.Equal(new TaskSummaryDto(1, 1, 1, 1), page.Summary);
        var future = await tasks.GetAll(new() { Today = Today, Period = "next" }, default);
        Assert.Equal("C", Assert.Single(future.Tasks).Title);
    }

    [Fact]
    public async Task CompletingADayChecksTheNextDateAndOnlyUpdatesOneRecord()
    {
        using var setup = new PlanningFixture();
        using var scope = setup.Open();
        var tasks = scope.GetRequiredService<ITaskItemService>();
        var id = await tasks.Create(new("inbox", "Repeat", "", Today, false, Recurrence: "weekly",
            RecurrenceCount: 3, RecurrenceDays: ["MO", "SA"]), default);
        var row = await tasks.GetById(id, default);
        Assert.Equal(Today.AddDays(2), row.NextDate);
        await Assert.ThrowsAsync<ApiErrorException>(() =>
            tasks.CompleteDay(id, new(row.Etag, "inbox", Today, Today.AddDays(7)), default));
        using var second = setup.Open();
        var edit = second.GetRequiredService<ITaskItemService>();
        Assert.True(await edit.CompleteDay(id, new(row.Etag, "inbox", Today, Today.AddDays(2)), default));
        Assert.Equal(2, (await edit.GetAll(new() { Completed = false }, default)).TotalCount);
        Assert.Equal(409, (await Assert.ThrowsAsync<ApiErrorException>(() =>
            edit.SetCompletion(id, row.Etag, false, default))).ErrorCode);
    }

    [Fact]
    public async Task ReplayedMailDoesNotRecreateADeletedTask()
    {
        using var setup = new PlanningFixture();
        using var scope = setup.Open();
        var tasks = scope.GetRequiredService<ITaskItemService>();
        var draft = new TaskCreateRequestDto("inbox", "Review", "", Today, false);
        var id = await tasks.Create(draft, default, "gmail", externalId: "message-1");
        await tasks.Delete(id, (await tasks.GetById(id, default)).Etag, default);
        Assert.Equal(id, await tasks.Create(draft, default, "gmail", externalId: "message-1"));
        Assert.Empty((await tasks.GetAll(new(), default)).Tasks);
    }

    [Fact]
    public async Task OpenSeriesUsesSmallWindowsAndNeverResurrectsADeletedOccurrence()
    {
        using var setup = new PlanningFixture();
        using var owner = setup.Open();
        var tasks = owner.GetRequiredService<ITaskItemService>();
        var db = owner.GetRequiredService<PlanningDbContext>();
        var id = await tasks.Create(new("inbox", "Review", "", Today, false, Recurrence: "daily"), default);
        Assert.Equal(2, await db.Records.CountAsync());
        await tasks.Delete(id, (await tasks.GetById(id, default)).Etag, default);
        var from = Today.AddDays(3000);
        var query = new TaskGetAllRequestDto { From = from, To = from.AddDays(2) };
        using var guest = setup.Open(user: Guid.NewGuid());
        Assert.Empty((await guest.GetRequiredService<ITaskItemService>().GetAll(query, default)).Tasks);
        var rows = (await tasks.GetAll(query, default)).Tasks;
        Assert.Equal(2, rows.Length);
        Assert.Equal(from.AddDays(2), rows[1].NextDate);
        Assert.Equal(4, await db.Records.CountAsync());
        await tasks.Delete(Guid.Parse(rows[0].Id), rows[0].Etag, default);
        Assert.Equal(rows[1].Id, Assert.Single((await tasks.GetAll(query, default)).Tasks).Id);
        Assert.Empty((await tasks.GetAll(new() { From = Today, To = Today.AddDays(1) }, default)).Tasks);
        Assert.Equal(3, (await owner.GetRequiredService<IActivityService>().GetAll(new(), default)).TotalCount);
    }

    [Fact]
    public async Task CountAppliesToOriginalSeriesWhenOpeningALaterMonth()
    {
        using var setup = new PlanningFixture();
        using var owner = setup.Open();
        var tasks = owner.GetRequiredService<ITaskItemService>();
        var january = new DateOnly(2028, 1, 31);
        await tasks.Create(new("inbox", "Monthly", "", january, false, Recurrence: "monthly", RecurrenceCount: 3), default);
        var page = await tasks.GetAll(new() { From = january.AddMonths(3), To = january.AddMonths(11) }, default);
        Assert.Equal(new DateOnly(2028, 5, 31), Assert.Single(page.Tasks).DueDate);
    }
}
