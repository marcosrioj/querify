using Querify.Integrations.Portal.Business.OpenAi.Inference;
using Querify.Integrations.Portal.Business.OpenAi.Platform;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Integrations.Constants;
using MediatR;

namespace Querify.Integrations.Portal.Business.OpenAi.Commands.SavePlatformKey;

// Save a key only after OpenAI accepts it for the model list. The previous model choice is kept.
internal sealed class SavePlatformKeyCommandHandler(
    PlatformAccount platform,
    OpenAiCatalog catalog
) : IRequestHandler<SavePlatformKeyCommand, bool>
{
    public async Task<bool> Handle(SavePlatformKeyCommand command, CancellationToken ct)
    {
        var key = command.Request.Key?.Trim();
        if (!PlatformAccount.Valid(key))
        {
            throw new ApiErrorException("openai_key_invalid", 422);
        }
        await catalog.List(new OpenAiConnection(OpenAiProviders.Platform, key), ct);
        ct.ThrowIfCancellationRequested();
        platform.SaveKey(key);
        return true;
    }
}
