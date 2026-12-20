using MediatR;

namespace Querify.Integrations.Portal.Business.OpenAi.Commands.AuthorizeChatGpt;

internal sealed record AuthorizeChatGptCommand : IRequest<string>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
