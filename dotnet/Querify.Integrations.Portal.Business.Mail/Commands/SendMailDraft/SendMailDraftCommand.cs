using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Commands.SendMailDraft;

internal sealed record SendMailDraftCommand(MailDraftActionRequestDto Request) : IRequest<string>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
