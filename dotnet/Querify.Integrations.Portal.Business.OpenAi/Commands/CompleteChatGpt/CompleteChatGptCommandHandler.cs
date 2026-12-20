using MediatR;
using Querify.Integrations.Portal.Business.OpenAi.ChatGpt;

namespace Querify.Integrations.Portal.Business.OpenAi.Commands.CompleteChatGpt;

internal sealed class CompleteChatGptCommandHandler(ChatGptAccount account)
    : IRequestHandler<CompleteChatGptCommand, bool>
{
    public Task<bool> Handle(CompleteChatGptCommand command, CancellationToken ct) =>
        account.Complete(command.Request, ct);
}
