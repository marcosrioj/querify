using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Integrations.Portal.Business.Mail.BusinessRules;
using Querify.Integrations.Portal.Business.Mail.Compose;
using Querify.Integrations.Portal.Business.Mail.Google;
using Querify.Integrations.Portal.Business.Mail.Projections;
using Querify.Models.Integrations.Constants;
using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Queries.GetMailAttachment;

// Gmail changes attachment IDs between reads, so the stable part ID selects the file in a fresh read.
// File content is returned to the caller only. Querify never stores it.
internal sealed class GetMailAttachmentQueryHandler(GoogleMail gmail, IGoogleMailCredentials credentials)
    : IRequestHandler<GetMailAttachmentQuery, MailAttachmentContentDto>
{
    public async Task<MailAttachmentContentDto> Handle(GetMailAttachmentQuery query, CancellationToken ct)
    {
        var id = MailboxRules.MessageId(query.MessageId);
        var partId = MailboxRules.Part(query.PartId);
        var access = await credentials.Require(ct);
        var message = await gmail.Get(access.Token, id, ct);
        var part = MailProjection
            .AttachmentParts(message.Payload)
            .FirstOrDefault(part => part.PartId == partId)
            ?? throw new ApiErrorException("gmail_missing", 404);
        if (part.Body!.Size > MailLimits.MaxAttachmentBytes)
        {
            throw MailRules.TooLarge();
        }
        var data = await MailProjection.Content(gmail, access.Token, id, part, ct);
        if (data.Length > MailLimits.MaxAttachmentBytes)
        {
            throw MailRules.TooLarge();
        }
        var type = MailProjection.ContentType(part);
        var (text, base64) = MailProjection.Encode(type, data);
        return new MailAttachmentContentDto(
            id,
            partId,
            MailCompose.Line(part.Filename) ?? "attachment",
            type,
            data.Length,
            text,
            base64
        );
    }
}
