using Microsoft.AspNetCore.WebUtilities;
using Querify.Integrations.Portal.Business.OpenAi.ChatGpt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Database;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Tenancy;
using Querify.Common.EntityFramework.Tenant;
using Querify.Common.EntityFramework.Tenant.Entities;
using Querify.Common.EntityFramework.Tenant.Helpers;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Common.Infrastructure.Core.Constants;
using Querify.Integrations.Common.Persistence.IntegrationsDb.DbContext;
using Querify.Integrations.Portal.Business.Mail.Extensions;
using Querify.Integrations.Portal.Business.Mail.Google;
using Querify.Integrations.Portal.Business.OpenAi.Inference;
using Querify.Models.Common.Enums;
using Querify.Models.Integrations.Dtos.Mail;
using Querify.Models.Tenant.Enums;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Portal.Business.TaskItem.Extensions;
using Xunit;
using TenantEntity = Querify.Common.EntityFramework.Tenant.Entities.Tenant;
using PublicApi = Querify.Tenant.Public.Api.Program;

namespace Querify.Integrations.Portal.Test.IntegrationTests.Tests.Connection;

internal sealed class IntegrationFixture : IDisposable
{
    public static readonly GoogleSettingsRequestDto Google = new(
        "123456789-sample.apps.googleusercontent.com", "GOCSPX-synthetic-client-secret", "https://api.example.test");
    public const string ServiceAccount = "push@sample-project.iam.gserviceaccount.com";
    public const string Subscription = "projects/sample-project/subscriptions/sample-push";
    public const string Topic = "projects/sample-project/topics/sample-topic";
    public readonly Guid Owner = Guid.NewGuid(), Other = Guid.NewGuid();
    public readonly Guid First = Guid.NewGuid(), Second = Guid.NewGuid(), Inactive = Guid.NewGuid();
    private readonly TenantControlPlaneTestContext tenant = TenantControlPlaneTestContext.Create(Guid.NewGuid());
    private readonly SqliteInMemoryDatabase profiles = new(), planning = new();
    private readonly RSA key = RSA.Create(2048);
    private readonly ServiceProvider services;
    private readonly HttpContextAccessor accessor = new();
    public int Inferences { get; private set; }
    public List<(string Provider, string Model, string? Effort)> Responses { get; } = [];
    public bool OutOfQuota { get; set; }
    public List<(string ClientId, string ClientSecret)> GoogleExchanges { get; } = [];
    public int GoogleTokenLifetime { get; init; } = 3600;
    public Func<Task>? OnGoogleExchange { get; set; }
    public int Sends { get; private set; }
    public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? Mailbox { get; init; }


    private sealed class Handler(IntegrationFixture fixture) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => fixture.Reply(request, cancellationToken);
    }

    public string? Nonce { get; set; }
    public int Revocations { get; private set; }
    public string? Challenge { get; set; }

    public IntegrationFixture(int? localPort = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Integrations:PortalOrigin"] = localPort == null ? "https://portal.example.test" : "http://localhost:5500",
            ["Integrations:ChatGpt:Local"] = "true"
        }).Build();
        var transport = new HttpClient(new Handler(this));
        services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(configuration)
            .AddSingleton<IHttpContextAccessor>(accessor)
            .AddScoped<IClaimService, Querify.Common.Infrastructure.Core.Services.ClaimService>()
            .AddScoped<ISessionService, Querify.Common.Infrastructure.Core.Services.SessionService>()
            .AddSingleton(tenant.DbContext)
            .AddPlanningBusiness()
            .AddIntegrationsBusiness(configuration)
            .AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider())
            .AddScoped(_ => SqliteInMemoryDbContextFactory.CreateOptions<IntegrationsDbContext>(profiles))
            .AddScoped(_ => SqliteInMemoryDbContextFactory.CreateOptions<PlanningDbContext>(planning))
            .AddSingleton(new GoogleMail(transport))
            .AddSingleton(new PushToken(transport, TimeProvider.System))
            .AddSingleton(new ChatGptCallback(configuration) { Port = localPort ?? 1456 })
            .AddScoped<ChatGptAccount>()
            .AddSingleton(new OpenAiCatalog(transport))
            .AddSingleton(new OpenAiResponses(transport))
            .AddScoped(_ => new HttpClient(new Handler(this)))
            .AddScoped<GoogleMailCredentials>()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        using var scope = SessionScope(First, Owner);
        foreach (var user in new[] { Owner, Other })
            tenant.DbContext.Users.Add(new User { Id = user, ExternalId = user.ToString(),
                GivenName = "Fixture", Email = $"{user:N}@example.test" });
        foreach (var id in new[] { First, Second, Inactive })
        {
            var row = new TenantEntity { Id = id, Name = "Fixture", Slug = id.ToString("N"), IsActive = id != Inactive,
                ConnectionString = IntegrationTestConnectionStrings.QnA, Module = ModuleEnum.QnA, Edition = TenantEdition.Free };
            TenantUserHelper.SetOwner(row.TenantUsers, id, Owner);
            row.TenantUsers.Add(new TenantUser { TenantId = id, UserId = Other, Role = TenantUserRoleType.Member });
            tenant.DbContext.Tenants.Add(row);
        }
        tenant.DbContext.SaveChanges();
        scope.ServiceProvider.GetRequiredService<IntegrationsDbContext>().Database.EnsureCreated();
        scope.ServiceProvider.GetRequiredService<PlanningDbContext>().Database.EnsureCreated();
    }

    // Use the public host's actual session and authorization flow with the same vault as the portal.
    public WebApplicationFactory<PublicApi> PublicHost() =>
        new WebApplicationFactory<PublicApi>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("TenantPublic:Billing:Stripe:WebhookSecret", "synthetic");
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureTestServices(collection =>
            {
                collection.AddSingleton(services.GetRequiredService<IDataProtectionProvider>());
                collection.AddSingleton(services.GetRequiredService<PushToken>());
                collection.Replace(ServiceDescriptor.Singleton(new DbContextOptionsBuilder<TenantDbContext>()
                    .UseSqlite(tenant.DbContext.Database.GetDbConnection()).Options));
                collection.Replace(ServiceDescriptor.Singleton(SqliteInMemoryDbContextFactory.CreateOptions<IntegrationsDbContext>(profiles)));
                collection.Replace(ServiceDescriptor.Singleton(SqliteInMemoryDbContextFactory.CreateOptions<PlanningDbContext>(planning)));
            });
        });

    public IServiceScope SessionScope(Guid tenantId, Guid userId)
    {
        var http = new DefaultHttpContext();
        if (userId != Guid.Empty)
        {
            http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", userId.ToString())], "fixture"));
            http.Items[TenantContextKeys.TenantIdItemKey] = tenantId;
            http.Items[TenantContextKeys.UserIdItemKey] = userId;
        }
        accessor.HttpContext = http;
        return services.CreateScope();
    }

    public void RemoveMembership(Guid tenantId, Guid userId)
    {
        var users = tenant.DbContext.TenantUsers;
        users.Remove(users.Single(u => u.TenantId == tenantId && u.UserId == userId));
        tenant.DbContext.SaveChanges();
    }

    public string Sign(string audience, string account = ServiceAccount, bool verified = true) =>
        "Bearer " + new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "https://accounts.google.com", Audience = audience,
            Expires = DateTime.UtcNow.AddMinutes(5),
            Claims = new Dictionary<string, object> { ["email"] = account, ["email_verified"] = verified },
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(key) { KeyId = "fixture" },
                SecurityAlgorithms.RsaSha256)
        });

    private static HttpResponseMessage Json(object body) => new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };

    private async Task<HttpResponseMessage> Reply(HttpRequestMessage request, CancellationToken ct)
    {
        var uri = request.RequestUri!;
        if (uri.Host == "www.googleapis.com" && uri.AbsolutePath == "/oauth2/v3/certs" || uri.AbsoluteUri == "https://auth.openai.com/jwks")
        {
            var parameters = key.ExportParameters(false);
            return Json(new { keys = new[] { new { kty = "RSA", kid = "fixture", alg = "RS256", use = "sig",
                n = Base64UrlEncoder.Encode(parameters.Modulus), e = Base64UrlEncoder.Encode(parameters.Exponent) } } });
        }
        if (uri.Host == "oauth2.googleapis.com" && uri.AbsolutePath == "/token")
        {
            var form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(ct));
            if (form["grant_type"] == "refresh_token")
                Assert.Equal("fixture-refresh", form["refresh_token"]);
            else
                Assert.True(form.ContainsKey("code_verifier"));
            GoogleExchanges.Add((form["client_id"].ToString(), form["client_secret"].ToString()));
            if (OnGoogleExchange != null) await OnGoogleExchange();
            return Json(new { access_token = "access", refresh_token = "fixture-refresh", expires_in = GoogleTokenLifetime,
                scope = "https://www.googleapis.com/auth/gmail.send https://www.googleapis.com/auth/gmail.readonly" +
                    (Mailbox == null ? "" : " https://www.googleapis.com/auth/gmail.modify") });
        }
        if (uri.Host == "auth.openai.com")
        {
            if (uri.AbsolutePath == "/.well-known/openid-configuration")
                return Json(new { issuer = ChatGptAccount.Issuer, jwks_uri = "https://auth.openai.com/jwks",
                    revocation_endpoint = "https://auth.openai.com/revoke" });
            var form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(ct));
            Assert.Equal("issued", form["client_id"]);
            if (uri.AbsolutePath == "/revoke")
            {
                Assert.Equal("plan-refresh", form["token"]);
                Revocations++;
                return Json(new { });
            }
            Assert.Equal(ChatGptAccount.TokenUrl, uri.AbsoluteUri);
            Assert.Equal(Challenge, Base64UrlEncoder.Encode(SHA256.HashData(
                Encoding.ASCII.GetBytes(form["code_verifier"].ToString()))));
            var id = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Issuer = ChatGptAccount.Issuer, Audience = "issued", Expires = DateTime.UtcNow.AddMinutes(10),
                Claims = new Dictionary<string, object> { ["sub"] = "plan", ["nonce"] = Nonce!,
                    ["email"] = "planner@example.test" },
                SigningCredentials = new SigningCredentials(new RsaSecurityKey(key) { KeyId = "fixture" },
                    SecurityAlgorithms.RsaSha256)
            });
            return Json(new { id_token = id, access_token = "plan-access", token_type = "Bearer", expires_in = 3600,
                refresh_token = "plan-refresh", scope = "resource.invoke chatgpt.tokens.use.direct" });
        }
        if (uri.Host == "api.openai.com")
        {
            if (uri.AbsolutePath == "/v1/models" && request.Headers.Authorization?.Parameter == "plan-access")
                return Json(new { models = new[] { new { slug = "sample-mini", visibility = "list",
                    supported_reasoning_levels = new[] { "low", "high" } } } });
            if (uri.AbsolutePath == "/v1/models") return Json(new { data = new[] { new { id = "gpt-5-mini" } } });
            Assert.Equal("/v1/responses", uri.AbsolutePath);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            Assert.False(body.RootElement.GetProperty("store").GetBoolean());
            Assert.True(body.RootElement.GetProperty("stream").GetBoolean());
            Assert.True(body.RootElement.GetProperty("text").GetProperty("format").GetProperty("strict").GetBoolean());
            var provider = request.Headers.Authorization?.Parameter switch
            {
                "plan-access" => "chatgpt",
                string key when key.StartsWith("sk-", StringComparison.Ordinal) => "platform",
                _ => throw new InvalidOperationException("Unexpected test credential.")
            };
            var effort = body.RootElement.TryGetProperty("reasoning", out var reasoning)
                ? reasoning.GetProperty("effort").GetString() : null;
            Responses.Add((provider, body.RootElement.GetProperty("model").GetString()!, effort));
            if (OutOfQuota) return new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            var input = body.RootElement.GetProperty("input")[0].GetProperty("content").GetString()!;
            var text = """{"ready":true}""";
            if (input.Contains("Subject:", StringComparison.Ordinal))
            {
                Inferences++;
                var decision = input.Contains("Appointment") ? "event" : "task";
                text = JsonSerializer.Serialize(new { decision, reason = "Fixture", title = "Review " + decision,
                    date = DateTime.UtcNow.AddDays(2).ToString("yyyy-MM-dd"), start_time = "09:00",
                    end_time = "10:00", notes = "Sample", location = "Test" });
            }
            var content = new[] { new { type = "output_text", text } };
            var output = new[] { new { type = "message", role = "assistant", content } };
            var result = JsonSerializer.Serialize(new { type = "response.completed", response = new { status = "completed", output } });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("data: " + result + "\n\n",
                Encoding.UTF8, "text/event-stream") };
        }
        Assert.Equal("gmail.googleapis.com", uri.Host);
        Assert.Equal("Bearer access", request.Headers.Authorization?.ToString());
        if (Mailbox != null && !uri.AbsolutePath.EndsWith("/profile", StringComparison.Ordinal))
            return await Mailbox(request, ct);
        if (uri.AbsolutePath == "/upload/gmail/v1/users/me/messages/send")
        {
            Sends++;
            return Json(new { id = "m4", threadId = "threadm4" });
        }
        return uri.AbsolutePath.Split('/').Last() switch
        {
            "profile" => Json(new { emailAddress = "owner@example.test", historyId = "100" }),
            "watch" => Json(new { historyId = "100", expiration = DateTimeOffset.UtcNow.AddDays(7).ToUnixTimeMilliseconds().ToString() }),
            "history" => Json(new { historyId = "105", history = new[] { new { id = "105", messagesAdded =
                new[] { "m1", "m1", "m2", "m3" }.Select(id => new { message = new { id } }) } } }),
            "m1" => Message("m1", "Send estimate"),
            "m2" => Message("m2", "Appointment"),
            "m3" => Message("m3", "Promo", "CATEGORY_PROMOTIONS"),
            _ => throw new InvalidOperationException("Unexpected provider request.")
        };
    }

    private static HttpResponseMessage Message(string id, string subject, string label = "UNREAD") =>
        Json(new { id, threadId = "thread" + id, labelIds = new[] { "INBOX", label },
            payload = new { mimeType = "text/plain", headers = new[]
            {
                new { name = "From", value = "sender@example.test" }, new { name = "Subject", value = subject }
            }, body = new { data = Base64UrlEncoder.Encode("Synthetic mail") } } });

    public void Dispose()
    {
        services.Dispose();
        key.Dispose();
        tenant.Dispose();
        profiles.Dispose();
        planning.Dispose();
    }
}
