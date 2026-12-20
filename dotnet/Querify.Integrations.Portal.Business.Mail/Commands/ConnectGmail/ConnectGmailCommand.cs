using MediatR;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;

namespace Querify.Integrations.Portal.Business.Mail.Commands.ConnectGmail;

internal sealed record ConnectGmailCommand() : IRequest<string>, IIntegrationRequest;
