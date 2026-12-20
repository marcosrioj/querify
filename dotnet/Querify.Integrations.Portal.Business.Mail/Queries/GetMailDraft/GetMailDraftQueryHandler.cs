using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Integrations.Portal.Business.Mail.BusinessRules;
using Querify.Integrations.Portal.Business.Mail.Google;
using Querify.Integrations.Portal.Business.Mail.Projections;
using Querify.Models.Integrations.Constants;
using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Queries.GetMailDraft;

internal sealed class GetMailDraftQueryHandler(GoogleMail gmail, IGoogleMailCredentials credentials)
    : IRequestHandler<GetMailDraftQuery, MailDraftDto>
{
    public async Task<MailDraftDto> Handle(GetMailDraftQuery query, CancellationToken ct)
    {
        var id = MailboxRules.DraftId(query.Id);
        var access = await credentials.Require(ct);
        var draft = await gmail.GetDraft(access.Token, id, full: true, ct);
        return new MailDraftDto(draft.Id, MailProjection.Message(draft.Message!, MailLimits.MaxMessageText));
    }
}
