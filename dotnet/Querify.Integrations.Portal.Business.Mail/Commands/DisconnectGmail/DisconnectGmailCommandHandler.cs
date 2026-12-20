using MediatR;
using Querify.Integrations.Portal.Business.Mail.Google;

namespace Querify.Integrations.Portal.Business.Mail.Commands.DisconnectGmail;

internal sealed class DisconnectGmailCommandHandler(GoogleMailCredentials account)
    : IRequestHandler<DisconnectGmailCommand, bool>
{
    public Task<bool> Handle(DisconnectGmailCommand command, CancellationToken ct) =>
        Task.FromResult(account.Disconnect(command.RemoveGoogle));
}
