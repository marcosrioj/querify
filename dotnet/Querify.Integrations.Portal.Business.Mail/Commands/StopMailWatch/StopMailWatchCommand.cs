using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Commands.StopMailWatch;

internal sealed record StopMailWatchCommand : IRequest<bool>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
