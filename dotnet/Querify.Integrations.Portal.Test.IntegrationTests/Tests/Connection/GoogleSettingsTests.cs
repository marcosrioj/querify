using Microsoft.Extensions.DependencyInjection;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Models.Integrations.Dtos.Mail;
using Xunit;

namespace Querify.Integrations.Portal.Test.IntegrationTests.Tests.Connection;

public sealed class GoogleSettingsTests
{
    [Fact]
    public async Task AuthorizationRequiresValidCredentialsButNoPushOrigin()
    {
        using var fixture = new IntegrationFixture();
        using var scope = fixture.SessionScope(fixture.First, fixture.Owner);
        var mail = scope.ServiceProvider.GetRequiredService<IMailService>();
        var settings = IntegrationFixture.Google with { PushOrigin = null };
        Assert.Equal("https://portal.example.test/app/integrations/gmail", (await mail.Status(default)).GoogleRedirectUri);
        Assert.Equal("google_unconfigured", (await Assert.ThrowsAsync<ApiErrorException>(
            () => mail.ConnectGmail(default))).Message);
        foreach (var invalid in new[]
                 {
                     settings with { ClientId = "wrong.example.test" }, settings with { ClientSecret = null },
                     settings with { ClientSecret = "two words" }, settings with { ClientSecret = new string('a', 513) }
                 })
            Assert.Equal("invalid_google_client", (await Assert.ThrowsAsync<ApiErrorException>(
                () => mail.ConfigureGoogle(invalid, default))).Message);

        await mail.ConfigureGoogle(settings, default);
        await mail.CompleteGmail(await IntegrationFlowTests.Begin(mail), default);
        var status = await mail.Status(default);
        Assert.True(status.Connected);
        Assert.Null(status.PushEndpoint);
        var push = new MailSettingsRequestDto(IntegrationFixture.Topic, IntegrationFixture.Subscription,
            IntegrationFixture.ServiceAccount, false, "inbox", "UTC");
        Assert.Equal("mail_push_unconfigured", (await Assert.ThrowsAsync<ApiErrorException>(
            () => mail.Configure(push, default))).Message);
    }

    [Fact]
    public async Task InvalidOriginsNeverReplaceSavedCredentialsOrEndpoint()
    {
        using var fixture = new IntegrationFixture();
        using var scope = fixture.SessionScope(fixture.First, fixture.Owner);
        var mail = scope.ServiceProvider.GetRequiredService<IMailService>();
        await mail.ConfigureGoogle(IntegrationFixture.Google, default);
        var original = (await mail.Status(default)).PushEndpoint;
        foreach (var origin in new[]
                 {
                     "http://api.example.test", "https://localhost", "https://test.local", "https://127.0.0.1",
                     "https://user:password@example.test", "https://example.test/?x=1", "https://example.test/#x",
                     "https://portal.example.test/app/integrations/gmail",
                     "https://example.test/gateway/api/integrations/mail/push/tenant/profile"
                 })
        {
            var invalid = IntegrationFixture.Google with { PushOrigin = origin, ClientSecret = "invalid-change" };
            var error = await Assert.ThrowsAsync<ApiErrorException>(() => mail.ConfigureGoogle(invalid, default));
            Assert.Equal(422, error.ErrorCode);
            Assert.Equal("invalid_google_push_origin", error.Message);
        }
        Assert.Equal(original, (await mail.Status(default)).PushEndpoint);
        await mail.CompleteGmail(await IntegrationFlowTests.Begin(mail), default);
        Assert.Equal(IntegrationFixture.Google.ClientSecret, Assert.Single(fixture.GoogleExchanges).ClientSecret);
    }

    [Fact]
    public async Task AnInFlightAuthorizationCannotRestoreRemovedCredentials()
    {
        using var fixture = new IntegrationFixture();
        using var scope = fixture.SessionScope(fixture.First, fixture.Owner);
        var mail = scope.ServiceProvider.GetRequiredService<IMailService>();
        await mail.ConfigureGoogle(IntegrationFixture.Google, default);
        var callback = await IntegrationFlowTests.Begin(mail);
        fixture.OnGoogleExchange = async () =>
        {
            using var competing = scope.ServiceProvider.CreateScope();
            await competing.ServiceProvider.GetRequiredService<IMailService>().RemoveGoogle(default);
        };
        var error = await Assert.ThrowsAsync<ApiErrorException>(() => mail.CompleteGmail(callback, default));
        Assert.Equal(409, error.ErrorCode);
        Assert.Equal("integration_changed", error.Message);

        using var current = fixture.SessionScope(fixture.First, fixture.Owner);
        var reconfigured = current.ServiceProvider.GetRequiredService<IMailService>();
        Assert.False((await reconfigured.Status(default)).GoogleClientSecretSet);
        await reconfigured.ConfigureGoogle(IntegrationFixture.Google, default);
        Assert.False((await reconfigured.Status(default)).Connected);
    }

    [Fact]
    public async Task EachMemberUsesTheirOwnClientForAuthorizationAndTheirRotatedSecretForRefresh()
    {
        using var fixture = new IntegrationFixture { GoogleTokenLifetime = 10 };
        foreach (var user in new[] { fixture.Owner, fixture.Other })
        {
            using var scope = fixture.SessionScope(fixture.First, user);
            var mail = scope.ServiceProvider.GetRequiredService<IMailService>();
            var id = $"{user:N}.apps.googleusercontent.com";
            var settings = IntegrationFixture.Google with { ClientId = id, ClientSecret = $"secret-{user:N}" };
            await mail.ConfigureGoogle(settings, default);
            var endpoint = (await mail.Status(default)).PushEndpoint;
            var mismatch = IntegrationFixture.Google with { ClientSecret = null };
            Assert.Equal("invalid_google_client", (await Assert.ThrowsAsync<ApiErrorException>(
                () => mail.ConfigureGoogle(mismatch, default))).Message);
            await mail.ConfigureGoogle(settings with { ClientSecret = "" }, default);
            await mail.CompleteGmail(await IntegrationFlowTests.Begin(mail, id), default);
            Assert.Equal((id, settings.ClientSecret), fixture.GoogleExchanges.Last());

            var pending = await IntegrationFlowTests.Begin(mail, id);
            await mail.ConfigureGoogle(settings with { ClientSecret = $"rotated-{user:N}" }, default);
            Assert.Equal(403, (await Assert.ThrowsAsync<ApiErrorException>(
                () => mail.CompleteGmail(pending, default))).ErrorCode);
            Assert.Equal(endpoint, (await mail.Status(default)).PushEndpoint);
        }
        foreach (var user in new[] { fixture.Owner, fixture.Other })
        {
            using var scope = fixture.SessionScope(fixture.First, user);
            var mail = scope.ServiceProvider.GetRequiredService<IMailService>();
            Assert.True((await mail.Status(default)).Connected);
            Assert.NotNull(await scope.ServiceProvider.GetRequiredService<IGoogleMailCredentials>().GetAccess(default));
            Assert.Equal(($"{user:N}.apps.googleusercontent.com", $"rotated-{user:N}"), fixture.GoogleExchanges.Last());
        }
        Assert.Equal(4, fixture.GoogleExchanges.Count);
    }
}
