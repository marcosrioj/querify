using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Entities;
using Querify.Mcp.Server.Infrastructure;
using Querify.Models.Common.Enums;
using Querify.Models.Tenant.Enums;
using Querify.Tenant.Portal.Business.Tenant.Abstractions;
using Querify.Tenant.Portal.Business.Tenant.Commands.AddTenantMember;
using Querify.Tenant.Portal.Business.Tenant.Commands.CreateTenant;
using Querify.Tenant.Portal.Business.Tenant.Commands.DeleteTenantUser;
using Xunit;

namespace Querify.Mcp.Test.IntegrationTests.Security;

public sealed partial class McpOAuthTests
{
    [Fact]
    public async Task OfficialClientReusesOnePublicRegistrationAndBaseResourceAcrossWorkspacesAndUsers()
    {
        const string scope = "tenant:read";
        const string guest = "oauth|guest";
        const string guestEmail = "guest@example.test";
        var issuer = new TestIssuer(app.GetTestServer().CreateHandler(), Resource, IssueToken(scope), scope)
        {
            ResourceOnly = true,
            RequireResourceAsAudience = true
        };
        using var http = new HttpClient(issuer);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var ct = timeout.Token;
        Task<McpClient> Connect(Guid workspace) =>
            McpClient.CreateAsync(issuer.Transport(http, workspace), cancellationToken: ct);

        await using var existing = await Connect(tenant);
        var creator = await CurrentMember(existing, tenant, "Member", ct);

        // Only the Portal changes membership. MCP uses the same database but exposes no such commands.
        await using var setup = app.Services.CreateAsyncScope();
        var services = setup.ServiceProvider;
        var session = services.GetRequiredService<McpSessionContext>();
        session.Set(tenant, creator, "Tester");
        var db = services.GetRequiredService<TenantDbContext>();
        await db.SaveTenantConnectionAsync(new TenantConnection
        {
            Module = ModuleEnum.QnA, ConnectionString = "synthetic", IsCurrent = true
        }, ct);
        var created = await new TenantsCreateTenantCommandHandler(db, session).Handle(
            new TenantsCreateTenantCommand { Name = "New workspace", Edition = TenantEdition.Free }, ct);
        Assert.NotEqual(tenant, created);
        await using var owner = await Connect(created);
        Assert.Equal(creator, await CurrentMember(owner, created, "Owner", ct));

        session.Set(created, creator, "Tester");
        var access = services.GetRequiredService<ITenantPortalAccessService>();
        var membership = await new TenantUsersAddTenantMemberCommandHandler(db, access).Handle(
            new TenantUsersAddTenantMemberCommand { Name = "Guest", Email = guestEmail }, ct);
        var guestId = await db.EnsureUser(guest, "Guest", guestEmail, emailVerified: true, ct);
        Assert.NotEqual(creator, guestId);
        issuer.AccessToken = IssueToken(scope, subject: guest);
        await using var member = await Connect(created);
        Assert.Equal(guestId, await CurrentMember(member, created, "Member", ct));
        var unrelated = await Assert.ThrowsAsync<HttpRequestException>(() => Connect(tenant));
        Assert.Equal(HttpStatusCode.Forbidden, unrelated.StatusCode);
        Assert.Equal(4, issuer.Exchanges);

        await new TenantUsersDeleteTenantUserCommandHandler(db, access).Handle(
            new TenantUsersDeleteTenantUserCommand { Id = membership }, ct);
        var revoked = await Assert.ThrowsAsync<HttpRequestException>(() =>
            member.CallToolAsync("tenant_list_members", cancellationToken: ct).AsTask());
        Assert.Equal(HttpStatusCode.Forbidden, revoked.StatusCode);
        Assert.Equal(creator, await CurrentMember(owner, created, "Owner", ct));
        Assert.Equal(creator, await CurrentMember(existing, tenant, "Member", ct));
        Assert.Equal(4, issuer.Exchanges);
    }

    private static async Task<Guid> CurrentMember(McpClient connection, Guid workspace, string role, CancellationToken ct)
    {
        var result = await connection.CallToolAsync("tenant_list_members", cancellationToken: ct);
        Assert.False(result.IsError is true);
        var members = JsonSerializer.Deserialize<JsonElement>(Assert.IsType<TextContentBlock>(result.Content[0]).Text!);
        Assert.All(members.EnumerateArray(), item => Assert.Equal(workspace, item.GetProperty("tenantId").GetGuid()));
        var current = Assert.Single(members.EnumerateArray(), item => item.GetProperty("isCurrentUser").GetBoolean());
        Assert.Equal(role, current.GetProperty("role").GetString());
        return current.GetProperty("userId").GetGuid();
    }

    [Fact]
    public async Task PublicClientRequiresTheConfiguredIssuerEvenWithTheSameSigningKey()
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            IssueToken("tenant:read", issuer: "https://other-issuer.example.test/"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Request()).StatusCode);
        SignIn("tenant:read");
        Assert.Equal(HttpStatusCode.OK, (await Request()).StatusCode);
    }

    [Fact]
    public async Task PublicClientCredentialsCannotReplaceAUserAccessToken()
    {
        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{TestIssuer.ClientId}:synthetic"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", basic);
        using var rpc = await Request();
        Assert.Equal(HttpStatusCode.Unauthorized, rpc.StatusCode);
        Assert.Contains("Bearer resource_metadata=", rpc.Headers.WwwAuthenticate.ToString());
        client.DefaultRequestHeaders.Authorization = null;
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = TestIssuer.ClientId, ["client_secret"] = "synthetic", ["grant_type"] = "client_credentials"
        });
        // A form does not match the SDK's JSON route. The MCP access middleware still denies it.
        using var response = await client.PostAsync(BasePath, form);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("Bearer error=\"insufficient_scope\"", response.Headers.WwwAuthenticate.ToString());
        Assert.Empty(await response.Content.ReadAsByteArrayAsync());
    }
}
