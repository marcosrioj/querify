using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Database;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Tenancy;
using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Entities;
using Querify.Common.EntityFramework.Tenant.Helpers;
using Querify.Integrations.Common.Persistence.IntegrationsDb.DbContext;
using Querify.Models.Common.Enums;
using Querify.Models.Integrations.Dtos.Mail;
using Querify.Models.Integrations.Dtos.OpenAi;
using Querify.Models.Planning.Dtos.Calendar;
using Querify.Models.Planning.Dtos.TaskItem;
using Querify.Models.Tenant.Enums;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Tenant.Portal.Api;
using Xunit;
using Workspace = Querify.Common.EntityFramework.Tenant.Entities.Tenant;

namespace Querify.Integrations.Portal.Test.IntegrationTests.Tests.Portal;

// Execute the production host, JWT handler, TenantResolutionMiddleware and session providers.
// Only the issuer's metadata, persistence and network-backed cache are local test substitutes.
public sealed partial class TenantPortalHttpTests : IAsyncLifetime
{
    private const string Issuer = "https://issuer.example.test/";
    private const string Audience = "https://portal.example.test";
    private const string Mail = "/api/integrations/mail";
    private const string OpenAi = "/api/integrations/openai";
    private const string Tasks = "/api/planning/tasks";
    private const string Events = "/api/planning/events";
    private readonly Guid workspace = Guid.NewGuid(), alternate = Guid.NewGuid();
    private readonly Guid owner = Guid.NewGuid(), colleague = Guid.NewGuid();
    private readonly TenantControlPlaneTestContext tenants = TenantControlPlaneTestContext.Create(Guid.NewGuid());
    private readonly SqliteInMemoryDatabase planning = new(), integrations = new();
    private readonly RSA signing = RSA.Create(2048);
    private WebApplicationFactory<Program> portal = null!;

    public async Task InitializeAsync()
    {
        var db = tenants.DbContext;
        foreach (var user in new[] { owner, colleague })
            db.Users.Add(new User { Id = user, ExternalId = user.ToString(), GivenName = "Tester", Email = $"{user:N}@example.test" });
        foreach (var id in new[] { workspace, alternate })
        {
            var row = new Workspace { Id = id, Name = "Test", Slug = id.ToString("N"), IsActive = true,
                ConnectionString = "synthetic", Module = ModuleEnum.QnA, Edition = TenantEdition.Free };
            TenantUserHelper.SetOwner(row.TenantUsers, id, owner);
            if (id == workspace)
                row.TenantUsers.Add(new TenantUser { TenantId = id, UserId = colleague, Role = TenantUserRoleType.Member });
            db.Tenants.Add(row);
        }
        await db.SaveChangesAsync();

        portal = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            ConfigurePortal(builder);
            builder.ConfigureTestServices(services =>
            {
                services.Replace(ServiceDescriptor.Singleton(SqliteInMemoryDbContextFactory.CreateOptions<PlanningDbContext>(planning)));
                services.Replace(ServiceDescriptor.Singleton(SqliteInMemoryDbContextFactory.CreateOptions<IntegrationsDbContext>(integrations)));
            });
        });
        await using var scope = portal.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PlanningDbContext>().Database.EnsureCreatedAsync();
        await scope.ServiceProvider.GetRequiredService<IntegrationsDbContext>().Database.EnsureCreatedAsync();
    }

    private void ConfigurePortal(IWebHostBuilder builder)
    {
        var discovery = new OpenIdConnectConfiguration { Issuer = Issuer };
        discovery.SigningKeys.Add(new RsaSecurityKey(signing) { KeyId = "fixture" });
        builder.UseEnvironment("Development");
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureTestServices(services =>
        {
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(discovery);
                options.TokenValidationParameters.ValidAudience = Audience;
            });
            services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
            services.Replace(ServiceDescriptor.Singleton(new DbContextOptionsBuilder<TenantDbContext>()
                .UseSqlite(tenants.DbContext.Database.GetDbConnection()).Options));
        });
    }

    public async Task DisposeAsync()
    {
        if (portal != null) await portal.DisposeAsync();
        signing.Dispose();
        tenants.Dispose();
        planning.Dispose();
        integrations.Dispose();
    }

    [Fact]
    public async Task MembersCanReadMembersButCannotManageKeysOrBilling()
    {
        using var member = Client(colleague, workspace);
        var keys = $"/api/tenant/tenants/get-client-key?tenantId={workspace}";
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync(keys)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/tenant/billing/summary")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/tenant/billing/subscription")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await member.GetAsync($"/api/tenant/tenant-users/get-all?tenantId={workspace}")).StatusCode);
    }

    [Fact]
    public async Task PortalRejectsRoleAssignmentInMemberRequest()
    {
        using var client = Client(owner, workspace);
        var response = await client.PostAsJsonAsync("/api/tenant/tenant-users/add-tenant-member",
            new { email = "test@example.test", name = "Test", role = "Owner" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private HttpClient Client(Guid user, Guid? tenant) => Client(portal, user, tenant);

    private HttpClient Client<T>(WebApplicationFactory<T> host, Guid user, Guid? tenant) where T : class
    {
        var client = host.CreateClient(new() { AllowAutoRedirect = false });
        if (tenant != null) client.DefaultRequestHeaders.Add("X-Tenant-Id", tenant.ToString());
        var token = new JwtSecurityToken(Issuer, Audience, [
            new Claim("sub", user.ToString()), new Claim("name", "Tester"), new Claim("email", $"{user:N}@example.test")
        ], expires: DateTime.UtcNow.AddMinutes(5), signingCredentials: new SigningCredentials(
            new RsaSecurityKey(signing) { KeyId = "fixture" }, SecurityAlgorithms.RsaSha256));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            new JwtSecurityTokenHandler().WriteToken(token));
        return client;
    }

    [Fact]
    public async Task MailPushIsNotExposedByThePortal()
    {
        var envelope = new { subscription = "projects/sample/subscriptions/one", message = new { data = "e30=" } };
        var profile = Guid.NewGuid();
        using var google = portal.CreateClient(new() { AllowAutoRedirect = false });
        using var member = Client(owner, workspace);
        var route = $"{Mail}/push/{workspace}/{profile}";
        Assert.Equal(HttpStatusCode.NotFound, (await google.PostAsJsonAsync($"{Mail}/push/{profile}", envelope)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await google.PostAsJsonAsync(route, envelope)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await member.PostAsJsonAsync(route, envelope)).StatusCode);
    }

    [Fact]
    public async Task GoogleSettingsArePrivateToEachMemberAndWorkspaceEvenBeforeAuthorization()
    {
        var settings = new GoogleSettingsRequestDto("123-test.apps.googleusercontent.com",
            "synthetic-client-secret", "https://public.example.test/gateway");
        var endpoint = Mail + "/google";
        using var noTenant = Client(owner, null);
        using var forbidden = Client(colleague, alternate);
        Assert.Equal(HttpStatusCode.BadRequest, (await noTenant.PutAsJsonAsync(endpoint, settings)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await forbidden.PutAsJsonAsync(endpoint, settings)).StatusCode);

        var routes = new HashSet<Guid>();
        foreach (var (user, tenant) in new[] { (owner, workspace), (colleague, workspace), (owner, alternate) })
        {
            using var client = Client(user, tenant);
            var empty = await client.GetFromJsonAsync<MailStatusDto>(Mail);
            Assert.Null(empty!.GoogleClientId);
            Assert.False(empty.GoogleClientSecretSet);
            Assert.Null(empty.PushOrigin);
            Assert.Null(empty.PushEndpoint);
            using var saved = await client.PutAsJsonAsync(endpoint, settings);
            Assert.True(await saved.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<bool>());
            using var response = await client.GetAsync(Mail);
            Assert.DoesNotContain(settings.ClientSecret!, await response.Content.ReadAsStringAsync());
            var status = await response.Content.ReadFromJsonAsync<MailStatusDto>();
            Assert.False(status!.Connected);
            Assert.Equal(settings.ClientId, status.GoogleClientId);
            Assert.True(status.GoogleClientSecretSet);
            Assert.Equal(settings.PushOrigin, status.PushOrigin);
            Assert.StartsWith($"{settings.PushOrigin}{Mail}/push/{tenant:D}/", status.PushEndpoint!);
            var id = Guid.Parse(status.PushEndpoint!.Split('/').Last());
            Assert.NotEqual(user, id);
            Assert.True(routes.Add(id));
        }
        using var member = Client(colleague, workspace);
        using var primary = Client(owner, workspace);
        Assert.Equal(HttpStatusCode.OK, (await member.DeleteAsync(endpoint)).StatusCode);
        Assert.False((await member.GetFromJsonAsync<MailStatusDto>(Mail))!.GoogleClientSecretSet);
        Assert.True((await primary.GetFromJsonAsync<MailStatusDto>(Mail))!.GoogleClientSecretSet);
    }

    [Fact]
    public async Task OpenAiRequiresAnExplicitProviderForCopyAndActivation()
    {
        using var client = Client(owner, workspace);
        var initial = await client.GetFromJsonAsync<OpenAiStatusDto>(OpenAi);
        Assert.NotNull(initial);
        Assert.Null(initial.Provider);
        Assert.False(initial.Ready);
        Assert.Equal("openai_provider_required", initial.Problem);

        using var missing = await client.PutAsJsonAsync($"{OpenAi}/copy", new { sourceTenantId = alternate });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        using var invalid = await client.PutAsJsonAsync($"{OpenAi}/settings",
            new OpenAiSettingsRequestDto("unknown", "gpt-5-mini", null));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);

        using var member = Client(colleague, workspace);
        using var forbidden = await member.PutAsJsonAsync($"{OpenAi}/copy",
            new CopyOpenAiRequestDto(alternate, "platform"));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Null((await client.GetFromJsonAsync<OpenAiStatusDto>(OpenAi))!.Provider);
    }

    [Fact]
    public async Task StatusAndPlanningRespectBothWorkspaceAndUser()
    {
        using var primary = Client(owner, workspace);
        Assert.False((await primary.GetFromJsonAsync<MailStatusDto>(Mail))!.Connected);
        Assert.False((await primary.GetFromJsonAsync<OpenAiStatusDto>(OpenAi))!.Ready);
        using var saved = await primary.PutAsJsonAsync(Mail + "/settings",
            new MailSettingsRequestDto(null, null, null, false, "inbox", "Europe/Lisbon"));
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal("Europe/Lisbon", (await primary.GetFromJsonAsync<MailStatusDto>(Mail))!.Zone);

        using var task = await primary.PostAsJsonAsync(Tasks,
            new TaskCreateRequestDto("inbox", "Private task", "", new DateOnly(2027, 2, 3), false));
        Assert.Equal(HttpStatusCode.Created, task.StatusCode);
        var taskUrl = $"{Tasks}/{await task.Content.ReadFromJsonAsync<Guid>()}";
        Assert.Equal("Private task", (await primary.GetFromJsonAsync<TaskItemDto>(taskUrl))!.Title);
        var start = new DateTimeOffset(2027, 2, 3, 10, 0, 0, TimeSpan.Zero);
        using var appointment = await primary.PostAsJsonAsync(Events, new CalendarCreateRequestDto(
            "Private event", "", "UTC", StartUtc: start, EndUtc: start.AddHours(1)));
        Assert.Equal(HttpStatusCode.Created, appointment.StatusCode);
        var eventUrl = $"{Events}/{await appointment.Content.ReadFromJsonAsync<Guid>()}";
        Assert.Equal("Private event", (await primary.GetFromJsonAsync<CalendarEventDto>(eventUrl))!.Title);

        foreach (var (user, tenant) in new[] { (owner, alternate), (colleague, workspace) })
        {
            using var other = Client(user, tenant);
            Assert.NotEqual("Europe/Lisbon", (await other.GetFromJsonAsync<MailStatusDto>(Mail))!.Zone);
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(taskUrl)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(eventUrl)).StatusCode);
        }
    }

    [Fact]
    public async Task MissingWorkspaceAndRevokedMembershipAreRejectedBeforeHandling()
    {
        using var missing = Client(owner, null);
        using var member = Client(colleague, workspace);
        Assert.Equal(HttpStatusCode.OK, (await member.GetAsync(Mail)).StatusCode);
        var users = tenants.DbContext.TenantUsers;
        users.Remove(await users.SingleAsync(u => u.TenantId == workspace && u.UserId == colleague));
        await tenants.DbContext.SaveChangesAsync();
        foreach (var url in new[] { Mail, OpenAi, Tasks, Events })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await missing.GetAsync(url)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync(url)).StatusCode);
        }
    }
}
