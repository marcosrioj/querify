using MediatR;

namespace Querify.Integrations.Portal.Business.OpenAi.Commands.DisconnectChatGpt;

internal sealed record DisconnectChatGptCommand : IRequest<bool>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
