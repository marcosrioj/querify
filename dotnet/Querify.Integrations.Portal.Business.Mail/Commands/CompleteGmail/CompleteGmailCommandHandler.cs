using MediatR;
using Querify.Integrations.Portal.Business.Mail.Google;

namespace Querify.Integrations.Portal.Business.Mail.Commands.CompleteGmail;

internal sealed class CompleteGmailCommandHandler(GoogleMailCredentials account)
    : IRequestHandler<CompleteGmailCommand, bool>
{
    public Task<bool> Handle(CompleteGmailCommand command, CancellationToken ct) =>
        account.Complete(command.Request, ct);
}
