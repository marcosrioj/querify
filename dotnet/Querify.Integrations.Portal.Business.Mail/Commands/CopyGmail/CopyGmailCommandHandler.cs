using MediatR;
using Querify.Integrations.Portal.Business.Mail.Google;

namespace Querify.Integrations.Portal.Business.Mail.Commands.CopyGmail;

internal sealed class CopyGmailCommandHandler(GoogleMailCredentials account)
    : IRequestHandler<CopyGmailCommand, bool>
{
    public Task<bool> Handle(CopyGmailCommand command, CancellationToken ct) =>
        account.Copy(command.Request.SourceTenantId, ct);
}
