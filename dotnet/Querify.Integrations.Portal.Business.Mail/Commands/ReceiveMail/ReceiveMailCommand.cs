using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Commands.ReceiveMail;

internal sealed record ReceiveMailCommand(Guid TenantId, Guid Id, MailPushRequestDto Request, string? Authorization) : IRequest<bool>;
