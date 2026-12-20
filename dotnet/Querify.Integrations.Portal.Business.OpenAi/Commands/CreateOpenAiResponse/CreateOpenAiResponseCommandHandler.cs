using Querify.Integrations.Portal.Business.OpenAi.Inference;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using MediatR;

namespace Querify.Integrations.Portal.Business.OpenAi.Commands.CreateOpenAiResponse;

// Send one request through the selected connection with the model saved for it.
internal sealed class CreateOpenAiResponseCommandHandler(
    OpenAiConnections connections,
    OpenAiResponses responses
) : IRequestHandler<CreateOpenAiResponseCommand, string>
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(45);

    public async Task<string> Handle(CreateOpenAiResponseCommand command, CancellationToken ct)
    {
        var provider = connections.Provider() ?? throw new ApiErrorException("openai_provider_required", 422);
        var (model, effort) = connections.Saved(provider);
        if (model == null)
        {
            throw new ApiErrorException("openai_model_required", 422);
        }
        var connection = await connections.Open(provider, ct);
        return await responses.Create(connection, model, effort, command.Prompt, Deadline, ct);
    }
}
