using Querify.Integrations.Portal.Business.OpenAi.Platform;
using MediatR;

namespace Querify.Integrations.Portal.Business.OpenAi.Commands.RemovePlatformKey;

// Removes the local copy only. Revoke the key in the OpenAI Platform dashboard as well.
internal sealed class RemovePlatformKeyCommandHandler(PlatformAccount platform)
    : IRequestHandler<RemovePlatformKeyCommand, bool>
{
    public Task<bool> Handle(RemovePlatformKeyCommand command, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(platform.Remove());
    }
}
