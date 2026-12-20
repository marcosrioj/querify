using Querify.Integrations.Portal.Business.Mail.Google;
using Querify.Integrations.Portal.Business.Mail.Sync;
using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Queries.GetMailStatus;

internal sealed class GetMailStatusQueryHandler(
    GoogleMailCredentials credentials,
    MailStore store,
    TimeProvider clock
) : IRequestHandler<GetMailStatusQuery, MailStatusDto>
{
    public Task<MailStatusDto> Handle(GetMailStatusQuery query, CancellationToken ct)
    {
        var account = credentials.Account();
        var state = store.Read();
        var clientId = credentials.ClientId;
        var endpoint = clientId == null ? null : store.Push(state);
        var changed = state.Subscription != null && (endpoint == null || state.ConfiguredEndpoint != endpoint);
        var watching =
            state.WatchEmail != null
            && state.HistoryId != null
            && state.WatchExpiresUtc > clock.GetUtcNow()
            && string.Equals(state.WatchEmail, account, StringComparison.OrdinalIgnoreCase);
        return Task.FromResult(
            new MailStatusDto(
                account != null,
                account,
                account != null && endpoint != null && !changed
                    && state.Topic != null
                    && state.Subscription != null
                    && state.ServiceAccount != null,
                endpoint,
                state.Topic,
                state.Subscription,
                state.ServiceAccount,
                watching,
                state.WatchExpiresUtc,
                state.TriageEnabled,
                state.TaskListId,
                state.Zone,
                state.LastSyncUtc,
                state.LastChecked,
                state.LastSkipped,
                state.LastIgnored,
                state.LastCreated,
                state.LastFailed,
                state.LastError,
                state
                    .Failures.Select(failure => new MailFailureDto(
                        failure.MessageId,
                        failure.FailedUtc,
                        failure.Code
                    ))
                    .ToArray(),
                account != null && credentials.CanModify(),
                changed,
                changed ? null : state.LastPushUtc,
                changed ? null : state.VerificationRequestedUtc,
                clientId ?? credentials.GrantClientId,
                clientId != null,
                state.PushOrigin,
                credentials.RedirectUri
            )
        );
    }
}
