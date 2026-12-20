using Microsoft.Extensions.DependencyInjection;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Planning.Portal.Business.Activity.Abstractions;
using Querify.Planning.Portal.Business.TaskItem.Abstractions;
using Xunit;

namespace Querify.Planning.Portal.Test.IntegrationTests.Tests.Activity;

public sealed class ActivityCommandQueryTests
{
    [Fact]
    public async Task NotesRemainPrivateAndLinkedAfterDeletion()
    {
        using var setup = new PlanningFixture();
        using var scope = setup.Open();
        var tasks = scope.GetRequiredService<ITaskItemService>();
        var log = scope.GetRequiredService<IActivityService>();
        var id = await tasks.Create(new("inbox", "Pay bill", "", null, false), default, "mcp", "Request");
        var entry = Assert.Single((await log.GetAll(new() { RecordId = id, Source = "mcp" }, default)).Items);
        await tasks.Delete(id, (await tasks.GetById(id, default)).Etag, default);
        await log.AddNote(entry.Id, "Paid.", default);
        Assert.Equal(2, (await log.GetAll(new() { InteractionId = entry.Id }, default)).TotalCount);
        using var guest = setup.Open(user: Guid.NewGuid());
        await Assert.ThrowsAsync<ApiErrorException>(() =>
            guest.GetRequiredService<IActivityService>().AddNote(entry.Id, "Foreign note", default));
    }

    [Fact]
    public async Task ChangesFilterContainsFieldEditsAndDeletionsOnly()
    {
        using var setup = new PlanningFixture();
        using var scope = setup.Open();
        var tasks = scope.GetRequiredService<ITaskItemService>();
        var log = scope.GetRequiredService<IActivityService>();
        var id = await tasks.Create(new("inbox", "Before", "", null, false), default);
        var task = await tasks.GetById(id, default);
        await tasks.Update(id, new(task.Etag, task.ListId, "After", "", null, false), default);
        await tasks.Delete(id, (await tasks.GetById(id, default)).Etag, default);
        var changes = await log.GetAll(new() { ChangesOnly = true }, default);
        Assert.Equal(2, changes.TotalCount);
        Assert.Contains(changes.Items, item => item.Action == "delete");
        Assert.Contains(changes.Items, item => item.Details.Contains("Title: Before → After"));
    }
}
