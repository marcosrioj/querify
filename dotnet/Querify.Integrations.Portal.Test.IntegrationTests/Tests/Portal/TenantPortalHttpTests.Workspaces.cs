using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Querify.Common.EntityFramework.Tenant.Entities;
using Querify.Models.Common.Enums;
using Querify.Models.Tenant.Enums;
using Xunit;

namespace Querify.Integrations.Portal.Test.IntegrationTests.Tests.Portal;

public sealed partial class TenantPortalHttpTests
{
    private const string Workspaces = "/api/tenant/tenants";
    private const string Members = "/api/tenant/tenant-users";
    private const string Billing = "/api/tenant/billing";
    private const string Profile = "/api/user/user-profile";
    private const string Header = "X-Tenant-Id";
    private static readonly string[] BillingRoutes = ["summary", "subscription", "invoices", "payments"];
    private static readonly object Settings = new { name = "Updated Workspace", edition = TenantEdition.Free };
    private static readonly object Invite = new { name = "Invited", email = "invited@example.test" };

    [Fact]
    public async Task OwnerKeyAndBillingIgnoreStaleWorkspaceQuery()
    {
        var db = tenants.DbContext;
        foreach (var row in await db.Tenants.ToListAsync())
        {
            row.ClientKey = row.Id == workspace ? "primary" : "alternate";
            db.BillingInvoices.Add(new BillingInvoice
            {
                TenantId = row.Id, Provider = BillingProviderType.Stripe, ExternalInvoiceId = $"in_{row.Id:N}",
                AmountMinor = 1200, Currency = "usd", Status = BillingInvoiceStatus.Paid
            });
            db.BillingPayments.Add(new BillingPayment
            {
                TenantId = row.Id, Provider = BillingProviderType.Stripe, ExternalPaymentId = $"pay_{row.Id:N}",
                AmountMinor = 1200, Currency = "usd", Status = BillingPaymentStatus.Succeeded
            });
        }
        await db.SaveChangesAsync();

        using var client = Client(owner, workspace);
        var stale = $"?tenantId={alternate}";
        Assert.Equal("primary", await client.GetStringAsync($"{Workspaces}/get-client-key{stale}"));
        using var rotated = await client.PostAsync($"{Workspaces}/generate-new-client-key{stale}", null);
        var key = await rotated.EnsureSuccessStatusCode().Content.ReadAsStringAsync();
        Assert.False(string.IsNullOrWhiteSpace(key));
        Assert.NotEqual("primary", key);
        Assert.Equal(key, await client.GetStringAsync($"{Workspaces}/get-client-key"));
        Assert.Equal("alternate", (await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == alternate)).ClientKey);
        foreach (var route in BillingRoutes)
        {
            var result = await client.GetFromJsonAsync<JsonElement>($"{Billing}/{route}{stale}");
            if (route is "summary" or "subscription")
                Assert.Equal(workspace, result.GetProperty("tenantId").GetGuid());
            else
                Assert.Equal(workspace, Assert.Single(result.GetProperty("items").EnumerateArray()).GetProperty("tenantId").GetGuid());
        }
    }

    [Fact]
    public async Task MembershipChangesAreBoundToTheHeaderAndRevocationIsImmediate()
    {
        var users = tenants.DbContext.TenantUsers.AsNoTracking();
        var foreign = await users.SingleAsync(u => u.TenantId == alternate);
        var primary = await users.SingleAsync(u => u.TenantId == workspace && u.UserId == owner);
        var member = await users.SingleAsync(u => u.TenantId == workspace && u.UserId == colleague);
        using var client = Client(owner, workspace);
        using var other = Client(colleague, workspace);
        var stale = $"?tenantId={alternate}";
        var list = await client.GetFromJsonAsync<JsonElement>($"{Members}/get-all{stale}");
        Assert.Equal(HttpStatusCode.OK, (await other.GetAsync($"{Members}/get-all")).StatusCode);
        Assert.Equal(2, list.GetArrayLength());
        Assert.All(list.EnumerateArray(), item => Assert.Equal(workspace, item.GetProperty("tenantId").GetGuid()));

        using var response = await client.PostAsJsonAsync($"{Members}/add-tenant-member{stale}", Invite);
        var id = await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<Guid>();
        Assert.True(await users.AnyAsync(u => u.Id == id && u.TenantId == workspace && u.Role == TenantUserRoleType.Member));
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"{Members}/{foreign.Id}{stale}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.DeleteAsync($"{Members}/{primary.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Members}/{member.Id}{stale}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"{Members}/get-all")).StatusCode);
        Assert.Equal(foreign.Id, (await users.SingleAsync(u => u.TenantId == alternate)).Id);
        Assert.True(await users.AnyAsync(u => u.Id == primary.Id));
    }

    [Fact]
    public async Task MembersCannotAdministerTheWorkspace()
    {
        using var client = Client(colleague, workspace);
        var id = await tenants.DbContext.TenantUsers.Where(u => u.UserId == colleague).Select(u => u.Id).SingleAsync();
        await Denied(client.GetAsync($"{Workspaces}/get-client-key"));
        await Denied(client.PostAsync($"{Workspaces}/generate-new-client-key", null));
        await Denied(client.PostAsJsonAsync($"{Workspaces}/update", Settings));
        await Denied(client.PostAsJsonAsync($"{Members}/add-tenant-member", Invite));
        await Denied(client.DeleteAsync($"{Members}/{id}"));
        foreach (var route in BillingRoutes)
            await Denied(client.GetAsync($"{Billing}/{route}"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{Members}/get-all")).StatusCode);

        static async Task Denied(Task<HttpResponseMessage> call)
        {
            using var response = await call;
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Contains("Only the workspace owner can perform this action.", await response.Content.ReadAsStringAsync());
        }
    }

    private static IEnumerable<Task<HttpResponseMessage>> WorkspaceCalls(HttpClient client, string query = "")
    {
        yield return client.GetAsync($"{Workspaces}/get-client-key{query}");
        yield return client.PostAsync($"{Workspaces}/generate-new-client-key{query}", null);
        yield return client.PostAsJsonAsync($"{Workspaces}/update", Settings);
        yield return client.GetAsync($"{Members}/get-all{query}");
        yield return client.PostAsJsonAsync($"{Members}/add-tenant-member", Invite);
        yield return client.DeleteAsync($"{Members}/{Guid.NewGuid()}{query}");
        foreach (var route in BillingRoutes)
            yield return client.GetAsync($"{Billing}/{route}");
        yield return client.GetAsync(Tasks);
        yield return client.GetAsync(Mail);
    }

    [Fact]
    public async Task UnavailableWorkspacesReturnIdenticalForbiddenResponses()
    {
        var db = tenants.DbContext;
        var row = await db.Tenants.SingleAsync(t => t.Id == alternate);
        string? expected = null;
        await Check(colleague, alternate);
        await Check(colleague, Guid.NewGuid());
        row.IsActive = false;
        await db.SaveChangesAsync();
        await Check(owner, alternate);
        row.IsActive = true;
        row.IsDeleted = true;
        await db.SaveChangesAsync();
        await Check(owner, alternate);

        async Task Check(Guid user, Guid id)
        {
            using var client = Client(user, id);
            foreach (var call in WorkspaceCalls(client))
            {
                using var response = await call;
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
                var body = await response.Content.ReadAsStringAsync();
                Assert.Contains("The selected workspace is not available for the current user.", body);
                Assert.Equal(expected ??= body, body);
            }
        }
    }

    [Fact]
    public async Task WorkspaceAdministrationRejectsMissingDuplicateMalformedAndEmptyHeaders()
    {
        foreach (string[] values in new string[][] { [], [workspace.ToString(), workspace.ToString()], ["bad"], [Guid.Empty.ToString()] })
        {
            using var client = Client(owner, null);
            if (values.Length > 0) Assert.True(client.DefaultRequestHeaders.TryAddWithoutValidation(Header, values));
            foreach (var call in WorkspaceCalls(client, $"?tenantId={workspace}"))
            {
                using var response = await call;
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }
        }
    }

    [Fact]
    public async Task TenantIdsInBodiesAreRejectedAndCombinedRouteIsGone()
    {
        using var client = Client(owner, workspace);
        var settings = new { name = "Old Client", edition = TenantEdition.Free, tenantId = alternate };
        var member = new { name = "Invite", email = "invite@example.test", tenantId = alternate };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Members}/add-tenant-member", member)).StatusCode);
        foreach (var route in new[] { "create", "update" })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Workspaces}/{route}", settings)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync($"{Workspaces}/create-or-update", settings)).StatusCode);
    }

    [Fact]
    public async Task AccountEndpointsWorkWithoutHeadersAndListOnlyActiveMemberships()
    {
        using var client = Client(colleague, null);
        using var response = await client.GetAsync("/version");
        if (response.StatusCode == HttpStatusCode.NotFound)
            Assert.Contains("No build version set", await response.Content.ReadAsStringAsync());
        else
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = new { givenName = "Edited", language = "en", timeZone = "UTC" };
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync(Profile, profile)).StatusCode);
        Assert.Equal("Edited", (await client.GetFromJsonAsync<JsonElement>(Profile)).GetProperty("givenName").GetString());
        foreach (var header in new[] { null, alternate.ToString(), "bad" })
        {
            client.DefaultRequestHeaders.Remove(Header);
            if (header != null) client.DefaultRequestHeaders.Add(Header, header);
            var list = await client.GetFromJsonAsync<JsonElement>($"{Workspaces}/get-all");
            Assert.Equal(workspace, Assert.Single(list.EnumerateArray()).GetProperty("id").GetGuid());
        }
    }

    [Fact]
    public async Task CreateAssignsOwnerWithoutHeaderAndUpdateOnlyRenamesSelectedWorkspace()
    {
        var db = tenants.DbContext;
        db.TenantConnections.Add(new TenantConnection
        {
            Id = Guid.NewGuid(), Module = ModuleEnum.QnA, ConnectionString = "synthetic", IsCurrent = true
        });
        await db.SaveChangesAsync();
        using var account = Client(colleague, null);
        using var created = await account.PostAsJsonAsync($"{Workspaces}/create", new { name = "Created", edition = TenantEdition.Free });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = await created.Content.ReadFromJsonAsync<Guid>();
        var membership = await db.TenantUsers.AsNoTracking().SingleAsync(u => u.TenantId == id);
        Assert.Equal(colleague, membership.UserId);
        Assert.Equal(TenantUserRoleType.Owner, membership.Role);

        using var client = Client(owner, workspace);
        using var updated = await client.PostAsJsonAsync($"{Workspaces}/update?tenantId={alternate}", Settings);
        Assert.True(await updated.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<bool>());
        var rows = await db.Tenants.AsNoTracking().ToDictionaryAsync(t => t.Id);
        Assert.Equal("Updated Workspace", rows[workspace].Name);
        Assert.Equal("updatedworkspace", rows[workspace].Slug);
        Assert.Equal("Test", rows[alternate].Name);
        Assert.Equal(alternate.ToString("N"), rows[alternate].Slug);
        Assert.Equal("Created", rows[id].Name);
    }

    [Fact]
    public async Task SwaggerRequiresTenantHeaderOnlyForWorkspaceOperations()
    {
        using var client = Client(owner, null);
        var document = await client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        var paths = document.GetProperty("paths");
        Check($"{Members}/get-all", "get", true);
        Check($"{Workspaces}/get-client-key", "get", true);
        Check($"{Workspaces}/update", "post", true);
        Check($"{Billing}/invoices", "get", true);
        Check(Tasks, "get", true);
        Check(Mail, "get", true);
        Check(Mail + "/google", "put", true);
        Check(Mail + "/google", "delete", true);
        Check(Profile, "get", false);
        Check(Profile, "put", false);
        Check($"{Workspaces}/get-all", "get", false);
        Check($"{Workspaces}/create", "post", false);
        Check("/version", "get", false);
        Assert.False(paths.TryGetProperty(Mail + "/push/{tenantId}/{id}", out _));
        Assert.DoesNotContain("ContextHeader", document.GetRawText());

        void Check(string path, string method, bool required)
        {
            var op = paths.GetProperty(path).GetProperty(method);
            JsonElement[] headers = op.TryGetProperty("parameters", out var parameters)
                ? parameters.EnumerateArray().Where(p => p.GetProperty("name").GetString() == Header).ToArray()
                : [];
            if (!required) Assert.Empty(headers);
            else
            {
                var header = Assert.Single(headers);
                Assert.Equal("header", header.GetProperty("in").GetString());
                Assert.True(header.GetProperty("required").GetBoolean());
            }
        }
    }
}
