using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Database;
using Querify.Models.Planning.Dtos.Calendar;
using Querify.Models.Planning.Dtos.TaskItem;
using Querify.Models.QnA.Enums;
using Querify.QnA.Common.Persistence.QnADb.DbContext;
using Xunit;
using QnAPortal = Querify.QnA.Portal.Api.Program;

namespace Querify.Integrations.Portal.Test.IntegrationTests.Tests.Portal;

public sealed partial class TenantPortalHttpTests
{
    private const string Edited = "  - [x] A  \r\n  - [ ] B\r\n";

    [Theory]
    [InlineData(Tasks)]
    [InlineData(Events)]
    public async Task DescriptionPatchRequiresTheOwnerAndCurrentRevision(string path)
    {
        using var user = Client(owner, workspace);
        using var other = Client(colleague, workspace);
        var date = new DateOnly(2028, 1, 2);
        using var created = path == Tasks
            ? await user.PostAsJsonAsync(path, new TaskCreateRequestDto("inbox", "Private", "- [ ] A", date, false))
            : await user.PostAsJsonAsync(path, new CalendarCreateRequestDto("Private", "- [ ] A", "UTC", date));
        var id = await created.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<Guid>();
        var detail = $"{path}/{id}";
        var route = $"{detail}/description";
        var etag = (await user.GetFromJsonAsync<JsonElement>(detail)).GetProperty("etag").GetString();
        var patch = new { etag, description = Edited, completed = true };
        Assert.Equal(HttpStatusCode.NotFound, (await other.PatchAsJsonAsync(route, patch)).StatusCode);
        using var saved = await user.PatchAsJsonAsync(route, patch);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(id, await saved.Content.ReadFromJsonAsync<Guid>());
        Assert.Equal(HttpStatusCode.Conflict, (await user.PatchAsJsonAsync(route, patch)).StatusCode);
        var result = await user.GetFromJsonAsync<JsonElement>(detail);
        Assert.Equal(Edited, result.GetProperty("description").GetString());
        Assert.NotEqual(etag, result.GetProperty("etag").GetString());
        Assert.False(result.GetProperty("completed").GetBoolean());
    }

    [Fact]
    public async Task QnaTextPatchComparesExactSourceAndStaysInWorkspace()
    {
        using var database = new SqliteInMemoryDatabase();
        await using var host = new WebApplicationFactory<QnAPortal>().WithWebHostBuilder(builder =>
        {
            ConfigurePortal(builder);
            builder.ConfigureTestServices(services =>
            {
                foreach (var service in services.Where(s => s.ServiceType == typeof(IHostedService)
                             && s.ImplementationType?.Assembly.GetName().Name == "MassTransit").ToArray())
                    services.Remove(service);
                services.Replace(ServiceDescriptor.Singleton(SqliteInMemoryDbContextFactory.CreateOptions<QnADbContext>(database)));
            });
        });
        await using var scope = host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<QnADbContext>().Database.EnsureCreatedAsync();
        using var member = Client(host, colleague, workspace);
        using var other = Client(host, owner, alternate);
        foreach (var client in new[] { member, other })
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd("PortalTest/1.0");
            client.DefaultRequestHeaders.Add("X-Forwarded-For", "192.0.2.1");
        }
        const string original = "- [ ] A";

        async Task<Guid> Create(string resource, object body)
        {
            using var response = await member.PostAsJsonAsync($"/api/qna/{resource}", body);
            return await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<Guid>();
        }

        var spaceId = await Create("space", new
        {
            name = "Example", language = "en", summary = original, status = SpaceStatus.Active,
            acceptsQuestions = true, acceptsAnswers = true
        });
        var questionId = await Create("question", new
        {
            spaceId, title = "Question", summary = original, contextNote = original,
            status = QuestionStatus.Active, originChannel = ChannelKind.Manual, sort = 4
        });
        var answerId = await Create("answer", new
        {
            questionId, headline = "Answer", body = original, contextNote = original,
            kind = AnswerKind.Official, status = AnswerStatus.Active, sort = 2
        });
        foreach (var (resource, id, field) in new[]
                 {
                     ("space", spaceId, "summary"),
                     ("question", questionId, "summary"), ("question", questionId, "contextNote"),
                     ("answer", answerId, "body"), ("answer", answerId, "contextNote")
                 })
        {
            var detail = $"/api/qna/{resource}/{id}";
            var route = $"{detail}/text";
            var patch = new { field, original, text = Edited };
            Assert.Equal(HttpStatusCode.NotFound, (await other.PatchAsJsonAsync(route, patch)).StatusCode);
            using var saved = await member.PatchAsJsonAsync(route, patch);
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
            Assert.Equal(id, await saved.Content.ReadFromJsonAsync<Guid>());
            Assert.Equal(Edited, (await member.GetFromJsonAsync<JsonElement>(detail)).GetProperty(field).GetString());
            Assert.Equal(HttpStatusCode.Conflict, (await member.PatchAsJsonAsync(route, patch)).StatusCode);
            using var undo = await member.PatchAsJsonAsync(route, new { field, original = Edited, text = original });
            Assert.Equal(HttpStatusCode.OK, undo.StatusCode);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await member.PatchAsJsonAsync(route,
                new { field = "status", original, text = "archived" })).StatusCode);
        }
    }
}
