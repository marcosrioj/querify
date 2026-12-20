using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Commands.ForwardMail;

internal sealed record ForwardMailCommand(MailForwardRequestDto Request) : IRequest<string>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
