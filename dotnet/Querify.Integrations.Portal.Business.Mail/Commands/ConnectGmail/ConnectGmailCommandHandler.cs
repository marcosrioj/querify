using MediatR;
using Querify.Integrations.Portal.Business.Mail.Google;

namespace Querify.Integrations.Portal.Business.Mail.Commands.ConnectGmail;

internal sealed class ConnectGmailCommandHandler(GoogleMailCredentials account)
    : IRequestHandler<ConnectGmailCommand, string>
{
    public Task<string> Handle(ConnectGmailCommand command, CancellationToken ct) =>
        Task.FromResult(account.Begin());
}
