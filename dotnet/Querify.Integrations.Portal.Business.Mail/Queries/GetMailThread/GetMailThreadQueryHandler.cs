using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Integrations.Portal.Business.Mail.BusinessRules;
using Querify.Integrations.Portal.Business.Mail.Google;
using Querify.Integrations.Portal.Business.Mail.Projections;
using Querify.Models.Integrations.Constants;
using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Queries.GetMailThread;

// Gmail returns a conversation oldest first. Keep the newest messages and list the IDs of earlier ones.
internal sealed class GetMailThreadQueryHandler(GoogleMail gmail, IGoogleMailCredentials credentials)
    : IRequestHandler<GetMailThreadQuery, MailThreadDto>
{
    public async Task<MailThreadDto> Handle(GetMailThreadQuery query, CancellationToken ct)
    {
        var id = MailboxRules.ThreadId(query.Id);
        var access = await credentials.Require(ct);
        var thread = await gmail.GetThread(access.Token, id, full: true, ct);
        var messages = thread.Messages ?? [];
        var earlier = messages.Length - MailLimits.MaxThreadMessages;
        return new MailThreadDto(
            thread.Id,
            messages.Length,
            messages
                .Skip(Math.Max(0, earlier))
                .Select(message => MailProjection.Message(message, MailLimits.MaxThreadMessageText))
                .ToArray(),
            messages.Take(Math.Max(0, earlier)).Select(message => message.Id).ToArray()
        );
    }
}
