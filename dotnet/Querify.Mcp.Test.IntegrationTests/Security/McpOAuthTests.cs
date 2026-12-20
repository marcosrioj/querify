using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Database;
using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Entities;
using Querify.Mcp.Server.Extensions;
using Querify.Mcp.Server.Infrastructure;
using Querify.Models.Common.Enums;
using Querify.Models.QnA.Enums;
using Querify.Models.Tenant.Enums;
using Querify.Models.User.Dtos.User;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Tenant.Portal.Business.User.Queries.GetUserProfile;
using Querify.QnA.Common.Domain.Entities;
using Querify.QnA.Common.Persistence.QnADb.DbContext;
using Xunit;
using Workspace = Querify.Common.EntityFramework.Tenant.Entities.Tenant;

namespace Querify.Mcp.Test.IntegrationTests.Security;

public sealed partial class McpOAuthTests : IAsyncLifetime
{
    private const string Issuer = "https://issuer.example.test/";
    private const string Resource = "https://mcp.example.test/api/mcp";
    private readonly SqliteInMemoryDatabase tenants = new();
    private readonly SqliteInMemoryDatabase planning = new();
    private readonly SqliteInMemoryDatabase knowledge = new();
    private readonly RSA signing = RSA.Create(2048);
    private readonly Guid tenant = Guid.NewGuid();
    private readonly Guid space = Guid.NewGuid();
    private WebApplication app = null!;
    private HttpClient client = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Host.UseDefaultServiceProvider(options =>
        {
            options.ValidateOnBuild = true;
            options.ValidateScopes = true;
        });
        builder.WebHost.UseTestServer();
        builder.Configuration["JwtAuthentication:Authority"] = Issuer;
        builder.Configuration["JwtAuthentication:Audience"] = Resource;
        builder.Configuration["McpServer:EnableWriteTools"] = "true";
        builder.Services.AddQuerifyMcpServer(builder.Configuration);
        builder.Services.AddMcpOAuth(builder.Configuration);
        builder.Services.AddTransient<IPipelineBehavior<UsersGetUserProfileQuery, UserProfileDto?>>(services =>
            new ProfileProbe(this, services.GetRequiredService<TenantDbContext>(), services.GetRequiredService<IHttpContextAccessor>()));
        var config = new OpenIdConnectConfiguration { Issuer = Issuer };
        config.SigningKeys.Add(new RsaSecurityKey(signing) { KeyId = "test" });
        builder.Services.PostConfigure<JwtBearerOptions>("Bearer", options =>
            options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(config));
        builder.Services.Replace(ServiceDescriptor.Singleton(SqliteInMemoryDbContextFactory.CreateOptions<TenantDbContext>(tenants)));
        builder.Services.Replace(ServiceDescriptor.Singleton(SqliteInMemoryDbContextFactory.CreateOptions<PlanningDbContext>(planning)));
        builder.Services.Replace(ServiceDescriptor.Singleton(SqliteInMemoryDbContextFactory.CreateOptions<QnADbContext>(knowledge)));
        app = builder.Build();
        app.Use(async (context, next) =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Loopback;
            await next();
        });
        app.MapQuerifyMcp();
        await app.StartAsync();

        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var user = Guid.NewGuid();
        services.GetRequiredService<McpSessionContext>().Set(tenant, user, "Tester");
        var db = services.GetRequiredService<TenantDbContext>();
        await db.Database.EnsureCreatedAsync();
        db.Users.Add(new User
        {
            Id = user, ExternalId = "oauth|test", GivenName = "Tester", Email = "test@example.test"
        });
        db.Tenants.Add(new Workspace
        {
            Id = tenant, Name = "Test", Slug = "test", Edition = TenantEdition.Free,
            Module = ModuleEnum.QnA, ConnectionString = "synthetic"
        });
        db.TenantUsers.Add(new TenantUser { TenantId = tenant, UserId = user, Role = TenantUserRoleType.Member });
        await db.SaveChangesAsync();
        await services.GetRequiredService<PlanningDbContext>().Database.EnsureCreatedAsync();
        var qna = services.GetRequiredService<QnADbContext>();
        await qna.Database.EnsureCreatedAsync();
        qna.Spaces.Add(new Space
        {
            Id = space, TenantId = tenant, Slug = "research", Name = "Research", Language = "en",
            AcceptsQuestions = true, AcceptsAnswers = true, Visibility = VisibilityScope.Internal,
            Status = SpaceStatus.Draft
        });
        await qna.SaveChangesAsync();

        client = app.GetTestClient();
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json, text/event-stream");
        client.DefaultRequestHeaders.Add("MCP-Protocol-Version", "2025-11-25");
        client.DefaultRequestHeaders.Add("X-Tenant-Id", tenant.ToString());
    }

    public async Task DisposeAsync()
    {
        client?.Dispose();
        if (app != null) await app.DisposeAsync();
        signing.Dispose();
        tenants.Dispose();
        planning.Dispose();
        knowledge.Dispose();
    }

    private void SignIn(string scopes, string audience = Resource, string subject = "oauth|test", int minutes = 5) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            IssueToken(scopes, audience, subject, minutes));

    private string IssueToken(string scopes, string audience = Resource, string subject = "oauth|test", int minutes = 5,
        string issuer = Issuer)
    {
        var jwt = new JwtSecurityToken(issuer, audience, [new Claim("sub", subject), new Claim("scope", scopes)],
            expires: DateTime.UtcNow.AddMinutes(minutes),
            signingCredentials: new SigningCredentials(new RsaSecurityKey(signing) { KeyId = "test" },
                SecurityAlgorithms.RsaSha256));
        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    private Task<HttpResponseMessage> Request(string method = "tools/list", object? parameters = null) =>
        client.PostAsJsonAsync("/api/mcp", new { jsonrpc = "2.0", id = 1, method, @params = parameters ?? new { } });

    private static async Task<JsonElement> Read(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {text}");
        if (response.Content.Headers.ContentType?.MediaType == "text/event-stream")
            text = text.Split('\n').Last(line => line.StartsWith("data:", StringComparison.Ordinal))[5..];
        var body = JsonSerializer.Deserialize<JsonElement>(text);
        Assert.True(body.TryGetProperty("result", out var result), text);
        return result;
    }

    private async Task<JsonElement> Call(string name, object arguments, bool error = false)
    {
        var result = await Read(await Request("tools/call", new { name, arguments }));
        Assert.True((result.TryGetProperty("isError", out var failed) && failed.GetBoolean()) == error, result.ToString());
        Assert.True(result.GetProperty("_meta").GetProperty("interactionId").TryGetGuid(out _));
        return result;
    }

    [Fact]
    public async Task TenantToolsReadTheWorkspaceSelectedForEachRequest()
    {
        var second = Guid.NewGuid();
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TenantDbContext>();
            var member = db.TenantUsers.Single();
            scope.ServiceProvider.GetRequiredService<McpSessionContext>().Set(tenant, member.UserId, "Tester");
            member.Role = TenantUserRoleType.Owner;
            db.Tenants.Single().ClientKey = "first-key";
            db.Tenants.Add(new Workspace
            {
                Id = second, Name = "Second", Slug = "second", Edition = TenantEdition.Free,
                Module = ModuleEnum.QnA, ConnectionString = "synthetic", ClientKey = "second-key"
            });
            db.TenantUsers.Add(new TenantUser { TenantId = second, UserId = member.UserId, Role = TenantUserRoleType.Owner });
            db.TenantSubscriptions.AddRange(
                new TenantSubscription { TenantId = tenant, PlanCode = "first-plan" },
                new TenantSubscription { TenantId = second, PlanCode = "second-plan" });
            await db.SaveChangesAsync();
        }

        SignIn("tenant:read");
        foreach (var (selected, key, plan) in new[] { (tenant, "first-key", "first-plan"), (second, "second-key", "second-plan") })
        {
            client.DefaultRequestHeaders.Remove("X-Tenant-Id");
            client.DefaultRequestHeaders.Add("X-Tenant-Id", selected.ToString());
            var member = Assert.Single(Data(await Call("tenant_list_members", new { })).EnumerateArray());
            Assert.Equal(selected, member.GetProperty("tenantId").GetGuid());
            Assert.True(member.GetProperty("isCurrentUser").GetBoolean());
            Assert.Equal(key, Data(await Call("tenant_get_client_key", new { })).GetString());
            var summary = Data(await Call("tenant_get_billing_summary", new { }));
            Assert.Equal(selected, summary.GetProperty("tenantId").GetGuid());
            Assert.Equal(plan, summary.GetProperty("currentPlanCode").GetString());
            var subscription = Data(await Call("tenant_get_subscription", new { }));
            Assert.Equal(selected, subscription.GetProperty("tenantId").GetGuid());
            Assert.Equal(plan, subscription.GetProperty("planCode").GetString());
        }
    }

    [Fact]
    public async Task TenantToolsAllowMembersToListMembersButDenyKeysAndBilling()
    {
        SignIn("tenant:read");
        var member = Assert.Single(Data(await Call("tenant_list_members", new { })).EnumerateArray());
        Assert.Equal(tenant, member.GetProperty("tenantId").GetGuid());
        Assert.Equal("Member", member.GetProperty("role").GetString());
        foreach (var tool in new[] { "tenant_get_client_key", "tenant_get_billing_summary", "tenant_get_subscription" })
        {
            var denied = await Call(tool, new { }, error: true);
            Assert.DoesNotContain(tenant.ToString(), denied.ToString());
        }
    }

    [Fact]
    public async Task TenantToolsRequireTenantReadAndRejectWorkspaceArguments()
    {
        string[] tools = ["tenant_list_members", "tenant_get_client_key", "tenant_get_billing_summary", "tenant_get_subscription"];
        SignIn("planning:read");
        foreach (var tool in tools)
            Assert.Contains("Insufficient scope", (await Call(tool, new { }, error: true)).ToString());

        SignIn("tenant:read");
        foreach (var tool in tools)
            Assert.Contains("Unknown argument", (await Call(tool, new { tenantId = Guid.NewGuid() }, error: true)).ToString());
    }

    [Fact]
    public async Task DiscoveryAndAudienceAreBoundToTheConfiguredResource()
    {
        var response = await Request();
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("https://mcp.example.test/.well-known/oauth-protected-resource/api/mcp",
            response.Headers.WwwAuthenticate.ToString());
        var metadata = await client.GetFromJsonAsync<JsonElement>("/.well-known/oauth-protected-resource/api/mcp");
        Assert.Equal(Resource, metadata.GetProperty("resource").GetString());
        Assert.Equal(Issuer, metadata.GetProperty("authorization_servers")[0].GetString());
        SignIn("planning:read", "https://portal.example.test/");
        Assert.Equal(HttpStatusCode.Unauthorized, (await Request()).StatusCode);
        SignIn("planning:read", minutes: -1);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Request()).StatusCode);
        SignIn("openid profile");
        Assert.Equal(HttpStatusCode.Forbidden, (await Request()).StatusCode);
        SignIn("planning:read", subject: "oauth|other");
        Assert.Equal(HttpStatusCode.Forbidden, (await Request()).StatusCode);
        SignIn("planning:read");
        client.DefaultRequestHeaders.Remove("X-Tenant-Id");
        Assert.Equal(HttpStatusCode.BadRequest, (await Request()).StatusCode);
        client.DefaultRequestHeaders.Add("X-Tenant-Id", Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.Forbidden, (await Request()).StatusCode);
    }

    [Fact]
    public async Task DiscoveryAndInvocationEnforceIndependentScopesAndMembership()
    {
        SignIn("planning:read");
        var result = await Read(await Request());
        var names = result.GetProperty("tools").EnumerateArray().Select(t => t.GetProperty("name").GetString()).Order();
        Assert.Equal(["events_list", "task_occurrences", "tasks_list"], names);
        await Call("task_create", new { detail = "Not authorized." }, true);
        await Call("mail_send", new { detail = "Not authorized." }, true);
        await Call("tasks_list", new { tenantId = Guid.NewGuid() }, true);
        SignIn("mail:send");
        var mail = await Read(await Request());
        Assert.Equal(4, mail.GetProperty("tools").GetArrayLength());
        await Call("mail_get", new { messageId = "test" }, true);
        client.DefaultRequestHeaders.Add("Origin", "https://other.example.test");
        Assert.Equal(HttpStatusCode.Forbidden, (await Request()).StatusCode);
    }

    [Fact]
    public async Task ARemovedMembershipCannotReuseAnUnexpiredToken()
    {
        SignIn("tenant:read knowledge:read");
        await Call("tenant_get_profile", new { });
        await Call("qna_list_spaces", new { tenantId = Guid.NewGuid() }, true);
        await Call("qna_list_spaces", new { tenantId = tenant }, true);
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<McpSessionContext>().Set(tenant, Guid.NewGuid(), "Administrator");
        var db = services.GetRequiredService<TenantDbContext>();
        db.TenantUsers.Remove(db.TenantUsers.Single());
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await Request()).StatusCode);
    }

    [Fact]
    public async Task ActivityCannotBypassMailboxPermissions()
    {
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var user = services.GetRequiredService<TenantDbContext>().Users.Single().Id;
        services.GetRequiredService<McpSessionContext>().Set(tenant, user, "Tester");
        var log = services.GetRequiredService<Querify.Planning.Portal.Business.Activity.Abstractions.IActivityService>();
        await log.Add(null, "mail", "Private subject", "gmail", "mail_send", "Synthetic content", CancellationToken.None);
        SignIn("activity:read");
        var hidden = await Call("activity_list", new { source = "gmail" });
        Assert.DoesNotContain("Private subject", hidden.ToString());
        Assert.DoesNotContain("Synthetic content", hidden.ToString());
        SignIn("activity:read mail:read");
        Assert.Contains("Synthetic content", (await Call("activity_list", new { source = "gmail" })).ToString());
    }

    [Fact]
    public async Task PlanningWritesRequireSafeDetailsAndCreateAnInteraction()
    {
        SignIn("planning:read planning:write activity:read activity:write");
        var task = new { listId = "inbox", title = "Check invoice", description = "", completed = false, dueDate = (string?)null };
        await Call("task_create", new { task }, true);
        await Call("task_create", new { task, detail = "Bearer placeholder" }, true);
        var created = await Call("task_create", new { task, detail = "Requested reminder" });
        var interactionId = created.GetProperty("_meta").GetProperty("interactionId").GetGuid();
        var tasks = await Call("tasks_list", new { limit = 1 });
        Assert.Contains("Check invoice", tasks.ToString());
        await Call("activity_append", new { interactionId, detail = "Confirmed in Inbox" });
        var activity = await Call("activity_list", new { interactionId });
        Assert.Contains("Confirmed in Inbox", activity.ToString());
        Assert.Contains("Requested reminder", activity.ToString());
        Assert.DoesNotContain("Bearer placeholder", (await Call("activity_list", new { })).ToString());
    }

    [Fact]
    public async Task OnlyTheSelectedLocalOccurrenceChangesAndTheOldEtagExpires()
    {
        SignIn("planning:read planning:write");
        var range = new { from = "2026-04-01", to = "2026-04-05", zone = "UTC" };
        var calendar = new
        {
            title = "Review", description = ExampleText, zone = "UTC", dueDate = range.from,
            recurrence = "daily", recurrenceCount = 2
        };
        await Call("event_create", new { @event = calendar, detail = "Schedule two reviews" });
        var page = Data(await Call("events_list", range)).GetProperty("events");
        Assert.Equal(2, page.GetArrayLength());
        var id = page[0].GetProperty("id").GetGuid();
        var completion = new { etag = page[0].GetProperty("etag").GetString(), completed = true };
        await Call("event_completion", new { id, completion, detail = "Finish the first review" });
        await Call("event_completion", new { id, completion, detail = "Duplicate request" }, true);
        var updated = Data(await Call("events_list", range)).GetProperty("events");
        Assert.True(updated[0].GetProperty("completed").GetBoolean());
        Assert.False(updated[1].GetProperty("completed").GetBoolean());
        Assert.All(updated.EnumerateArray(), item => Assert.Equal(ExampleText, item.GetProperty("description").GetString()));
    }

    private static JsonElement Data(JsonElement result) =>
        JsonSerializer.Deserialize<JsonElement>(result.GetProperty("content")[0].GetProperty("text").GetString()!);

    [Fact]
    public async Task QuestionDraftsUseTheWorkspaceSpaceAndRejectStaleVersions()
    {
        SignIn("knowledge:read knowledge:write");
        await Call("qna_list_sources", new { });
        await Call("qna_list_spaces", new { });
        var entry = new { spaceId = space, question = "Time?", answer = "Ten minutes", tags = new[] { "Review", "review" } };
        await Call("question_create", new { entry, detail = "Record duration" });
        var tags = await Call("question_tags", new { });
        Assert.Contains("review", tags.ToString());
        var list = await Call("questions_list", new { search = "minutes", tag = "review" });
        var data = Data(list);
        var row = data.GetProperty("items")[0];
        Assert.Equal(1, row.GetProperty("tags").GetArrayLength());
        var id = row.GetProperty("id").GetGuid();
        var version = row.GetProperty("version").GetString();
        var edit = new { question = "Time?", answer = (string?)null, tags = Array.Empty<string>(), version };
        await Call("question_update", new { id, entry = edit, detail = "Reopen question" });
        await Call("question_delete", new { id, version, detail = "Stale version" }, true);
        var updated = await Call("question_get", new { id });
        var current = Data(updated);
        var restored = edit with { tags = new[] { "review" }, version = current.GetProperty("version").GetString() };
        await Call("question_update", new { id, entry = restored, detail = "Restore the tag" });
        var retagged = Data(await Call("question_get", new { id }));
        Assert.Equal("review", retagged.GetProperty("tags")[0].GetString());
        await Call("question_delete", new { id, version = retagged.GetProperty("version").GetString(), detail = "Confirmed deletion" });
        await Call("question_get", new { id }, true);
    }
}
