using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Entities;
using Querify.Mcp.Server.Infrastructure;
using Querify.Models.Common.Enums;
using Querify.Models.Tenant.Enums;
using Querify.Models.User.Dtos.User;
using Querify.Tenant.Portal.Business.User.Queries.GetUserProfile;
using Xunit;
using Workspace = Querify.Common.EntityFramework.Tenant.Entities.Tenant;

namespace Querify.Mcp.Test.IntegrationTests.Security;

public sealed partial class McpOAuthTests
{
    private const string WorkspaceHeader = "X-Tenant-Id";
    private const string Discovery = "/.well-known/oauth-protected-resource";
    private const string BasePath = "/api/mcp";
    private string WorkspacePath => $"{BasePath}/w/{tenant:D}";
    private bool revokeDuringCall;
    private string? observedAgent;
    private bool observedForwarding;

    private Task<HttpResponseMessage> SendTo(string path, string? tool = null, object? args = null) =>
        client.PostAsJsonAsync(path, new
        {
            jsonrpc = "2.0", id = 2, method = tool == null ? "tools/list" : "tools/call",
            @params = tool == null ? new object() : new { name = tool, arguments = args ?? new { } }
        });

    [Fact]
    public async Task DiscoveryMatchesTheExactEndpointWithoutDisclosingMembershipOrUsingHostHeaders()
    {
        client.DefaultRequestHeaders.Remove(WorkspaceHeader);
        client.DefaultRequestHeaders.Host = "untrusted.example.test";
        client.DefaultRequestHeaders.Add("X-Forwarded-Host", "untrusted.example.test");
        var original = await client.GetFromJsonAsync<JsonElement>(Discovery + BasePath);
        foreach (var id in new[] { tenant, Guid.NewGuid() })
        {
            var path = $"{BasePath}/w/{id:D}";
            var expected = $"https://mcp.example.test{Discovery}{path}";
            using var response = await SendTo(path);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Contains($"resource_metadata=\"{expected}\"", response.Headers.WwwAuthenticate.ToString());
            var metadata = await client.GetFromJsonAsync<JsonElement>(Discovery + path);
            Assert.Equal($"{Resource}/w/{id:D}", metadata.GetProperty("resource").GetString());
            foreach (var field in new[] { "authorization_servers", "scopes_supported", "bearer_methods_supported" })
                Assert.Equal(original.GetProperty(field).GetRawText(), metadata.GetProperty(field).GetRawText());
        }
        Assert.Equal(Resource, original.GetProperty("resource").GetString());
    }

    [Fact]
    public async Task NoChallengeOrDiscoveryForANonCanonicalUrl()
    {
        foreach (var path in new[] { WorkspacePath + "/", WorkspacePath + "?invalid=1" })
        {
            using var response = await SendTo(path);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Empty(response.Headers.WwwAuthenticate);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Discovery + path)).StatusCode);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EncodedWorkspaceIdCannotAliasTheCanonicalResource(bool authenticated)
    {
        // Kestrel decodes unreserved characters before routing. Preserve the actual request target.
        var encoded = $"{BasePath}/w/%{(int)tenant.ToString()[0]:X2}{tenant.ToString()[1..]}";
        foreach (var metadata in new[] { false, true })
        {
            var context = await app.GetTestServer().SendAsync(http =>
            {
                var prefix = metadata ? Discovery : "";
                http.Request.Method = metadata ? "GET" : "POST";
                http.Request.Path = prefix + WorkspacePath;
                http.Features.Get<IHttpRequestFeature>()!.RawTarget = prefix + encoded;
                if (authenticated) http.Request.Headers.Authorization = "Bearer " + IssueToken("tenant:read");
            });
            Assert.Equal(metadata ? 404 : 400, context.Response.StatusCode);
            Assert.False(context.Response.Headers.ContainsKey("WWW-Authenticate"));
        }
    }

    [Fact]
    public async Task OnlyCanonicalWorkspacePathsCanSelectAWorkspace()
    {
        SignIn("planning:read");
        client.DefaultRequestHeaders.Remove(WorkspaceHeader);
        foreach (var invalid in new[] { "abc", Guid.Empty.ToString(), tenant.ToString("N"),
                     "AAAAAAAA-AAAA-AAAA-AAAA-AAAAAAAAAAAA", $"({tenant:D})" })
        {
            var path = $"{BasePath}/w/{invalid}";
            Assert.Equal(HttpStatusCode.BadRequest, (await SendTo(path)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Discovery + path)).StatusCode);
        }

        foreach (var path in new[] { $"{BasePath}/x", $"{BasePath}/w", $"{BasePath}/w/", $"{WorkspacePath}/extra",
                     $"{WorkspacePath}/", $"{WorkspacePath}?tenantId={tenant}", $"{BasePath}?q=x" })
            Assert.Equal(HttpStatusCode.Forbidden, (await SendTo(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Discovery + WorkspacePath + "/")).StatusCode);
    }

    [Fact]
    public async Task WorkspacePathRejectsConflictingAndDuplicateHeadersAndUnavailableMemberships()
    {
        SignIn("planning:read");
        Assert.Equal(HttpStatusCode.OK, (await SendTo(WorkspacePath)).StatusCode);
        foreach (var headers in new[] { new[] { Guid.NewGuid().ToString() }, ["bad"], [tenant.ToString(), tenant.ToString()] })
        {
            client.DefaultRequestHeaders.Remove(WorkspaceHeader);
            client.DefaultRequestHeaders.Add(WorkspaceHeader, headers);
            Assert.Equal(HttpStatusCode.BadRequest, (await SendTo(WorkspacePath)).StatusCode);
        }
        client.DefaultRequestHeaders.Remove(WorkspaceHeader);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendTo($"{BasePath}/w/{Guid.NewGuid():D}")).StatusCode);
        SignIn("planning:read", subject: "oauth|other");
        Assert.Equal(HttpStatusCode.Forbidden, (await SendTo(WorkspacePath)).StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BothEndpointsEnforceAudienceScopeTransportAndLimits(bool workspaceUrl)
    {
        if (workspaceUrl) client.DefaultRequestHeaders.Remove(WorkspaceHeader);
        var path = workspaceUrl ? WorkspacePath : BasePath;
        SignIn("planning:read", $"{Resource}/w/{tenant:D}");
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendTo(path)).StatusCode);
        SignIn("planning:read", "https://portal.example.test/");
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendTo(path)).StatusCode);
        SignIn("planning:read", minutes: -1);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendTo(path)).StatusCode);
        SignIn("openid");
        using var denied = await SendTo(path);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Contains("insufficient_scope", denied.Headers.WwwAuthenticate.ToString());
        Assert.Contains($"https://mcp.example.test{Discovery}{path}\"", denied.Headers.WwwAuthenticate.ToString());

        SignIn("planning:read");
        var tools = (await Read(await SendTo(path))).GetProperty("tools");
        Assert.Equal(["events_list", "task_occurrences", "tasks_list"],
            tools.EnumerateArray().Select(tool => tool.GetProperty("name").GetString()).Order());
        Assert.True((await Read(await SendTo(path, "task_create", new { detail = "Not allowed" }))).GetProperty("isError").GetBoolean());
        client.DefaultRequestHeaders.Add("Origin", "https://unexpected.example.test");
        Assert.Equal(HttpStatusCode.Forbidden, (await SendTo(path)).StatusCode);
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Add("Origin", "https://mcp.example.test");
        using var encoded = JsonContent.Create(new { });
        encoded.Headers.ContentEncoding.Add("gzip");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(path, encoded)).StatusCode);
        using var large = new ByteArrayContent(new byte[72 * 1024 + 1]);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await client.PostAsync(path, large)).StatusCode);
        SignIn("mail:send");
        using var oversizedMail = new ByteArrayContent(new byte[16 * 1024 * 1024 + 1]);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await client.PostAsync(path, oversizedMail)).StatusCode);
    }

    [Fact]
    public async Task ToolCallsAreIsolatedAcrossWorkspaceUrlsWithTheSameAccessToken()
    {
        var second = Guid.NewGuid();
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TenantDbContext>();
            var member = db.TenantUsers.Single();
            scope.ServiceProvider.GetRequiredService<McpSessionContext>().Set(tenant, member.UserId, "Tester");
            db.Tenants.Add(new Workspace
            {
                Id = second, Name = "Second", Slug = "second", Edition = TenantEdition.Free,
                Module = ModuleEnum.QnA, ConnectionString = "synthetic"
            });
            db.TenantUsers.Add(new TenantUser { TenantId = second, UserId = member.UserId, Role = TenantUserRoleType.Member });
            await db.SaveChangesAsync();
        }
        client.DefaultRequestHeaders.Remove(WorkspaceHeader);
        SignIn("planning:read planning:write knowledge:read tenant:read");
        var secondPath = $"{BasePath}/w/{second:D}";
        foreach (var (path, title) in new[] { (WorkspacePath, "Primary task"), (secondPath, "Second task") })
        {
            var task = new
            {
                listId = "inbox",
                title,
                description = path == WorkspacePath ? ExampleText : "Plain text",
                completed = false,
                dueDate = (string?)null
            };
            var result = await Read(await SendTo(path, "task_create", new { task, detail = "Requested reminder" }));
            Assert.False(result.TryGetProperty("isError", out var error) && error.GetBoolean(), result.ToString());
        }
        foreach (var (path, id, expected, hidden) in new[]
                 {
                     (WorkspacePath, tenant, "Primary task", "Second task"),
                     (secondPath, second, "Second task", "Primary task")
                 })
        {
            var tasks = await Read(await SendTo(path, "tasks_list"));
            Assert.Contains(expected, tasks.ToString());
            Assert.DoesNotContain(hidden, tasks.ToString());
            var task = Assert.Single(Data(tasks).GetProperty("tasks").EnumerateArray());
            Assert.Equal(id == tenant ? ExampleText : "Plain text", task.GetProperty("description").GetString());
            var members = Data(await Read(await SendTo(path, "tenant_list_members")));
            Assert.Equal(id, Assert.Single(members.EnumerateArray()).GetProperty("tenantId").GetGuid());
            var spaces = await Read(await SendTo(path, "qna_list_spaces"));
            Assert.Equal(id == tenant, spaces.ToString().Contains("Research", StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RevocationDuringTheToolSuppressesItsResultAndBlocksTheNextRequest(bool workspaceUrl)
    {
        if (workspaceUrl) client.DefaultRequestHeaders.Remove(WorkspaceHeader);
        var path = workspaceUrl ? WorkspacePath : BasePath;
        SignIn("tenant:read");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "192.0.2.1");
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ExampleClient/1.0");
        var profile = await Read(await SendTo(path, "tenant_get_profile"));
        Assert.Contains("test@example.test", profile.ToString());
        Assert.False(observedForwarding);
        Assert.Equal("Querify.Mcp.Server", observedAgent);
        revokeDuringCall = true;
        var result = await Read(await SendTo(path, "tenant_get_profile"));
        Assert.True(result.GetProperty("isError").GetBoolean());
        Assert.Contains("Workspace access denied.", result.ToString());
        Assert.DoesNotContain("test@example.test", result.ToString());
        Assert.Equal(HttpStatusCode.Forbidden, (await SendTo(path)).StatusCode);
    }

    // Run after the real profile lookup, before the MCP filter releases the result.
    private sealed class ProfileProbe(McpOAuthTests fixture, TenantDbContext db, IHttpContextAccessor accessor)
        : IPipelineBehavior<UsersGetUserProfileQuery, UserProfileDto?>
    {
        public async Task<UserProfileDto?> Handle(UsersGetUserProfileQuery request,
            RequestHandlerDelegate<UserProfileDto?> next, CancellationToken cancellationToken)
        {
            var profile = await next(cancellationToken);
            var headers = accessor.HttpContext!.Request.Headers;
            fixture.observedAgent = headers.UserAgent.ToString();
            fixture.observedForwarding = headers.ContainsKey("X-Forwarded-For");
            if (fixture.revokeDuringCall)
            {
                db.TenantUsers.Remove(db.TenantUsers.Single());
                await db.SaveChangesAsync(cancellationToken);
            }
            return profile;
        }
    }
}
