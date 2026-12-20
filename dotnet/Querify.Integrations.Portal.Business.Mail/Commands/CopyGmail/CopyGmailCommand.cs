using MediatR;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;
using Querify.Models.Integrations.Dtos.Connection;

namespace Querify.Integrations.Portal.Business.Mail.Commands.CopyGmail;

internal sealed record CopyGmailCommand(CopyRequestDto Request) : IRequest<bool>, IIntegrationRequest;
