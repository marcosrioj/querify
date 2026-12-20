using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Integrations.Common.Persistence.IntegrationsDb.DbContext;
using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Integrations.Portal.Business.Mail.Google;
using Querify.Integrations.Portal.Business.OpenAi.Abstractions;
using Querify.Models.Integrations.Dtos.Connection;
using Querify.Models.Integrations.Dtos.Mail;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;
using Querify.Planning.Portal.Business.TaskItem.Abstractions;
using Xunit;

namespace Querify.Integrations.Portal.Test.IntegrationTests.Tests.Connection;

public sealed class IntegrationFlowTests
{
    private const string SampleKey = "sk-synthetic-test-credential-1234";

    internal static async Task<AuthorizationRequestDto> Begin(IMailService mail, string? clientId = null)
    {
        var authorization = new Uri(await mail.ConnectGmail(default));
        var query = QueryHelpers.ParseQuery(authorization.Query);
        Assert.Equal("accounts.google.com", authorization.Host);
        Assert.Equal(clientId ?? IntegrationFixture.Google.ClientId, query["client_id"]);
        Assert.False(query.ContainsKey("client_secret"));
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.DoesNotContain("calendar", query["scope"].ToString());
        Assert.DoesNotContain("tasks", query["scope"].ToString());
        Assert.Equal("https://portal.example.test/app/integrations/gmail", query["redirect_uri"]);
        return new AuthorizationRequestDto("code", query["state"].ToString());
    }

    [Fact]
    public async Task OAuthRequiresTheSameTenantAndUserAndConsumesStateOnce()
    {
        using var fixture = new IntegrationFixture();
        AuthorizationRequestDto callback;
        using (var session = fixture.SessionScope(fixture.First, fixture.Owner))
        {
            var mail = session.ServiceProvider.GetRequiredService<IMailService>();
            await mail.ConfigureGoogle(IntegrationFixture.Google, default);
            callback = await Begin(mail);
        }

        foreach (var (tenant, user) in new[] { (fixture.Second, fixture.Owner), (fixture.First, fixture.Other) })
        {
            using var session = fixture.SessionScope(tenant, user);
            var service = session.ServiceProvider.GetRequiredService<IMailService>();
            var error = await Assert.ThrowsAsync<ApiErrorException>(() => service.CompleteGmail(callback, default));
            Assert.Equal(403, error.ErrorCode);
        }
        using (var session = fixture.SessionScope(fixture.First, fixture.Owner))
        {
            var mail = session.ServiceProvider.GetRequiredService<IMailService>();
            Assert.True(await mail.CompleteGmail(callback, default));
            Assert.False((await mail.Status(default)).CanModify);
            var error = await Assert.ThrowsAsync<ApiErrorException>(() => mail.Trash(new(true, "m1"), default));
            Assert.Equal("gmail_modify_denied", error.Message);
            await Assert.ThrowsAsync<ApiErrorException>(() => mail.CompleteGmail(callback, default));
            Assert.Single(fixture.GoogleExchanges);
        }
    }

    private static async Task<MailStatusDto> Configure(IntegrationFixture fixture)
    {
        using var session = fixture.SessionScope(fixture.First, fixture.Owner);
        var mail = session.ServiceProvider.GetRequiredService<IMailService>();
        var ai = session.ServiceProvider.GetRequiredService<IOpenAiService>();
        await mail.ConfigureGoogle(IntegrationFixture.Google, default);
        await mail.CompleteGmail(await Begin(mail), default);
        await ai.SavePlatformKey(new(SampleKey), default);
        await ai.Configure(new("platform", "gpt-5-mini", "low"), default);
        await mail.Configure(new(IntegrationFixture.Topic, IntegrationFixture.Subscription,
            IntegrationFixture.ServiceAccount, true, "inbox", "America/Vancouver"), default);
        await mail.Watch(default);
        Assert.False((await ai.Status(default)).ChatGptAvailable);
        return await mail.Status(default);
    }

    [Fact]
    public async Task CopyChecksBothMembershipsAndReencryptsTheCurrentUsersGrantWithoutTheWatch()
    {
        using var fixture = new IntegrationFixture();
        var status = await Configure(fixture);
        Assert.True(status.Watching);

        using (var session = fixture.SessionScope(fixture.Second, fixture.Other))
        {
            var service = session.ServiceProvider.GetRequiredService<IMailService>();
            Assert.False((await service.Status(default)).Connected);
            await service.ConfigureGoogle(IntegrationFixture.Google, default);
            await Assert.ThrowsAsync<ApiErrorException>(() => service.CopyGmail(new(fixture.First), default));
        }
        using (var session = fixture.SessionScope(fixture.Second, fixture.Owner))
        {
            var mail = session.ServiceProvider.GetRequiredService<IMailService>();
            var ai = session.ServiceProvider.GetRequiredService<IOpenAiService>();
            Assert.False((await ai.Status(default)).Ready);
            Assert.True(await ai.CopyOpenAi(new(fixture.First, "platform"), default));
            var copy = await ai.Status(default);
            Assert.False(copy.Ready);
            Assert.Null(copy.Provider);
            Assert.Equal("openai_provider_required", copy.Problem);
            Assert.Null(copy.Platform.Model);
            Assert.Equal("1234", copy.Platform.KeyHint);
            Assert.DoesNotContain(SampleKey, JsonSerializer.Serialize(copy));
            Assert.Equal("google_unconfigured", (await Assert.ThrowsAsync<ApiErrorException>(
                () => mail.CopyGmail(new(fixture.First), default))).Message);
            await mail.ConfigureGoogle(IntegrationFixture.Google with { ClientId = "different.apps.googleusercontent.com" }, default);
            Assert.Equal("google_client_mismatch", (await Assert.ThrowsAsync<ApiErrorException>(
                () => mail.CopyGmail(new(fixture.First), default))).Message);
            await mail.ConfigureGoogle(IntegrationFixture.Google with { PushOrigin = "https://second.example.test" }, default);
            Assert.True(await mail.CopyGmail(new(fixture.First), default));
            Assert.False((await mail.Status(default)).Watching);
            Assert.StartsWith($"https://second.example.test/api/integrations/mail/push/{fixture.Second:D}/",
                (await mail.Status(default)).PushEndpoint!);
            var stored = await session.ServiceProvider.GetRequiredService<IntegrationsDbContext>()
                .Profiles.IgnoreQueryFilters().AsNoTracking().Select(row => row.ProtectedValue).ToArrayAsync();
            Assert.Equal(stored.Length, stored.Distinct().Count());
            Assert.DoesNotContain(stored, value => value.Contains(SampleKey) || value.Contains("fixture-refresh")
                || value.Contains(IntegrationFixture.Google.ClientSecret!));
            Assert.Equal(403, (await Assert.ThrowsAsync<ApiErrorException>(
                () => ai.CopyOpenAi(new(fixture.Inactive, "platform"), default))).ErrorCode);
            await mail.DisconnectGmail(default);
            await ai.RemovePlatformKey(default);
        }
        using (var session = fixture.SessionScope(fixture.First, fixture.Owner))
        {
            Assert.True((await session.ServiceProvider.GetRequiredService<IMailService>().Status(default)).Watching);
            Assert.True((await session.ServiceProvider.GetRequiredService<IOpenAiService>().Status(default)).Ready);
        }
        using (var session = fixture.SessionScope(fixture.Inactive, fixture.Owner))
        {
            var ai = session.ServiceProvider.GetRequiredService<IOpenAiService>();
            Assert.Equal(403, (await Assert.ThrowsAsync<ApiErrorException>(
                () => ai.CopyOpenAi(new(fixture.First, "platform"), default))).ErrorCode);
        }
    }

    [Fact]
    public async Task SignedNotificationRoutesToPrivatePlanningOnlyOnceAndFiltersMailBeforeInference()
    {
        using var fixture = new IntegrationFixture();
        var endpoint = (await Configure(fixture)).PushEndpoint!;
        var profile = Guid.Parse(endpoint.Split('/').Last());
        var body = JsonSerializer.Serialize(new { emailAddress = "owner@example.test", historyId = 105 });
        var notice = new MailPushRequestDto(new(Convert.ToBase64String(Encoding.UTF8.GetBytes(body))), IntegrationFixture.Subscription);
        var signed = fixture.Sign(endpoint);
        var offset = signed.LastIndexOf('.') + 1;
        var forged = signed[..offset] + (signed[offset] == 'A' ? "B" : "A") + signed[(offset + 1)..];
        foreach (var token in new[] { fixture.Sign(endpoint + "/other"), fixture.Sign(endpoint, "other@example.test"),
                     fixture.Sign(endpoint, verified: false), forged })
        {
            using var session = fixture.SessionScope(Guid.Empty, Guid.Empty);
            var mail = session.ServiceProvider.GetRequiredService<IMailService>();
            var error = await Assert.ThrowsAsync<ApiErrorException>(() => mail.Receive(fixture.First, profile, notice, token, default));
            Assert.Equal(403, error.ErrorCode);
        }
        Assert.Equal(0, fixture.Inferences);
        for (var i = 0; i < 2; i++)
        {
            using var session = fixture.SessionScope(Guid.Empty, Guid.Empty);
            var mail = session.ServiceProvider.GetRequiredService<IMailService>();
            Assert.True(await mail.Receive(fixture.First, profile, notice, fixture.Sign(endpoint), default));
        }
        Assert.Equal(2, fixture.Inferences);
        using (var session = fixture.SessionScope(fixture.First, fixture.Owner))
        {
            var status = await session.ServiceProvider.GetRequiredService<IMailService>().Status(default);
            Assert.Equal((3, 1, 2, 0), (status.LastChecked, status.LastSkipped, status.LastCreated, status.LastFailed));
            var db = session.ServiceProvider.GetRequiredService<PlanningDbContext>();
            var rows = await db.Records.AsNoTracking().ToArrayAsync();
            Assert.Equal(2, rows.Length);
            Assert.Contains(rows, r => r.Title == "Review task");
            Assert.Contains(rows, r => r.Title == "Review event" && r.EndUtc == r.StartUtc!.Value.AddHours(1));
            Assert.All(rows, row => Assert.Contains("https://mail.google.com/mail/", row.Description));
            Assert.Equal(2, await db.Activities.CountAsync(a => a.Source == "gmail"));
        }
        using (var session = fixture.SessionScope(fixture.First, fixture.Other))
            Assert.Empty(await session.ServiceProvider.GetRequiredService<PlanningDbContext>().Records.ToListAsync());
        using (var session = fixture.SessionScope(fixture.Second, fixture.Owner))
            Assert.Empty(await session.ServiceProvider.GetRequiredService<PlanningDbContext>().Records.ToListAsync());
    }

    [Fact]
    public async Task RevokedMembershipBlocksPushAndCopiesOfTheOldGrant()
    {
        using var fixture = new IntegrationFixture();
        var endpoint = (await Configure(fixture)).PushEndpoint!;
        fixture.RemoveMembership(fixture.First, fixture.Owner);
        var profile = Guid.Parse(endpoint.Split('/').Last());
        var body = JsonSerializer.Serialize(new { emailAddress = "owner@example.test", historyId = 105 });
        var notice = new MailPushRequestDto(new(Convert.ToBase64String(Encoding.UTF8.GetBytes(body))), IntegrationFixture.Subscription);
        using (var session = fixture.SessionScope(Guid.Empty, Guid.Empty))
        {
            var mail = session.ServiceProvider.GetRequiredService<IMailService>();
            var error = await Assert.ThrowsAsync<ApiErrorException>(() => mail.Receive(fixture.First, profile, notice, fixture.Sign(endpoint), default));
            Assert.Equal(403, error.ErrorCode);
            Assert.Equal(0, fixture.Inferences);
        }
        using (var session = fixture.SessionScope(fixture.Second, fixture.Owner))
        {
            var mail = session.ServiceProvider.GetRequiredService<IMailService>();
            var ai = session.ServiceProvider.GetRequiredService<IOpenAiService>();
            Assert.Equal(403, (await Assert.ThrowsAsync<ApiErrorException>(() => mail.CopyGmail(new(fixture.First), default))).ErrorCode);
            Assert.Equal(403, (await Assert.ThrowsAsync<ApiErrorException>(
                () => ai.CopyOpenAi(new(fixture.First, "platform"), default))).ErrorCode);
        }
    }

    [Fact]
    public async Task HistoryReplaySkipsHandledMessagesBeforeApplyingTheBatchLimit()
    {
        using var fixture = new IntegrationFixture();
        using var session = fixture.SessionScope(fixture.First, fixture.Owner);
        var gmail = session.ServiceProvider.GetRequiredService<GoogleMail>();
        var part = await gmail.History("access", 100, 2, [], default);
        Assert.Equal(["m1", "m2"], part!.Messages);
        Assert.False(part.Complete);
        Assert.Equal(100UL, part.Latest);
        var rest = await gmail.History("access", part.Latest, 2, part.Messages, default);
        Assert.Equal(["m3"], rest!.Messages);
        Assert.True(rest.Complete);
        Assert.Equal(105UL, rest.Latest);
    }

    [Fact]
    public async Task SortingOnlyUsesTaskListsOwnedByThisUserAndWorkspace()
    {
        using var fixture = new IntegrationFixture();
        MailSettingsRequestDto settings;
        using (var session = fixture.SessionScope(fixture.First, fixture.Owner))
        {
            var tasks = session.ServiceProvider.GetRequiredService<ITaskItemService>();
            var id = await tasks.CreateList("Triage", default);
            settings = new(null, null, null, true, id.ToString(), "UTC");
            var mail = session.ServiceProvider.GetRequiredService<IMailService>();
            var missing = await Assert.ThrowsAsync<ApiErrorException>(() => mail.Configure(settings, default));
            Assert.Equal("openai_provider_required", missing.Message);
            Assert.False((await mail.Status(default)).TriageEnabled);
            var ai = session.ServiceProvider.GetRequiredService<IOpenAiService>();
            await ai.SavePlatformKey(new(SampleKey), default);
            await ai.Configure(new("platform", "gpt-5-mini", "low"), default);
            Assert.True(await mail.Configure(settings, default));
        }
        foreach (var (tenant, user) in new[] { (fixture.Second, fixture.Owner), (fixture.First, fixture.Other) })
        {
            using var session = fixture.SessionScope(tenant, user);
            var mail = session.ServiceProvider.GetRequiredService<IMailService>();
            var error = await Assert.ThrowsAsync<ApiErrorException>(() => mail.Configure(settings, default));
            Assert.Equal("invalid_mail_settings", error.Message);
        }
    }

    [Fact]
    public async Task SendChecksLinkBeforeGmailAndLogsFileMetadataWithoutSecretsOrContent()
    {
        using var fixture = new IntegrationFixture();
        await Configure(fixture);
        using var session = fixture.SessionScope(fixture.First, fixture.Owner);
        var mail = session.ServiceProvider.GetRequiredService<IMailService>();
        var message = new MailSendRequestDto(["reviewer@example.test"], "Invoice", "Here is the sample.",
            Attachments: [new MailAttachmentDto("summary.txt", Text: "sample file contents")]);
        await Assert.ThrowsAsync<ApiErrorException>(() => mail.SendMessage(message with
            { ListId = "inbox", TaskId = Guid.NewGuid().ToString() }, default));
        Assert.Equal(0, fixture.Sends);
        Assert.Equal("m4", await mail.SendMessage(message, default));
        await mail.SendMessage(message with { Body = "password: fixture-credential" }, default);
        Assert.Equal(2, fixture.Sends);
        var db = session.ServiceProvider.GetRequiredService<PlanningDbContext>();
        var rows = await db.Activities.AsNoTracking().Select(a => a.Details).ToArrayAsync();
        Assert.Equal(2, rows.Length);
        Assert.Contains(rows, row => row.Contains("Here is the sample."));
        Assert.Contains(rows, row => row.Contains("[redacted]"));
        Assert.All(rows, row =>
        {
            Assert.Contains("summary.txt", row);
            Assert.Contains("reviewer@example.test", row);
            Assert.DoesNotContain("sample file contents", row);
            Assert.DoesNotContain("fixture-credential", row);
        });
    }
}
