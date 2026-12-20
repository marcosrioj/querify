using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;
using Querify.Integrations.Portal.Business.OpenAi.Abstractions;
using Querify.Integrations.Portal.Business.OpenAi.ChatGpt;
using Querify.Integrations.Portal.Test.IntegrationTests.Tests.Connection;
using Querify.Models.Integrations.Dtos.Connection;
using Xunit;

namespace Querify.Integrations.Portal.Test.IntegrationTests.Tests.OpenAi;

public sealed class OpenAiSelectionTests
{
    private const string Key = "sk-synthetic-test-credential-1234";
    private static readonly OpenAiPrompt Prompt = new(
        "Sort the sample.", "Synthetic text.", "sample", new JsonObject { ["type"] = "object" });

    [Fact]
    public async Task InferenceRequiresExplicitActivationEvenAfterSavingAKeyAndBrowsingModels()
    {
        using var fixture = new IntegrationFixture();
        using var session = fixture.SessionScope(fixture.First, fixture.Owner);
        var ai = session.ServiceProvider.GetRequiredService<IOpenAiService>();
        await ai.SavePlatformKey(new(Key), default);
        Assert.NotEmpty(await ai.Models("platform", default));
        var status = await ai.Status(default);
        Assert.True(status.Platform.Connected);
        Assert.Null(status.Provider);
        Assert.False(status.Ready);
        Assert.Equal("openai_provider_required", status.Problem);
        Assert.Equal("openai_provider_required", (await Assert.ThrowsAsync<ApiErrorException>(
            () => ai.Respond(Prompt, default))).Message);

        await ai.Configure(new("platform", "gpt-5-mini", "low"), default);
        Assert.Equal("chatgpt_unavailable", (await Assert.ThrowsAsync<ApiErrorException>(
            () => ai.Configure(new("chatgpt", "sample-mini", "low"), default))).Message);
        Assert.Equal("openai_model_invalid", (await Assert.ThrowsAsync<ApiErrorException>(
            () => ai.Configure(new("platform", "invalid", "high"), default))).Message);
        var selected = await ai.Status(default);
        Assert.True(selected.Ready);
        Assert.Equal("platform", selected.Provider);
        Assert.Equal("gpt-5-mini", selected.Platform.Model);
        Assert.Equal("low", selected.Platform.Effort);

        await ai.RemovePlatformKey(default);
        var disconnected = await ai.Status(default);
        Assert.False(disconnected.Ready);
        Assert.Equal("platform", disconnected.Provider);
        Assert.Equal("openai_key_required", disconnected.Problem);
        Assert.Equal("openai_key_required", (await Assert.ThrowsAsync<ApiErrorException>(
            () => ai.Respond(Prompt, default))).Message);
    }

    [Fact]
    public async Task CopyOnlyImportsTheNamedCredentialForTheSameUserAndKeepsLocalSettings()
    {
        using var fixture = new IntegrationFixture();
        using (var session = fixture.SessionScope(fixture.First, fixture.Owner))
        {
            var ai = session.ServiceProvider.GetRequiredService<IOpenAiService>();
            await ai.SavePlatformKey(new(Key), default);
            await ai.Configure(new("platform", "gpt-5-mini", "low"), default);
        }
        using (var session = fixture.SessionScope(fixture.Second, fixture.Other))
        {
            var ai = session.ServiceProvider.GetRequiredService<IOpenAiService>();
            Assert.Equal("openai_key_required", (await Assert.ThrowsAsync<ApiErrorException>(
                () => ai.CopyOpenAi(new(fixture.First, "platform"), default))).Message);
            Assert.False((await ai.Status(default)).Platform.Connected);
        }
        using (var session = fixture.SessionScope(fixture.Second, fixture.Owner))
        {
            var ai = session.ServiceProvider.GetRequiredService<IOpenAiService>();
            Assert.Equal("openai_provider_invalid", (await Assert.ThrowsAsync<ApiErrorException>(
                () => ai.CopyOpenAi(new(fixture.First, "unknown"), default))).Message);
            Assert.False((await ai.Status(default)).Platform.Connected);
            await ai.SavePlatformKey(new("sk-synthetic-test-credential-5678"), default);
            await ai.Configure(new("platform", "gpt-5-mini", "high"), default);
            await ai.CopyOpenAi(new(fixture.First, "platform"), default);
            var destination = await ai.Status(default);
            Assert.True(destination.Ready);
            Assert.Equal("platform", destination.Provider);
            Assert.Equal("1234", destination.Platform.KeyHint);
            Assert.Equal("high", destination.Platform.Effort);
        }
    }

    private static int CallbackPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static async Task SignIn(IntegrationFixture fixture, int port)
    {
        using var browser = new HttpClient(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false });
        AuthorizationRequestDto request;
        using (var session = fixture.SessionScope(fixture.First, fixture.Owner))
        {
            var ai = session.ServiceProvider.GetRequiredService<IOpenAiService>();
            var query = QueryHelpers.ParseQuery(new Uri(await ai.BeginChatGpt(default)).Query);
            Assert.Equal("Querify", query["agent_name_hint"]);
            fixture.Nonce = query["nonce"];
            fixture.Challenge = query["code_challenge"];
            var redirect = query["redirect_uri"].ToString();
            Assert.Equal($"http://127.0.0.1:{port}/auth/callback", redirect);
            using var wrong = await browser.GetAsync(redirect + "?code=code&state=other");
            Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
            using var response = await browser.GetAsync(redirect + $"?code=code&state={query["state"]}&client_id=issued");
            Assert.Equal(HttpStatusCode.Found, response.StatusCode);
            var result = response.Headers.Location!;
            Assert.Equal("http://localhost:5500/app/integrations/openai", result.GetLeftPart(UriPartial.Path));
            var values = QueryHelpers.ParseQuery(result.Fragment[1..]);
            request = new(values["code"].ToString(), values["state"].ToString(), values["client_id"]);
        }
        using (var session = fixture.SessionScope(fixture.First, fixture.Owner))
        {
            var ai = session.ServiceProvider.GetRequiredService<IOpenAiService>();
            Assert.True(await ai.CompleteChatGpt(request, default));
            Assert.Null((await ai.Status(default)).Provider);
            await Assert.ThrowsAsync<ApiErrorException>(() => ai.CompleteChatGpt(request, default));
        }
    }

    [Theory]
    [InlineData("chatgpt", "chatgpt_quota", "chatgpt_disconnected")]
    [InlineData("platform", "openai_quota", "openai_key_required")]
    public async Task OnlyTheSelectedProviderMayRespondEvenAfterQuotaOrDisconnection(
        string provider, string quota, string problem)
    {
        var port = CallbackPort();
        using var fixture = new IntegrationFixture(port);
        await SignIn(fixture, port);
        using var session = fixture.SessionScope(fixture.First, fixture.Owner);
        var ai = session.ServiceProvider.GetRequiredService<IOpenAiService>();
        await ai.SavePlatformKey(new(Key), default);
        await ai.Configure(new("platform", "gpt-5-mini", "low"), default);
        Assert.Equal("openai_model_invalid", (await Assert.ThrowsAsync<ApiErrorException>(
            () => ai.Configure(new("chatgpt", "sample-mini", null), default))).Message);
        Assert.Equal("platform", (await ai.Status(default)).Provider);
        await ai.Configure(new("chatgpt", "sample-mini", "high"), default);
        if (provider == "platform") await ai.Configure(new("platform", "gpt-5-mini", "low"), default);

        await ai.Respond(Prompt, default);
        Assert.Equal(provider == "platform"
            ? ("platform", "gpt-5-mini", "low")
            : ("chatgpt", "sample-mini", "high"), fixture.Responses[^1]);
        var count = fixture.Responses.Count;
        fixture.OutOfQuota = true;
        Assert.Equal(quota, (await Assert.ThrowsAsync<ApiErrorException>(() => ai.Respond(Prompt, default))).Message);
        Assert.Equal(count + 1, fixture.Responses.Count);
        Assert.Equal(provider, fixture.Responses[^1].Provider);

        if (provider == "platform") await ai.RemovePlatformKey(default);
        else await ai.DisconnectChatGpt(default);
        var disconnected = await ai.Status(default);
        Assert.Equal(provider, disconnected.Provider);
        Assert.True(provider == "platform" ? disconnected.ChatGpt.Connected : disconnected.Platform.Connected);
        Assert.False(disconnected.Ready);
        Assert.Equal(problem, disconnected.Problem);
        Assert.Equal(problem, (await Assert.ThrowsAsync<ApiErrorException>(() => ai.Respond(Prompt, default))).Message);
        Assert.Equal(count + 1, fixture.Responses.Count);
    }

    [Fact]
    public async Task ExpiredRegistrationCanBeDisconnectedBeforeCopyingAnother()
    {
        var port = CallbackPort();
        using var fixture = new IntegrationFixture(port);
        await SignIn(fixture, port);
        using var session = fixture.SessionScope(fixture.Second, fixture.Owner);
        var vault = session.ServiceProvider.GetRequiredService<IntegrationVault>();
        await vault.Open(default);
        var expired = new ChatGptProfile
        {
            HostId = Guid.NewGuid(), ClientId = "issued", Subject = "plan", Email = "planner@example.test",
            RefreshToken = "plan-refresh",
            RefreshExpiresUtc = DateTimeOffset.UnixEpoch
        };
        vault.SaveGrant(expired.HostId, expired);
        session.ServiceProvider.GetRequiredService<ChatGptAccount>().Save(expired);
        await vault.Commit(default);

        var ai = session.ServiceProvider.GetRequiredService<IOpenAiService>();
        var status = (await ai.Status(default)).ChatGpt;
        Assert.True(status.Linked);
        Assert.False(status.Connected);
        Assert.Null(status.Email);
        Assert.Equal("chatgpt_disconnect_first", (await Assert.ThrowsAsync<ApiErrorException>(
            () => ai.CopyOpenAi(new(fixture.First, "chatgpt"), default))).Message);
        await ai.DisconnectChatGpt(default);
        Assert.False((await ai.Status(default)).ChatGpt.Linked);
        await ai.CopyOpenAi(new(fixture.First, "chatgpt"), default);
        Assert.True((await ai.Status(default)).ChatGpt.Connected);
    }

    [Fact]
    public async Task LocalChatGptValidatesStateAndSharesOneRegistrationWithIndependentModels()
    {
        var port = CallbackPort();
        using var fixture = new IntegrationFixture(port);
        await SignIn(fixture, port);
        using (var session = fixture.SessionScope(fixture.First, fixture.Owner))
        {
            var ai = session.ServiceProvider.GetRequiredService<IOpenAiService>();
            await ai.SavePlatformKey(new(Key), default);
            await ai.Configure(new("platform", "gpt-5-mini", "low"), default);
        }
        using (var session = fixture.SessionScope(fixture.Second, fixture.Owner))
        {
            var ai = session.ServiceProvider.GetRequiredService<IOpenAiService>();
            Assert.True(await ai.CopyOpenAi(new(fixture.First, "chatgpt"), default));
            var copy = await ai.Status(default);
            Assert.True(copy.ChatGpt.Connected);
            Assert.False(copy.Platform.Connected);
            Assert.False(copy.Ready);
            Assert.Null(copy.Provider);
            Assert.Equal("openai_provider_required", copy.Problem);
        }
        using (var session = fixture.SessionScope(fixture.First, fixture.Owner))
        {
            var ai = session.ServiceProvider.GetRequiredService<IOpenAiService>();
            Assert.True(await ai.Configure(new("chatgpt", "sample-mini", "low"), default));
        }
        using (var session = fixture.SessionScope(fixture.Second, fixture.Owner))
        {
            var ai = session.ServiceProvider.GetRequiredService<IOpenAiService>();
            await ai.CopyOpenAi(new(fixture.First, "chatgpt"), default);
            var copy = await ai.Status(default);
            Assert.False(copy.Ready);
            Assert.Null(copy.ChatGpt.Model);
            Assert.Null(copy.ChatGpt.Effort);
            Assert.DoesNotContain("plan-refresh", JsonSerializer.Serialize(copy));
            Assert.True(await ai.Configure(new("chatgpt", "sample-mini", "high"), default));
            await ai.CopyOpenAi(new(fixture.First, "platform"), default);
            await ai.CopyOpenAi(new(fixture.First, "chatgpt"), default);
            var chosen = await ai.Status(default);
            Assert.Equal("chatgpt", chosen.Provider);
            Assert.Equal("high", chosen.ChatGpt.Effort);
            Assert.True(chosen.Platform.Connected);
            await ai.Respond(Prompt, default);
            Assert.Equal(("chatgpt", "sample-mini", "high"), fixture.Responses[^1]);
        }
        using (var session = fixture.SessionScope(fixture.First, fixture.Owner))
        {
            var ai = session.ServiceProvider.GetRequiredService<IOpenAiService>();
            Assert.Equal("low", (await ai.Status(default)).ChatGpt.Effort);
            await ai.DisconnectChatGpt(default);
            Assert.Equal(0, fixture.Revocations);
        }
        using (var session = fixture.SessionScope(fixture.Second, fixture.Owner))
        {
            var ai = session.ServiceProvider.GetRequiredService<IOpenAiService>();
            Assert.True((await ai.Status(default)).Ready);
            Assert.True(await ai.DisconnectChatGpt(default));
            Assert.Equal(1, fixture.Revocations);
            Assert.False((await ai.Status(default)).Ready);
        }
    }
}
