using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Commands.ReplyMail;

internal sealed record ReplyMailCommand(MailReplyRequestDto Request) : IRequest<string>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
