using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Integrations.Portal.Business.Mail.BusinessRules;
using Querify.Integrations.Portal.Business.Mail.Google;
using Querify.Integrations.Portal.Business.Mail.Projections;
using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Queries.SearchMail;

// One list call, then the headers of each message on the page. Bodies stay at Gmail.
internal sealed class SearchMailQueryHandler(GoogleMail gmail, IGoogleMailCredentials credentials)
    : IRequestHandler<SearchMailQuery, MailSearchPageDto>
{
    public async Task<MailSearchPageDto> Handle(SearchMailQuery query, CancellationToken ct)
    {
        var search = MailboxRules.Validate(query.Request);
        var access = await credentials.Require(ct);
        var page = await gmail.List(
            access.Token,
            search.Query,
            search.Labels,
            search.SpamTrash,
            search.Page,
            search.Limit,
            ct
        );
        var ids = (page.Messages ?? [])
            .Select(message => message.Id)
            .Where(GoogleMail.ValidId)
            .Distinct(StringComparer.Ordinal)
            .Take(search.Limit)
            .ToArray();
        var messages = await gmail.MetadataMany(access.Token, ids!, ct);
        return new MailSearchPageDto(
            messages.Select(MailProjection.Summary).ToArray(),
            string.IsNullOrEmpty(page.NextPageToken) ? null : page.NextPageToken,
            (int)Math.Clamp(page.ResultSizeEstimate ?? 0, 0, int.MaxValue)
        );
    }
}
