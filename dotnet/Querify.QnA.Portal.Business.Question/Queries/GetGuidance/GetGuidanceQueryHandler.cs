using MediatR;
using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Models.QnA.Dtos.Question;
using Querify.Models.QnA.Enums;
using Querify.QnA.Common.Persistence.QnADb.DbContext;
using Querify.QnA.Portal.Business.Question.Guidance;

namespace Querify.QnA.Portal.Business.Question.Queries.GetGuidance;

public sealed class GetGuidanceQueryHandler(QnADbContext db, ISessionService session)
    : IRequestHandler<GetGuidanceQuery, GuidancePageDto>
{
    public async Task<GuidancePageDto> Handle(GetGuidanceQuery request, CancellationToken ct)
    {
        if (request.Offset < 0 || request.Limit is < 1 or > 100 || request.Search?.Length > 100 ||
            request.Tag?.Length > 100 || request.Search?.Contains('\0') == true || request.Tag?.Contains('\0') == true)
            throw new ApiErrorException("Invalid question filters.", 422);

        var tenant = session.GetTenantId();
        var query = db.Questions.AsNoTracking().Where(q => q.TenantId == tenant);
        if (request.Id != null) query = query.Where(q => q.Id == request.Id);
        if (request.SpaceId != null) query = query.Where(q => q.SpaceId == request.SpaceId);
        if (request.Unanswered) query = query.Where(q => !q.Answers.Any());
        if (!string.IsNullOrWhiteSpace(request.Tag))
        {
            var tag = request.Tag.Trim().ToLowerInvariant();
            query = query.Where(q => q.Tags.Any(link => link.Tag.Name.ToLower() == tag));
        }
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var text = request.Search.Trim().ToLowerInvariant();
            query = query.Where(q => q.Title.ToLower().Contains(text) ||
                q.Answers.Any(a => a.Headline.ToLower().Contains(text) || (a.Body ?? "").ToLower().Contains(text)));
        }

        var rows = await query.OrderByDescending(q => q.UpdatedDate ?? q.CreatedDate).ThenBy(q => q.Id)
            .Skip(request.Offset).Take(request.Limit + 1)
            .Select(q => new
            {
                q.Id, q.SpaceId, q.Title, q.Status, q.Visibility, Updated = q.UpdatedDate ?? q.CreatedDate,
                Answer = q.AcceptedAnswer != null
                    ? q.AcceptedAnswer.Body ?? q.AcceptedAnswer.Headline
                    : q.Answers.OrderByDescending(a => a.Status == AnswerStatus.Active)
                        .ThenBy(a => a.Sort).ThenBy(a => a.Id)
                        .Select(a => a.Body ?? a.Headline).FirstOrDefault(),
                AnswerUtc = q.Answers.Max(a => a.UpdatedDate ?? a.CreatedDate),
                AnswerCount = q.Answers.Count,
                Tags = q.Tags.OrderBy(link => link.Tag.Name).Select(link => link.Tag.Name).ToArray(),
                Source = q.Activities.Where(a => a.Kind == ActivityKind.QuestionCreated ||
                        a.Kind == ActivityKind.AnswerCreated || a.Kind == ActivityKind.QuestionUpdated ||
                        a.Kind == ActivityKind.AnswerUpdated)
                    .OrderByDescending(a => a.OccurredAtUtc)
                    .Select(a => a.UserAgent == "Querify.Mcp.Server" ? "mcp" : "portal").FirstOrDefault()
            }).ToListAsync(ct);

        return new(rows.Take(request.Limit).Select(row => new GuidanceEntryDto(
            row.Id, row.SpaceId, row.Title, row.Answer, row.Tags,
            GuidanceRevision.Version(row.Id, row.Updated, row.AnswerUtc, row.Tags),
            row.AnswerUtc > row.Updated ? row.AnswerUtc : row.Updated, row.Source ?? "api",
            row.Status, row.Visibility, row.AnswerCount)).ToArray(), rows.Count > request.Limit);
    }
}
