using MediatR;

namespace Querify.Integrations.Portal.Business.OpenAi.Commands.RemovePlatformKey;

internal sealed record RemovePlatformKeyCommand : IRequest<bool>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
