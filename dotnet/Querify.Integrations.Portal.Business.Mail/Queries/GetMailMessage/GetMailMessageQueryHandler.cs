using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Integrations.Portal.Business.Mail.BusinessRules;
using Querify.Integrations.Portal.Business.Mail.Google;
using Querify.Integrations.Portal.Business.Mail.Projections;
using Querify.Models.Integrations.Constants;
using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Queries.GetMailMessage;

internal sealed class GetMailMessageQueryHandler(GoogleMail gmail, IGoogleMailCredentials credentials)
    : IRequestHandler<GetMailMessageQuery, MailMessageDto>
{
    public async Task<MailMessageDto> Handle(GetMailMessageQuery query, CancellationToken ct)
    {
        var id = MailboxRules.MessageId(query.Id);
        var access = await credentials.Require(ct);
        var message = await gmail.Get(access.Token, id, ct);
        return MailProjection.Message(message, MailLimits.MaxMessageText);
    }
}
