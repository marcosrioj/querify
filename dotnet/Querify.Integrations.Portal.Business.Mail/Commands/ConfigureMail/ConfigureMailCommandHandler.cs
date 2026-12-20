using Querify.Integrations.Portal.Business.OpenAi.Abstractions;
using Querify.Integrations.Portal.Business.Mail.BusinessRules;
using Querify.Integrations.Portal.Business.Mail.Sync;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Planning.Portal.Business.TaskItem.Abstractions;
using MediatR;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;
using Querify.Integrations.Portal.Business.Mail.Abstractions;

namespace Querify.Integrations.Portal.Business.Mail.Commands.ConfigureMail;

internal sealed class ConfigureMailCommandHandler(
    MailStore store,
    ITaskItemService tasks,
    IGoogleMailCredentials credentials,
    IOpenAiService openai,
    IntegrationVault vault,
    TimeProvider clock)
    : IRequestHandler<ConfigureMailCommand, bool>
{
    public async Task<bool> Handle(ConfigureMailCommand command, CancellationToken ct)
    {
        var request = command.Request;
        MailRules.Validate(request);
        ct.ThrowIfCancellationRequested();
        if (request.TaskListId is { } id and not "inbox")
        {
            var page = await tasks.GetAll(new() { PageSize = 1, ListId = id }, ct);
            if (!page.Lists.Any(list => string.Equals(list.Id, id, StringComparison.OrdinalIgnoreCase)))
                throw new ApiErrorException("invalid_mail_settings", 422);
        }
        var account = credentials.Account();
        if (request.Topic != null && account == null)
            throw new ApiErrorException("gmail_disconnected", 422);

        var previous = store.Read();
        var endpoint = request.Topic != null ? store.Push(previous) : null;
        if (request.Topic != null && endpoint == null)
            throw new ApiErrorException("mail_push_unconfigured", 422);
        if (previous.StartingUntilUtc > clock.GetUtcNow())
            throw new ApiErrorException("mail_sync_busy", 409);
        if (request.TriageEnabled && !previous.TriageEnabled)
        {
            var ai = await openai.Status(ct);
            if (!ai.Ready)
                throw new ApiErrorException(ai.Problem ?? "openai_provider_required", 422);
        }
        var serviceAccount = request.ServiceAccount?.ToLowerInvariant();
        var unchanged = previous.ConfiguredEndpoint == endpoint && previous.Subscription == request.Subscription &&
            previous.Topic == request.Topic && previous.ServiceAccount == serviceAccount;
        var sameTopic = previous.Topic == request.Topic;
        var next = previous with
        {
            ConfiguredEndpoint = endpoint,
            LastPushUtc = unchanged ? previous.LastPushUtc : null,
            VerificationRequestedUtc = unchanged ? previous.VerificationRequestedUtc : null,
            StartingUntilUtc = null,
            WatchExpiresUtc = sameTopic ? previous.WatchExpiresUtc : null,
            WatchEmail = sameTopic ? previous.WatchEmail : null,
            HistoryId = sameTopic ? previous.HistoryId : null,
            Topic = request.Topic,
            Subscription = request.Subscription,
            ServiceAccount = serviceAccount,
            TriageEnabled = request.TriageEnabled,
            TaskListId = request.TaskListId,
            Zone = request.Zone,
        };
        await vault.SavePushRoute(MailStore.Key, next, account, request.Topic, request.Subscription, ct);
        return true;
    }
}
