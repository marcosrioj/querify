using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;
using System.Text;
using System.Text.Json;
using Querify.Integrations.Portal.Business.OpenAi.Abstractions;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Integrations.Portal.Business.Mail.Google;
using Querify.Integrations.Portal.Business.Mail.Sync;
using Querify.Models.Integrations.Constants;
using MediatR;
using Microsoft.IdentityModel.Tokens;

namespace Querify.Integrations.Portal.Business.Mail.Commands.ReceiveMail;

// Process a verified Pub/Sub notification synchronously. A 503 asks Pub/Sub to deliver it again,
// which continues a window that did not finish. Messages are marked before any provider call.
// The budget leaves room for one OpenAI call inside the tunnel's response timeout.
internal sealed class ReceiveMailCommandHandler(
    PushToken token,
    MailStore store,
    MailPushIdentity identity,
    IntegrationVault vault,
    GoogleMail gmail,
    IGoogleMailCredentials credentials,
    IOpenAiService openai,
    MailTriage triage,
    TimeProvider clock
) : IRequestHandler<ReceiveMailCommand, bool>
{
    internal static readonly TimeSpan Budget = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Renewal = TimeSpan.FromDays(3);
    private const int MaxMessages = 200;

    private sealed record Notification(string EmailAddress, ulong HistoryId);

    public async Task<bool> Handle(ReceiveMailCommand command, CancellationToken ct)
    {
        var (user, settings) = await vault.Subscription<MailState>(
            command.TenantId, command.Id, MailStore.Key, ct);
        if (MailStore.Endpoint(settings.PushOrigin, command.TenantId, command.Id) is not { } audience ||
            settings.ConfiguredEndpoint != audience || settings.ServiceAccount == null ||
            settings.Subscription == null || command.Request.Subscription != settings.Subscription)
            throw new ApiErrorException("invalid_origin", 403);

        await token.Verify(command.Authorization, audience, settings.ServiceAccount, ct);
        if (Read(command.Request.Message.Data) is not { } notice)
            return true;

        using var session = await identity.Begin(command.TenantId, user, ct);
        await vault.Open(ct);
        var current = store.Read();
        if (vault.Id(MailStore.Key) != command.Id || store.Push(current) != audience ||
            current.ConfiguredEndpoint != audience || current.Subscription != settings.Subscription ||
            current.ServiceAccount != settings.ServiceAccount)
            throw new ApiErrorException("invalid_origin", 403);
        if (!notice.EmailAddress.Equals(credentials.Account(), StringComparison.OrdinalIgnoreCase))
            return true;

        // Gmail can deliver its initial notification before users.watch returns the cursor.
        if (current.StartingUntilUtc > clock.GetUtcNow())
            throw new ApiErrorException("mail_sync_pending", 503);

        if (current.HistoryId is not { } cursor ||
            !notice.EmailAddress.Equals(current.WatchEmail, StringComparison.OrdinalIgnoreCase))
            return true;
        try
        {
            store.Update(state => state with { LastPushUtc = clock.GetUtcNow() });
            var complete = notice.HistoryId <= cursor || await Sync(notice, cursor, ct);
            await vault.Commit(ct);
            return complete ? true : throw new ApiErrorException("mail_sync_pending", 503);
        }
        catch (ApiErrorException error) when (error.ErrorCode == 409)
        {
            throw new ApiErrorException("mail_sync_busy", 503);
        }
    }

    private async Task<bool> Sync(Notification notice, ulong cursor, CancellationToken ct)
    {
        var state = store.Read();
        var access = await credentials.GetAccess(ct);
        if (access == null || !access.Email.Equals(state.WatchEmail, StringComparison.OrdinalIgnoreCase))
        {
            store.Update(current =>
                current with
                {
                    LastSyncUtc = clock.GetUtcNow(),
                    LastError = "gmail_disconnected",
                }
            );
            return true;
        }

        if (!state.TriageEnabled)
        {
            // The authenticated profile gives us the latest cursor in one call, even after a
            // long pause. There is no need to page through disabled mail or consult OpenAI.
            var latest = await gmail.Latest(access.Token, ct);
            await Renew(state, access, ct);
            store.Update(current => current with { HistoryId = Math.Max(cursor, latest) });
            return true;
        }
        var changes = await gmail.History(access.Token, cursor, MaxMessages, state.Handled, ct);
        if (changes == null)
        {
            // Gmail keeps a limited history. Resume from now and report the gap.
            var latest = await gmail.Latest(access.Token, ct);
            store.Update(current =>
                current with
                {
                    HistoryId = latest,
                    LastSyncUtc = clock.GetUtcNow(),
                    LastError = "history_expired",
                }
            );
            return true;
        }

        var started = clock.GetUtcNow();
        var (model, problem) = changes.Messages.Length > 0 ? await Model(ct) : (null, null);
        int checkedCount = 0,
            skipped = 0,
            ignored = 0,
            created = 0,
            failed = 0;
        string? error = null;
        var reviewedBatch = true;
        foreach (var id in changes.Messages)
        {
            if (clock.GetUtcNow() - started > Budget)
            {
                reviewedBatch = false;
                break;
            }
            // Record the message first. An interrupted creation is never repeated automatically.
            state = store.Update(current => current.Remember(id));
            await vault.Commit(ct);
            checkedCount++;
            try
            {
                var result = await triage.Handle(
                    access,
                    id,
                    state,
                    model ?? throw new ApiErrorException(problem ?? "openai_model_required", 422),
                    ct
                );
                switch (result)
                {
                    case TriageResult.Created:
                        created++;
                        break;
                    case TriageResult.Ignored:
                        ignored++;
                        break;
                    case TriageResult.Skipped:
                        skipped++;
                        break;
                }
            }
            catch (Exception failure) when (!ct.IsCancellationRequested)
            {
                // The message is already recorded, so every failure is counted instead of being lost.
                failed++;
                error = failure is ApiErrorException known && known.Message.Length <= 80 &&
                    known.Message.All(c => char.IsAsciiLetterOrDigit(c) || c == '_') ? known.Message : "mail_triage_failed";
                var code = error;
                state = store.Update(current => current.Fail(id, clock.GetUtcNow(), code));
            }
        }

        await Renew(state, access, ct);
        store.Update(current =>
        {
            var next = current with
            {
                HistoryId = reviewedBatch ? Math.Max(changes.Latest, current.HistoryId ?? 0) : current.HistoryId,
            };
            // Gmail also notifies for read and label changes. Keep the last review until new mail is reviewed.
            return checkedCount == 0
                ? next
                : next with
                {
                    LastSyncUtc = clock.GetUtcNow(),
                    LastChecked = checkedCount,
                    LastSkipped = skipped,
                    LastIgnored = ignored,
                    LastCreated = created,
                    LastFailed = failed,
                    LastError = error,
                };
        });
        return reviewedBatch && changes.Complete;
    }

    // Describe the selected connection for activity details, or name what keeps it from answering.
    private async Task<(string? Model, string? Problem)> Model(CancellationToken ct)
    {
        var status = await openai.Status(ct);
        if (!status.Ready || status.Provider == null)
            return (null, status.Problem);
        var (model, effort, through) =
            status.Provider == OpenAiProviders.Platform
                ? (status.Platform.Model, status.Platform.Effort, "the OpenAI Platform")
                : (status.ChatGpt.Model, status.ChatGpt.Effort, "the ChatGPT plan");
        return model != null
            ? (effort == null ? $"{model} through {through}" : $"{model} ({effort}) through {through}", null)
            : (null, status.Problem);
    }

    private async Task Renew(MailState state, GoogleMailAccess access, CancellationToken ct)
    {
        if (state.Topic == null || state.WatchExpiresUtc - clock.GetUtcNow() > Renewal)
        {
            return;
        }
        try
        {
            var (_, expires) = await gmail.StartWatch(access.Token, state.Topic, ct);
            store.Update(current => current with { WatchExpiresUtc = expires });
        }
        catch (ApiErrorException failure)
        {
            store.Update(current => current with { LastError = failure.Message });
        }
    }

    private static Notification? Read(string data)
    {
        try
        {
            if (data.Length > 4096)
            {
                return null;
            }
            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(data);
            }
            catch (FormatException)
            {
                bytes = Base64UrlEncoder.DecodeBytes(data);
            }
            using var document = JsonDocument.Parse(Encoding.UTF8.GetString(bytes));
            var root = document.RootElement;
            var email = root.GetProperty("emailAddress").GetString();
            var history = root.GetProperty("historyId");
            var value =
                history.ValueKind == JsonValueKind.Number
                    ? history.GetUInt64()
                    : ulong.Parse(
                        history.GetString() ?? "",
                        System.Globalization.CultureInfo.InvariantCulture
                    );
            return email is { Length: > 3 and <= 320 } ? new Notification(email, value) : null;
        }
        catch (Exception error)
            when (error
                    is FormatException
                        or JsonException
                        or KeyNotFoundException
                        or InvalidOperationException
                        or OverflowException
                        or ArgumentException
            )
        {
            return null;
        }
    }
}
