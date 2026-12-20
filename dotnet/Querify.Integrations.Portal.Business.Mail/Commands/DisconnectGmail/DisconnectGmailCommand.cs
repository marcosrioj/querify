using MediatR;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;

namespace Querify.Integrations.Portal.Business.Mail.Commands.DisconnectGmail;

internal sealed record DisconnectGmailCommand(bool RemoveGoogle = false) : IRequest<bool>, IIntegrationRequest;
