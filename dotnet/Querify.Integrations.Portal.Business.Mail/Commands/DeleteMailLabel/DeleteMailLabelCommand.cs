using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Commands.DeleteMailLabel;

internal sealed record DeleteMailLabelCommand(string Id) : IRequest<bool>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
