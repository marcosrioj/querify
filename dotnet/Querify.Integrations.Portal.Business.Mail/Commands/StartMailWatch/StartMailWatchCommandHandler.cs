using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Integrations.Portal.Business.Mail.Google;
using Querify.Integrations.Portal.Business.Mail.Sync;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Commands.StartMailWatch;

// Start or renew Gmail notifications. Renewal keeps the current cursor so no message is skipped.
internal sealed class StartMailWatchCommandHandler(
    GoogleMail gmail,
    IGoogleMailCredentials credentials,
    IntegrationVault vault,
    TimeProvider clock,
    MailStore store
) : IRequestHandler<StartMailWatchCommand, bool>
{
    public async Task<bool> Handle(StartMailWatchCommand command, CancellationToken ct)
    {
        var settings = store.Read();
        if (
            store.Push(settings) is not { } endpoint
            || settings.ConfiguredEndpoint != endpoint
            || settings.Topic == null
            || settings.Subscription == null
            || settings.ServiceAccount == null
        )
        {
            throw new ApiErrorException("mail_push_unconfigured", 422);
        }
        var access = await credentials.GetAccess(ct) ?? throw new ApiErrorException("gmail_disconnected", 422);
        var requested = clock.GetUtcNow();
        if (settings.StartingUntilUtc > requested)
            throw new ApiErrorException("mail_sync_busy", 409);
        // Publish a bounded pending state before Gmail can deliver the first notification.
        store.Update(state => state with { StartingUntilUtc = requested.AddMinutes(1) });
        await vault.Commit(ct);
        ulong history;
        DateTimeOffset expires;
        try
        {
            (history, expires) = await gmail.StartWatch(access.Token, settings.Topic, ct);
        }
        catch
        {
            store.Update(state => state with { StartingUntilUtc = null });
            await vault.Commit(ct);
            throw;
        }
        store.Update(state =>
            state with
            {
                StartingUntilUtc = null,
                VerificationRequestedUtc = requested,
                WatchEmail = access.Email,
                HistoryId =
                    state.HistoryId != null
                    && string.Equals(state.WatchEmail, access.Email, StringComparison.OrdinalIgnoreCase)
                        ? state.HistoryId
                        : history,
                WatchExpiresUtc = expires,
                LastError = null,
            }
        );
        return true;
    }
}
