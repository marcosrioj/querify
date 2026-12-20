using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Commands.StartMailWatch;

internal sealed record StartMailWatchCommand : IRequest<bool>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
