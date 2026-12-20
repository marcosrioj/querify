using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Commands.DeleteMailDraft;

internal sealed record DeleteMailDraftCommand(MailDraftActionRequestDto Request) : IRequest<bool>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
