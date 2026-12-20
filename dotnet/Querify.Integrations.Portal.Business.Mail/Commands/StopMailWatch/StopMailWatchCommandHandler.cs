using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;
using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Integrations.Portal.Business.Mail.Google;
using Querify.Integrations.Portal.Business.Mail.Sync;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Commands.StopMailWatch;

// Stop at Gmail when possible. The local cursor is cleared either way, so later pushes are ignored.
internal sealed class StopMailWatchCommandHandler(
    GoogleMail gmail,
    IGoogleMailCredentials credentials,
    IntegrationVault vault,
    MailStore store
) : IRequestHandler<StopMailWatchCommand, bool>
{
    public async Task<bool> Handle(StopMailWatchCommand command, CancellationToken ct)
    {
        if (store.Read().HistoryId == null) return true;
        if (!await vault.SharesMailbox(MailStore.Key, ct) &&
            await credentials.GetAccess(ct) is { } access)
        {
            await gmail.StopWatch(access.Token, ct);
        }
        store.Update(state =>
            state with
            {
                WatchEmail = null,
                HistoryId = null,
                WatchExpiresUtc = null,
                LastPushUtc = null,
                VerificationRequestedUtc = null,
                StartingUntilUtc = null,
                Handled = [],
            }
        );
        return true;
    }
}
