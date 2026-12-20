using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using ModelContextProtocol.Authentication;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Xunit;

namespace Querify.Mcp.Test.IntegrationTests.Security;

public sealed partial class McpOAuthTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OfficialClientDiscoversTheExactResourceAndCallsToolsWithTheGrantedScope(bool workspacePath)
    {
        var endpoint = workspacePath ? $"{Resource}/w/{tenant:D}" : Resource;
        var issuer = new TestIssuer(app.GetTestServer().CreateHandler(), endpoint, IssueToken("knowledge:read"));
        using var http = new HttpClient(issuer);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var transport = issuer.Transport(http, workspacePath ? null : tenant);
        await using var mcp = await McpClient.CreateAsync(transport, cancellationToken: timeout.Token);

        Assert.True(issuer.Challenged);
        Assert.True(issuer.Discovered);
        Assert.True(issuer.Exchanged);
        var tools = await mcp.ListToolsAsync(cancellationToken: timeout.Token);
        Assert.Contains(tools, tool => tool.Name == "qna_get_space");
        Assert.DoesNotContain(tools, tool => tool.Name == "tasks_list");
        var result = await mcp.CallToolAsync("qna_get_space", new Dictionary<string, object?> { ["id"] = space },
            cancellationToken: timeout.Token);
        Assert.False(result.IsError is true);
        var data = JsonSerializer.Deserialize<JsonElement>(Assert.IsType<TextContentBlock>(result.Content[0]).Text!);
        Assert.Equal(space, data.GetProperty("id").GetGuid());
        Assert.Equal(tenant, data.GetProperty("tenantId").GetGuid());
    }

    [Fact]
    public async Task OfficialClientCannotExchangeTheCodeWhenTheIssuerRequiresTheResourceToEqualTheAudience()
    {
        var endpoint = $"{Resource}/w/{tenant:D}";
        var issuer = new TestIssuer(app.GetTestServer().CreateHandler(), endpoint, IssueToken("knowledge:read"))
        {
            RequireResourceAsAudience = true
        };
        using var http = new HttpClient(issuer);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            McpClient.CreateAsync(issuer.Transport(http), cancellationToken: timeout.Token));
        Assert.True(issuer.Discovered);
        Assert.Equal(HttpStatusCode.BadRequest, error.StatusCode);
        Assert.Contains("invalid_target", error.Message);
        Assert.False(issuer.Exchanged);
    }

    private sealed class TestIssuer(HttpMessageHandler server, string endpoint, string token) : DelegatingHandler(server)
    {
        private const string ClientId = "querify-test-client";
        private const string Redirect = "http://127.0.0.1:9012/callback";
        private const string Code = "test-code";
        private readonly string metadata = "https://mcp.example.test/.well-known/oauth-protected-resource" +
            new Uri(endpoint).AbsolutePath;
        private string? challenge;
        public bool RequireResourceAsAudience { get; init; }
        public bool Challenged { get; private set; }
        public bool Discovered { get; private set; }
        public bool Exchanged { get; private set; }

        public HttpClientTransport Transport(HttpClient http, Guid? headerTenant = null) => new(new HttpClientTransportOptions
        {
            Endpoint = new Uri(endpoint),
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = headerTenant is { } id
                ? new Dictionary<string, string> { ["X-Tenant-Id"] = id.ToString("D") }
                : null,
            OAuth = new ClientOAuthOptions
            {
                ClientId = ClientId,
                RedirectUri = new Uri(Redirect),
                AdditionalAuthorizationParameters = { ["audience"] = Resource },
                AuthorizationCallbackHandler = Authorize
            }
        }, http);

        private Task<AuthorizationResult?> Authorize(AuthorizationCallbackContext context, CancellationToken cancellationToken)
        {
            Assert.True(Discovered);
            Assert.Equal(Issuer + "authorize", context.AuthorizationUri.GetLeftPart(UriPartial.Path));
            var query = QueryHelpers.ParseQuery(context.AuthorizationUri.Query);
            Assert.Equal(ClientId, query["client_id"].ToString());
            Assert.Equal(Redirect, query["redirect_uri"].ToString());
            Assert.Equal("code", query["response_type"].ToString());
            Assert.Equal(Resource, query["audience"].ToString());
            Assert.Equal(endpoint, query["resource"].ToString());
            var scopes = query["scope"].ToString().Split(' ');
            Assert.Contains("knowledge:read", scopes);
            Assert.Contains("planning:read", scopes);
            Assert.Equal("S256", query["code_challenge_method"].ToString());
            challenge = query["code_challenge"].ToString();
            Assert.NotEmpty(challenge);
            var state = query["state"].ToString();
            Assert.NotEmpty(state);
            return Task.FromResult<AuthorizationResult?>(new AuthorizationResult { Code = Code, State = state, Iss = Issuer });
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = request.RequestUri!.AbsoluteUri;
            if (url == Issuer + ".well-known/oauth-authorization-server")
                return Json(request, new
                {
                    issuer = Issuer, authorization_endpoint = Issuer + "authorize", token_endpoint = Issuer + "token",
                    code_challenge_methods_supported = new[] { "S256" }, response_types_supported = new[] { "code" }
                });
            if (url == Issuer + "token")
            {
                Assert.Equal(HttpMethod.Post, request.Method);
                var form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(ct));
                Assert.Equal("authorization_code", form["grant_type"].ToString());
                Assert.Equal(ClientId, form["client_id"].ToString());
                Assert.Equal(Redirect, form["redirect_uri"].ToString());
                Assert.Equal(Code, form["code"].ToString());
                Assert.Equal(endpoint, form["resource"].ToString());
                var verifier = form["code_verifier"].ToString();
                Assert.NotEmpty(verifier);
                Assert.Equal(challenge, WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))));
                if (RequireResourceAsAudience && form["resource"].ToString() != Resource)
                    return new HttpResponseMessage(HttpStatusCode.BadRequest)
                    {
                        RequestMessage = request, Content = JsonContent.Create(new { error = "invalid_target" })
                    };
                Exchanged = true;
                return Json(request, new { access_token = token, token_type = "Bearer", expires_in = 300, scope = "knowledge:read" });
            }

            var response = await base.SendAsync(request, ct);
            if (url == metadata)
            {
                Assert.True(Challenged);
                var document = JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync(ct));
                Assert.Equal(endpoint, document.GetProperty("resource").GetString());
                Assert.Equal(Issuer, Assert.Single(document.GetProperty("authorization_servers").EnumerateArray()).GetString());
                Discovered = true;
            }
            else if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                Assert.Equal(endpoint, url);
                Assert.Contains($"resource_metadata=\"{metadata}\"", response.Headers.WwwAuthenticate.ToString());
                Challenged = true;
            }
            return response;
        }

        private static HttpResponseMessage Json(HttpRequestMessage request, object body) =>
            new(HttpStatusCode.OK) { RequestMessage = request, Content = JsonContent.Create(body) };
    }
}
