using System.Net;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Querify.Common.Infrastructure.Core.Middleware;
using Querify.Models.Tenant.Dtos.TenantUser;
using Xunit;
using QnAPortal = Querify.QnA.Portal.Api.Program;
using TenantPortal = Querify.Tenant.Portal.Api.Program;

namespace Querify.Integrations.Portal.Test.IntegrationTests.Tests.Portal;

public sealed class PortalArchitectureTests
{
    [Theory]
    [InlineData(typeof(TenantPortal), "Development")]
    [InlineData(typeof(TenantPortal), "Production")]
    [InlineData(typeof(QnAPortal), "Development")]
    [InlineData(typeof(QnAPortal), "Production")]
    public Task PortalEndpoints_MustMatchReviewedScopesAndRequestContracts(Type host, string environment) =>
        host == typeof(TenantPortal) ? Inspect<TenantPortal>(environment) : Inspect<QnAPortal>(environment);

    private static async Task Inspect<TProgram>(string environment) where TProgram : class
    {
        await using var portal = new WebApplicationFactory<TProgram>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.UseSetting("CORS:AllowedOrigins", "https://portal.example.test");
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureTestServices(services =>
            {
                // Route discovery has no broker dependency. Keep the real controller and hub registrations.
                foreach (var service in services.Where(s => s.ServiceType == typeof(IHostedService)
                             && s.ImplementationType?.Assembly.GetName().Name == "MassTransit").ToArray())
                    services.Remove(service);
            });
        });

        var routes = portal.Services.GetRequiredService<EndpointDataSource>().Endpoints;
        var reviewed = ReviewedRoutes(typeof(TProgram) == typeof(TenantPortal), environment);
        var failures = new List<string>();
        foreach (var endpoint in routes)
        {
            var route = Assert.IsType<RouteEndpoint>(endpoint);
            var path = route.RoutePattern.RawText!.TrimStart('/');
            var metadata = endpoint.Metadata;
            var scope = Scope(metadata);
            var methods = metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods;
            if (methods is not { Count: > 0 }) methods = ["*"];
            foreach (var method in methods)
            {
                var key = $"{method} {path}";
                if (RouteViolation(reviewed, key, scope) is { } violation) failures.Add(violation);
            }

            if (metadata.GetMetadata<ControllerActionDescriptor>() is { } action)
                failures.AddRange(RequestViolations(action.MethodInfo));
        }
        failures.AddRange(reviewed.Keys.Select(route => $"Missing route {route}."));

        // Swagger is conventional middleware outside production and does not register RouteEndpoints.
        using var client = portal.CreateClient();
        foreach (var url in new[] { "/swagger/index.html", "/swagger/v1/swagger.json" })
        {
            using var response = await client.GetAsync(url);
            var expected = environment == "Production" ? HttpStatusCode.NotFound : HttpStatusCode.OK;
            if (response.StatusCode != expected) failures.Add($"{url} returned {response.StatusCode}, expected {expected}.");
        }
        using var openApi = await client.GetAsync("/openapi/v1.json");
        if (environment == "Production")
        {
            Assert.Equal(HttpStatusCode.NotFound, openApi.StatusCode);
        }
        else
        {
            openApi.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await openApi.Content.ReadAsStringAsync());
            Assert.StartsWith("3.1.", document.RootElement.GetProperty("openapi").GetString());
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    private static string? RouteViolation(Dictionary<string, string> reviewed, string key, string scope)
    {
        if (!reviewed.Remove(key, out var expected)) return $"{key} requires explicit review.";
        return expected == scope ? null : $"{key} has scope {scope}, expected {expected}.";
    }

    [Fact]
    public void RouteGuard_RejectsNewEndpointsAndUnreviewedScopeChanges()
    {
        var reviewed = ReviewedRoutes(true, "Production");
        var workspace = Scope(new EndpointMetadataCollection(new AuthorizeAttribute(), new WorkspaceRequiredAttribute()));
        var anonymous = Scope(new EndpointMetadataCollection(new AllowAnonymousAttribute()));
        var account = Scope(new EndpointMetadataCollection(new AuthorizeAttribute(),
            new WorkspaceRequiredAttribute(), new AccountScopedAttribute()));
        Assert.NotNull(RouteViolation(reviewed, "GET api/tenant/new", workspace));
        Assert.NotNull(RouteViolation(reviewed, "GET api/tenant/billing/summary", anonymous));
        Assert.NotNull(RouteViolation(reviewed, "GET api/tenant/tenant-users/get-all", account));
        Assert.NotNull(RouteViolation(reviewed, "GET openapi/{documentName}.json", "public"));
    }

    private static string Scope(EndpointMetadataCollection metadata)
    {
        if (metadata.GetMetadata<IAllowAnonymous>() != null) return "anonymous";
        if (metadata.GetMetadata<IAuthorizeData>() == null) return "public";
        if (metadata.GetMetadata<AccountScopedAttribute>() != null) return "account";
        if (metadata.GetMetadata<WorkspaceRequiredAttribute>() != null) return "workspace";
        return "authenticated";
    }

    private static IEnumerable<string> RequestViolations(MethodInfo action)
    {
        foreach (var parameter in action.GetParameters())
        {
            if (string.Equals(parameter.Name, "tenantId", StringComparison.OrdinalIgnoreCase))
                yield return $"{action.DeclaringType!.Name}.{action.Name} accepts a tenantId parameter.";
            foreach (var type in RequestTypes(parameter.ParameterType))
                if (type.GetProperty("TenantId", BindingFlags.Public | BindingFlags.Instance) != null)
                    yield return $"{type.Name} exposes TenantId to {action.Name}.";
        }
    }

    private static IEnumerable<Type> RequestTypes(Type root)
    {
        var pending = new Stack<Type>();
        var visited = new HashSet<Type>();
        pending.Push(root);
        while (pending.TryPop(out var type))
        {
            if (!visited.Add(type)) continue;
            if (type.IsArray) pending.Push(type.GetElementType()!);
            foreach (var argument in type.GenericTypeArguments) pending.Push(argument);

            if (type != root && type.Namespace?.StartsWith("Querify.Models.", StringComparison.Ordinal) != true)
                continue;

            yield return type;
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                pending.Push(property.PropertyType);
        }
    }

    private sealed record BadRequest(Guid TenantId);
    private static void BadAction(Guid TeNaNtId, BadRequest request) { }
    private sealed record NestedRequest(NestedRequest? Parent, IReadOnlyList<TenantUserDto[]> Members);
    private static void BadNestedAction(NestedRequest request) { }

    [Fact]
    public void RequestGuard_RejectsTenantIdInNestedCollectionsWithoutFollowingCycles()
    {
        var sample = typeof(PortalArchitectureTests).GetMethod(nameof(BadNestedAction),
            BindingFlags.NonPublic | BindingFlags.Static)!;
        Assert.Equal("TenantUserDto exposes TenantId to BadNestedAction.", Assert.Single(RequestViolations(sample)));
    }

    [Fact]
    public void RequestGuard_RejectsTenantIdParametersAndRequestProperties()
    {
        var sample = typeof(PortalArchitectureTests).GetMethod(nameof(BadAction), BindingFlags.NonPublic | BindingFlags.Static)!;
        var failures = RequestViolations(sample).ToList();
        Assert.Contains("PortalArchitectureTests.BadAction accepts a tenantId parameter.", failures);
        Assert.Contains("BadRequest exposes TenantId to BadAction.", failures);
    }

    private static Dictionary<string, string> ReviewedRoutes(bool tenant, string environment)
    {
        var routes = new Dictionary<string, string>(StringComparer.Ordinal);
        void Add(string path, string methods, string scope = "workspace")
        {
            foreach (var method in methods.Split(' ')) routes.Add($"{method} {path}", scope);
        }

        Add("version", "GET", "account");
        // OpenAPI is public only outside production.
        if (environment != "Production") Add("openapi/{documentName}.json", "GET", "public");
        if (tenant)
        {
            Add("api/user/user-profile", "GET PUT", "account");
            Add("api/tenant/tenants/get-all", "GET", "account");
            Add("api/tenant/tenants/create", "POST", "account");
            Add("api/tenant/tenants/update", "POST");
            Add("api/tenant/tenants/get-client-key", "GET");
            Add("api/tenant/tenants/generate-new-client-key", "POST");
            Add("api/tenant/tenant-users/get-all", "GET");
            Add("api/tenant/tenant-users/add-tenant-member", "POST");
            Add("api/tenant/tenant-users/{id:guid}", "DELETE");
            foreach (var name in new[] { "summary", "subscription", "invoices", "payments" })
                Add($"api/tenant/billing/{name}", "GET");

            Add("api/planning/activity", "GET");
            Add("api/planning/activity/{id:guid}/notes", "POST");
            Add("api/planning/lists", "POST");
            Add("api/planning/tasks/{id:guid}/complete-day", "POST");
            foreach (var kind in new[] { "tasks", "events" })
            {
                Add($"api/planning/{kind}", "GET POST");
                Add($"api/planning/{kind}/{{id:guid}}", "GET PUT DELETE");
                Add($"api/planning/{kind}/{{id:guid}}/description", "PATCH");
                Add($"api/planning/{kind}/{{id:guid}}/completion", "PATCH");
            }

            Add("api/integrations/mail", "GET DELETE");
            Add("api/integrations/mail/google", "PUT DELETE");
            Add("api/integrations/mail/watch", "POST DELETE");
            foreach (var name in new[] { "messages", "callback", "connect" })
                Add($"api/integrations/mail/{name}", "POST");
            Add("api/integrations/openai", "GET");
            Add("api/integrations/openai/models", "GET");
            Add("api/integrations/openai/platform/key", "PUT DELETE");
            Add("api/integrations/openai/chatgpt", "DELETE");
            Add("api/integrations/openai/chatgpt/callback", "POST");
            Add("api/integrations/openai/chatgpt/connect", "POST");
            foreach (var name in new[] { "mail", "openai" })
            {
                Add($"api/integrations/{name}/copy", "PUT");
                Add($"api/integrations/{name}/settings", "PUT");
            }
        }
        else
        {
            // Negotiation and delivery belong to the authenticated user across workspaces.
            Add("api/qna/hubs/portal-notifications", "*", "authenticated");
            Add("api/qna/hubs/portal-notifications/negotiate", "*", "authenticated");
            foreach (var name in new[] { "answer", "question", "source", "space", "tag" })
            {
                Add($"api/qna/{name}", "GET POST");
                Add($"api/qna/{name}/{{id:guid}}", "GET PUT DELETE");
            }
            foreach (var name in new[] { "question", "answer", "space" })
                Add($"api/qna/{name}/{{id:guid}}/text", "PATCH");
            Add("api/qna/activity", "GET");
            Add("api/qna/activity/{id:guid}", "GET");
            Add("api/qna/answer/{id:guid}/activate", "POST");
            Add("api/qna/answer/{id:guid}/archive", "POST");
            foreach (var name in new[] { "answer", "question", "space" })
                Add($"api/qna/{name}/{{id:guid}}/source", "POST");
            foreach (var name in new[] { "answer", "question" })
                Add($"api/qna/{name}/{{id:guid}}/source/{{sourceLinkId:guid}}", "DELETE");
            Add("api/qna/space/{id:guid}/source/{sourceId:guid}", "DELETE");
            foreach (var name in new[] { "question", "space" })
            {
                Add($"api/qna/{name}/{{id:guid}}/tag", "POST");
                Add($"api/qna/{name}/{{id:guid}}/tag/{{tagId:guid}}", "DELETE");
            }
            Add("api/qna/source/external-url-inspection", "GET");
            Add("api/qna/source/upload-intent", "POST");
            Add("api/qna/source/{id:guid}/download-url", "GET");
            Add("api/qna/source/{id:guid}/upload-complete", "POST");
            Add("api/qna/source-generation/{runId:guid}", "GET");
            Add("api/qna/source/{sourceId:guid}/generation-runs", "GET");
            Add("api/qna/source/{sourceId:guid}/generate-space", "POST");
        }
        return routes;
    }
}
