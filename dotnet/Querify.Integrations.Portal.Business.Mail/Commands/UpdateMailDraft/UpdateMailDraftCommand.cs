using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Commands.UpdateMailDraft;

internal sealed record UpdateMailDraftCommand(string Id, MailDraftUpdateRequestDto Request) : IRequest<bool>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
