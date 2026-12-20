using Querify.Integrations.Portal.Business.OpenAi.ChatGpt;
using MediatR;

namespace Querify.Integrations.Portal.Business.OpenAi.Commands.DisconnectChatGpt;

// Returns false when local access was removed but OpenAI did not confirm revocation.
internal sealed class DisconnectChatGptCommandHandler(ChatGptAccount account)
    : IRequestHandler<DisconnectChatGptCommand, bool>
{
    public Task<bool> Handle(DisconnectChatGptCommand command, CancellationToken ct) =>
        account.Disconnect(ct);
}
