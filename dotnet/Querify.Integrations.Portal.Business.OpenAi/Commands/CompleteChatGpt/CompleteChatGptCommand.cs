using MediatR;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;
using Querify.Models.Integrations.Dtos.Connection;

namespace Querify.Integrations.Portal.Business.OpenAi.Commands.CompleteChatGpt;

internal sealed record CompleteChatGptCommand(AuthorizationRequestDto Request) : IRequest<bool>, IIntegrationRequest;
