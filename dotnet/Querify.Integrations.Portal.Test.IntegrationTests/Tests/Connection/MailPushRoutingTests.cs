using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;
using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Integrations.Portal.Business.Mail.Google;
using Querify.Integrations.Portal.Business.Mail.Sync;
using Querify.Models.Integrations.Dtos.Mail;
using Xunit;

namespace Querify.Integrations.Portal.Test.IntegrationTests.Tests.Connection;

public sealed class MailPushRoutingTests
{
    private const string OtherSubscription = IntegrationFixture.Subscription + "-second";

    private static MailSettingsRequestDto Settings(string subscription = IntegrationFixture.Subscription,
        string topic = IntegrationFixture.Topic) =>
        new(topic, subscription, IntegrationFixture.ServiceAccount, false, "inbox", "UTC");

    private static async Task<MailStatusDto> Listen(IntegrationFixture fixture)
    {
        using var scope = fixture.SessionScope(fixture.First, fixture.Owner);
        var mail = scope.ServiceProvider.GetRequiredService<IMailService>();
        await mail.ConfigureGoogle(IntegrationFixture.Google, default);
        await mail.CompleteGmail(await IntegrationFlowTests.Begin(mail), default);
        await mail.Configure(Settings(), default);
        await mail.Watch(default);
        return await mail.Status(default);
    }

    private static async Task<bool> Deliver(IntegrationFixture fixture, Guid tenant, string endpoint,
        string subscription = IntegrationFixture.Subscription, string mailbox = "owner@example.test", string? audience = null)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(new { emailAddress = mailbox, historyId = 100 });
        var notice = new MailPushRequestDto(new(Convert.ToBase64String(body)), subscription);
        using var scope = fixture.SessionScope(Guid.Empty, Guid.Empty);
        var mail = scope.ServiceProvider.GetRequiredService<IMailService>();
        return await mail.Receive(tenant, Guid.Parse(endpoint.Split('/').Last()), notice,
            fixture.Sign(audience ?? endpoint), default);
    }

    private static async Task<MailStatusDto> Status(IntegrationFixture fixture, Guid tenant)
    {
        using var scope = fixture.SessionScope(tenant, fixture.Owner);
        return await scope.ServiceProvider.GetRequiredService<IMailService>().Status(default);
    }

    [Fact]
    public async Task PublicApiAcceptsOnlySignedPushForTheSavedTenantAndProfile()
    {
        using var fixture = new IntegrationFixture();
        var url = new Uri((await Listen(fixture)).PushEndpoint!);
        await using var host = fixture.PublicHost();
        using var client = host.CreateClient(new() { AllowAutoRedirect = false });
        var routes = host.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToArray();
        Assert.Contains(routes, route => route.RoutePattern.RawText == "version");
        Assert.Contains(routes, route => route.RoutePattern.RawText == "api/public/billing/webhooks/stripe");
        var push = Assert.Single(routes, route =>
            route.RoutePattern.RawText!.StartsWith("api/integrations/") ||
            route.RoutePattern.RawText.StartsWith("api/planning/"));
        Assert.Equal("api/integrations/mail/push/{tenantId:guid}/{id:guid}", push.RoutePattern.RawText);
        Assert.NotNull(push.Metadata.GetMetadata<IAllowAnonymous>());
        Assert.Equal("POST", Assert.Single(push.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods));
        var data = JsonSerializer.SerializeToUtf8Bytes(new { emailAddress = "owner@example.test", historyId = 100 });
        var notice = new MailPushRequestDto(new(Convert.ToBase64String(data)), IntegrationFixture.Subscription);
        var wrongTenant = url.AbsolutePath.Replace(fixture.First.ToString(), fixture.Second.ToString());
        var noTenant = url.AbsolutePath.Replace($"{fixture.First}/", "");
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync(noTenant, notice)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(url, notice)).StatusCode);
        client.DefaultRequestHeaders.Add("X-Tenant-Id", fixture.Second.ToString());
        client.DefaultRequestHeaders.Add("Authorization", fixture.Sign(url.AbsoluteUri));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(wrongTenant, notice)).StatusCode);
        Assert.Null((await Status(fixture, fixture.First)).LastPushUtc);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(url, notice)).StatusCode);
        Assert.NotNull((await Status(fixture, fixture.First)).LastPushUtc);
    }

    [Fact]
    public async Task EarlyPushIsRetriedUntilTheGmailWatchCursorIsSaved()
    {
        var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var fixture = new IntegrationFixture
        {
            Mailbox = async (request, ct) =>
            {
                Assert.EndsWith("/watch", request.RequestUri!.AbsolutePath);
                requested.SetResult();
                await resume.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new
                    {
                        historyId = "100",
                        expiration = DateTimeOffset.UtcNow.AddDays(7).ToUnixTimeMilliseconds().ToString()
                    })
                };
            }
        };
        var watch = Listen(fixture);
        await requested.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var url = (await Status(fixture, fixture.First)).PushEndpoint!;
        try
        {
            var retry = await Assert.ThrowsAsync<ApiErrorException>(() => Deliver(fixture, fixture.First, url));
            Assert.Equal(503, retry.ErrorCode);
            Assert.Equal("mail_sync_pending", retry.Message);
        }
        finally
        {
            resume.SetResult();
        }
        Assert.Null((await watch).LastPushUtc);
        Assert.True(await Deliver(fixture, fixture.First, url));
        Assert.NotNull((await Status(fixture, fixture.First)).LastPushUtc);
    }

    [Fact]
    public async Task PubSubFieldsAreOptionalAsAGroupAndClearingThemReleasesTheSubscription()
    {
        using var fixture = new IntegrationFixture();
        var original = await Listen(fixture);
        using (var scope = fixture.SessionScope(fixture.First, fixture.Owner))
        {
            var mail = scope.ServiceProvider.GetRequiredService<IMailService>();
            foreach (var partial in new[]
                     {
                         Settings() with { Topic = null }, Settings() with { ServiceAccount = null },
                         Settings() with { Subscription = null }
                     })
                Assert.Equal(422, (await Assert.ThrowsAsync<ApiErrorException>(
                    () => mail.Configure(partial, default))).ErrorCode);
            await mail.Configure(new(null, null, null, false, "inbox", "UTC"), default);
            var status = await mail.Status(default);
            Assert.False(status.PushConfigured);
            Assert.False(status.Watching);
            Assert.Null(status.VerificationRequestedUtc);
        }
        Assert.Equal(403, (await Assert.ThrowsAsync<ApiErrorException>(() =>
            Deliver(fixture, fixture.First, original.PushEndpoint!))).ErrorCode);
        using var second = fixture.SessionScope(fixture.Second, fixture.Owner);
        var copy = second.ServiceProvider.GetRequiredService<IMailService>();
        await copy.ConfigureGoogle(IntegrationFixture.Google, default);
        await copy.CopyGmail(new(fixture.First), default);
        Assert.True(await copy.Configure(Settings(), default));
    }

    [Fact]
    public async Task DeliveryNeedsMatchingTenantSubscriptionAudienceAndMailboxEvenAtTheInitialCursor()
    {
        using var fixture = new IntegrationFixture();
        var listening = await Listen(fixture);
        var url = listening.PushEndpoint!;
        Assert.StartsWith($"https://api.example.test/api/integrations/mail/push/{fixture.First:D}/", url);
        Assert.True(listening.Watching);
        Assert.NotNull(listening.VerificationRequestedUtc);
        Assert.Null(listening.LastPushUtc);
        Assert.Equal(403, (await Assert.ThrowsAsync<ApiErrorException>(() =>
            Deliver(fixture, fixture.Second, url))).ErrorCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<ApiErrorException>(() =>
            Deliver(fixture, fixture.First, url, OtherSubscription))).ErrorCode);
        Assert.True(await Deliver(fixture, fixture.First, url, mailbox: "other@example.test"));
        Assert.Null((await Status(fixture, fixture.First)).LastPushUtc);
        Assert.True(await Deliver(fixture, fixture.First, url));
        var verified = await Status(fixture, fixture.First);
        Assert.True(verified.LastPushUtc >= verified.VerificationRequestedUtc);
        Assert.Null(verified.LastSyncUtc);
        Assert.Equal(0, fixture.Inferences);
    }

    [Fact]
    public async Task CopiedMailboxNeedsItsOwnSubscriptionAndKeepsTheSameTopic()
    {
        using var fixture = new IntegrationFixture();
        var original = await Listen(fixture);
        using (var scope = fixture.SessionScope(fixture.Second, fixture.Owner))
        {
            var mail = scope.ServiceProvider.GetRequiredService<IMailService>();
            await mail.ConfigureGoogle(IntegrationFixture.Google, default);
            await mail.CopyGmail(new(fixture.First), default);
            var copy = await mail.Status(default);
            Assert.Null(copy.Subscription);
            Assert.False(copy.PushConfigured);
            Assert.Contains($"/{fixture.Second:D}/", copy.PushEndpoint!);
            Assert.NotEqual(original.PushEndpoint, copy.PushEndpoint);
            var error = await Assert.ThrowsAsync<ApiErrorException>(() => mail.Configure(Settings(), default));
            Assert.Equal(409, error.ErrorCode);
            Assert.Equal("mail_subscription_in_use", error.Message);
        }
        using (var scope = fixture.SessionScope(fixture.Second, fixture.Owner))
        {
            var mail = scope.ServiceProvider.GetRequiredService<IMailService>();
            var error = await Assert.ThrowsAsync<ApiErrorException>(() => mail.Configure(
                Settings(OtherSubscription, IntegrationFixture.Topic + "-other"), default));
            Assert.Equal("mail_topic_conflict", error.Message);
        }
        using (var scope = fixture.SessionScope(fixture.Second, fixture.Owner))
        {
            var mail = scope.ServiceProvider.GetRequiredService<IMailService>();
            await mail.Configure(Settings(OtherSubscription), default);
            await mail.Watch(default);
        }
        var second = await Status(fixture, fixture.Second);
        Assert.Equal(403, (await Assert.ThrowsAsync<ApiErrorException>(() =>
            Deliver(fixture, fixture.Second, second.PushEndpoint!, OtherSubscription, audience: original.PushEndpoint))).ErrorCode);
        Assert.True(await Deliver(fixture, fixture.Second, second.PushEndpoint!, OtherSubscription));
        Assert.NotNull((await Status(fixture, fixture.Second)).LastPushUtc);
        Assert.Null((await Status(fixture, fixture.First)).LastPushUtc);
        using (var scope = fixture.SessionScope(fixture.First, fixture.Owner))
            await scope.ServiceProvider.GetRequiredService<IMailService>().StopWatch(default);
        Assert.True((await Status(fixture, fixture.Second)).Watching);
        Assert.False((await Status(fixture, fixture.First)).Watching);
    }

    [Fact]
    public async Task LegacyGrantNeedsItsMatchingClientAndSubscriptionConfirmation()
    {
        using var fixture = new IntegrationFixture();
        var original = (await Listen(fixture)).PushEndpoint!;
        using (var scope = fixture.SessionScope(fixture.First, fixture.Owner))
        {
            // Before per-user configuration, only the grant and configured endpoint were saved.
            var vault = scope.ServiceProvider.GetRequiredService<IntegrationVault>();
            await vault.Open(default);
            vault.Remove(GoogleClient.Key);
            scope.ServiceProvider.GetRequiredService<MailStore>().Update(state => state with { PushOrigin = null });
            await vault.Commit(default);
        }
        var legacy = await Status(fixture, fixture.First);
        Assert.False(legacy.Connected);
        Assert.False(legacy.GoogleClientSecretSet);
        Assert.Equal(IntegrationFixture.Google.ClientId, legacy.GoogleClientId);
        Assert.Null(legacy.PushEndpoint);
        Assert.Equal(403, (await Assert.ThrowsAsync<ApiErrorException>(() =>
            Deliver(fixture, fixture.First, original))).ErrorCode);
        using var session = fixture.SessionScope(fixture.First, fixture.Owner);
        var mail = session.ServiceProvider.GetRequiredService<IMailService>();
        await mail.ConfigureGoogle(IntegrationFixture.Google, default);
        var restored = await mail.Status(default);
        Assert.True(restored.Connected);
        Assert.Equal(original, restored.PushEndpoint);
        Assert.True(restored.PushEndpointChanged);
        Assert.False(restored.PushConfigured);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RemovingOrReplacingClientInvalidatesTheGrantAndItsPushRoute(bool remove)
    {
        using var fixture = new IntegrationFixture();
        var old = (await Listen(fixture)).PushEndpoint!;
        using (var scope = fixture.SessionScope(fixture.First, fixture.Owner))
        {
            var mail = scope.ServiceProvider.GetRequiredService<IMailService>();
            if (remove)
                await mail.RemoveGoogle(default);
            else
                await mail.ConfigureGoogle(IntegrationFixture.Google with
                    { ClientId = "replacement.apps.googleusercontent.com", ClientSecret = "new-secret" }, default);
        }
        var status = await Status(fixture, fixture.First);
        Assert.False(status.Connected);
        Assert.False(status.Watching);
        Assert.Null(status.Subscription);
        Assert.Equal(!remove, status.GoogleClientSecretSet);
        Assert.Equal(remove, status.PushEndpoint == null);
        Assert.NotEqual(old, status.PushEndpoint);
        Assert.Equal(403, (await Assert.ThrowsAsync<ApiErrorException>(() =>
            Deliver(fixture, fixture.First, old))).ErrorCode);
    }

    [Fact]
    public async Task ChangedPublicOriginRequiresSavingAndVerifyingTheNewAudience()
    {
        using var fixture = new IntegrationFixture();
        var old = (await Listen(fixture)).PushEndpoint!;
        await Deliver(fixture, fixture.First, old);
        using (var scope = fixture.SessionScope(fixture.First, fixture.Owner))
        {
            var mail = scope.ServiceProvider.GetRequiredService<IMailService>();
            await mail.ConfigureGoogle(IntegrationFixture.Google with
                { ClientSecret = null, PushOrigin = "https://new.example.test/gateway/" }, default);
            var changed = await mail.Status(default);
            Assert.True(changed.PushEndpointChanged);
            Assert.False(changed.PushConfigured);
            Assert.Null(changed.LastPushUtc);
            Assert.StartsWith("https://new.example.test/gateway/api/", changed.PushEndpoint!);
            Assert.Equal(422, (await Assert.ThrowsAsync<ApiErrorException>(() => mail.Watch(default))).ErrorCode);
        }
        Assert.Equal(403, (await Assert.ThrowsAsync<ApiErrorException>(() =>
            Deliver(fixture, fixture.First, old))).ErrorCode);
        using (var scope = fixture.SessionScope(fixture.First, fixture.Owner))
        {
            var mail = scope.ServiceProvider.GetRequiredService<IMailService>();
            await mail.Configure(Settings(), default);
            var saved = await mail.Status(default);
            Assert.False(saved.PushEndpointChanged);
            Assert.True(saved.PushConfigured);
            Assert.Null(saved.LastPushUtc);
            Assert.Null(saved.VerificationRequestedUtc);
            await mail.Watch(default);
        }
        var url = (await Status(fixture, fixture.First)).PushEndpoint!;
        Assert.Equal(403, (await Assert.ThrowsAsync<ApiErrorException>(() =>
            Deliver(fixture, fixture.First, url, audience: old))).ErrorCode);
        Assert.True(await Deliver(fixture, fixture.First, url));
        Assert.NotNull((await Status(fixture, fixture.First)).LastPushUtc);
    }

    [Fact]
    public async Task ANewUserOrARecreatedConnectionNeverInheritsThePreviousRoute()
    {
        using var fixture = new IntegrationFixture();
        var old = (await Listen(fixture)).PushEndpoint!;
        foreach (var user in new[] { fixture.Other, fixture.Owner })
        {
            using var scope = fixture.SessionScope(fixture.First, user);
            var mail = scope.ServiceProvider.GetRequiredService<IMailService>();
            if (user == fixture.Owner)
                await mail.DisconnectGmail(default);
            else
                await mail.ConfigureGoogle(IntegrationFixture.Google, default);
            var endpoint = (await mail.Status(default)).PushEndpoint;
            Assert.NotNull(endpoint);
            Assert.NotEqual(old, endpoint);
            await mail.CompleteGmail(await IntegrationFlowTests.Begin(mail), default);
            var current = await mail.Status(default);
            Assert.Equal(endpoint, current.PushEndpoint);
            Assert.Null(current.Subscription);
            await mail.CompleteGmail(await IntegrationFlowTests.Begin(mail), default);
            Assert.Equal(current.PushEndpoint, (await mail.Status(default)).PushEndpoint);
        }
        Assert.Equal(403, (await Assert.ThrowsAsync<ApiErrorException>(() =>
            Deliver(fixture, fixture.First, old))).ErrorCode);
    }
}
