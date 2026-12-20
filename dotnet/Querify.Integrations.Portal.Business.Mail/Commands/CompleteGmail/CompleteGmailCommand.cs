using MediatR;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;
using Querify.Models.Integrations.Dtos.Connection;

namespace Querify.Integrations.Portal.Business.Mail.Commands.CompleteGmail;

internal sealed record CompleteGmailCommand(AuthorizationRequestDto Request) : IRequest<bool>, IIntegrationRequest;
