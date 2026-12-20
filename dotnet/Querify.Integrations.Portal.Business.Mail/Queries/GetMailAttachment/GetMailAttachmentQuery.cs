using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Queries.GetMailAttachment;

internal sealed record GetMailAttachmentQuery(string MessageId, string PartId)
    : IRequest<MailAttachmentContentDto>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
