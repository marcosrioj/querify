using Querify.Integrations.Portal.Business.OpenAi.Abstractions;
using MediatR;

namespace Querify.Integrations.Portal.Business.OpenAi.Commands.CreateOpenAiResponse;

internal sealed record CreateOpenAiResponseCommand(OpenAiPrompt Prompt) : IRequest<string>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
