using MediatR;
using Querify.Integrations.Portal.Business.OpenAi.ChatGpt;
using Querify.Integrations.Portal.Business.OpenAi.Inference;
using Querify.Integrations.Portal.Business.OpenAi.Platform;
using Querify.Models.Integrations.Constants;

namespace Querify.Integrations.Portal.Business.OpenAi.Commands.CopyOpenAi;

internal sealed class CopyOpenAiCommandHandler(ChatGptAccount chatgpt, PlatformAccount platform)
    : IRequestHandler<CopyOpenAiCommand, bool>
{
    public async Task<bool> Handle(CopyOpenAiCommand command, CancellationToken ct)
    {
        var request = command.Request;
        if (OpenAiConnections.Checked(request.Provider) == OpenAiProviders.ChatGpt)
            await chatgpt.Copy(request.SourceTenantId, ct);
        else
            await platform.Copy(request.SourceTenantId, ct);
        return true;
    }
}
