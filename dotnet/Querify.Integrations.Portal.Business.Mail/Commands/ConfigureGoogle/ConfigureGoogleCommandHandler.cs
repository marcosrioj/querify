using MediatR;
using Querify.Integrations.Portal.Business.Mail.Google;

namespace Querify.Integrations.Portal.Business.Mail.Commands.ConfigureGoogle;

internal sealed class ConfigureGoogleCommandHandler(GoogleMailCredentials account)
    : IRequestHandler<ConfigureGoogleCommand, bool>
{
    public Task<bool> Handle(ConfigureGoogleCommand command, CancellationToken ct) =>
        Task.FromResult(account.Configure(command.Request));
}
