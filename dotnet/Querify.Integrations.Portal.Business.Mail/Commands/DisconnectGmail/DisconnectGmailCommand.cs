using MediatR;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;

namespace Querify.Integrations.Portal.Business.Mail.Commands.DisconnectGmail;

internal sealed record DisconnectGmailCommand() : IRequest<bool>, IIntegrationRequest;
