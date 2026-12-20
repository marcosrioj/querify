using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Integrations.Portal.Business.Mail.Abstractions;
using Querify.Integrations.Portal.Business.Mail.BusinessRules;
using Querify.Integrations.Portal.Business.Mail.Google;
using Querify.Integrations.Portal.Business.Mail.Projections;
using Querify.Models.Integrations.Dtos.Mail;
using MediatR;

namespace Querify.Integrations.Portal.Business.Mail.Queries.ListMailDrafts;

// One list call, then the headers of each draft on the page. A draft deleted in between is skipped.
internal sealed class ListMailDraftsQueryHandler(GoogleMail gmail, IGoogleMailCredentials credentials)
    : IRequestHandler<ListMailDraftsQuery, MailDraftPageDto>
{
    public async Task<MailDraftPageDto> Handle(ListMailDraftsQuery query, CancellationToken ct)
    {
        var search = MailboxRules.Validate(query.Request);
        var access = await credentials.Require(ct);
        var page = await gmail.Drafts(access.Token, search.Query, search.Page, search.Limit, ct);
        var ids = (page.Drafts ?? [])
            .Select(draft => draft.Id)
            .Where(GoogleMail.ValidDraftId)
            .Distinct(StringComparer.Ordinal)
            .Take(search.Limit)
            .ToArray();
        var drafts = new MailDraftSummaryDto?[ids.Length];
        await Parallel.ForEachAsync(
            Enumerable.Range(0, ids.Length),
            new ParallelOptions { MaxDegreeOfParallelism = 5, CancellationToken = ct },
            async (index, token) =>
            {
                try
                {
                    var draft = await gmail.GetDraft(access.Token, ids[index]!, full: false, token);
                    drafts[index] = new MailDraftSummaryDto(draft.Id, MailProjection.Summary(draft.Message!));
                }
                catch (ApiErrorException error) when (error.Message == "gmail_missing") { }
            }
        );
        return new MailDraftPageDto(
            drafts.OfType<MailDraftSummaryDto>().ToArray(),
            string.IsNullOrEmpty(page.NextPageToken) ? null : page.NextPageToken,
            (int)Math.Clamp(page.ResultSizeEstimate ?? 0, 0, int.MaxValue)
        );
    }
}
