using System.Net;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Models.QnA.Dtos.Activity;
using Querify.Models.QnA.Dtos.Answer;
using Querify.Models.QnA.Dtos.Question;
using Querify.Models.QnA.Dtos.Source;
using Querify.Models.QnA.Dtos.Tag;
using Querify.Models.QnA.Enums;
using Querify.QnA.Common.Domain.BusinessRules.Activities;
using Querify.QnA.Common.Persistence.QnADb.DbContext;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Querify.QnA.Public.Business.Question.Queries.GetQuestion;

public sealed class QuestionsGetQuestionQueryHandler(
    QnADbContext dbContext,
    ISessionService sessionService)
    : IRequestHandler<QuestionsGetQuestionQuery, QuestionDetailDto>
{
    public async Task<QuestionDetailDto> Handle(QuestionsGetQuestionQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Request);

        var tenantId = sessionService.GetTenantId();
        var entity = await dbContext.Questions
            .AsNoTracking()
            .Where(question =>
                question.TenantId == tenantId &&
                question.Id == request.Id &&
                question.Visibility == VisibilityScope.Public &&
                question.Status == QuestionStatus.Active)
            .Select(question => new QuestionDetailDto
            {
                Id = question.Id,
                TenantId = question.TenantId,
                SpaceId = question.SpaceId,
                SpaceSlug = question.Space.Slug,
                Title = question.Title,
                Summary = question.Summary,
                ContextNote = question.ContextNote,
                Status = question.Status,
                Visibility = question.Visibility,
                OriginChannel = question.OriginChannel,
                AiConfidenceScore = question.AiConfidenceScore,
                FeedbackScore = question.FeedbackScore,
                Sort = question.Sort,
                AcceptedAnswerId = question.AcceptedAnswer != null &&
                                   question.AcceptedAnswer.Visibility == VisibilityScope.Public &&
                                   question.AcceptedAnswer.Status == AnswerStatus.Active
                    ? question.AcceptedAnswerId
                    : null,
                ParentAnswerId = question.ParentAnswer != null &&
                                 question.ParentAnswer.Visibility == VisibilityScope.Public &&
                                 question.ParentAnswer.Status == AnswerStatus.Active
                    ? question.ParentAnswerId
                    : null,
                LastActivityAtUtc = question.LastActivityAtUtc,
                LastUpdatedAtUtc = question.UpdatedDate ?? question.CreatedDate
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (entity is null)
            throw new ApiErrorException($"Question '{request.Id}' was not found.", (int)HttpStatusCode.NotFound);

        if (request.Request.IncludeAnswers)
            await PopulateAnswersAsync(tenantId, entity, request.Request.IncludeSources, cancellationToken);

        if (request.Request.IncludeTags)
            entity.Tags = await GetTagsAsync(tenantId, request.Id, cancellationToken);

        if (request.Request.IncludeSources)
            entity.Sources = await GetSourcesAsync(tenantId, request.Id, cancellationToken);

        if (request.Request.IncludeActivity)
            entity.Activity = await GetActivityAsync(tenantId, request.Id, cancellationToken);

        return entity;
    }

    private async Task PopulateAnswersAsync(
        Guid tenantId,
        QuestionDetailDto entity,
        bool includeSources,
        CancellationToken cancellationToken)
    {
        var answers = await dbContext.Answers
            .AsNoTracking()
            .Where(answer =>
                answer.TenantId == tenantId &&
                answer.QuestionId == entity.Id &&
                answer.Visibility == VisibilityScope.Public &&
                answer.Status == AnswerStatus.Active)
            .OrderByDescending(answer => answer.Id == entity.AcceptedAnswerId)
            .ThenBy(answer => answer.Sort)
            .ThenByDescending(answer => answer.Score)
            .ThenBy(answer => answer.Headline)
            .Select(answer => new AnswerDto
            {
                Id = answer.Id,
                TenantId = answer.TenantId,
                QuestionId = answer.QuestionId,
                Headline = answer.Headline,
                Body = answer.Body,
                Kind = answer.Kind,
                Status = answer.Status,
                Visibility = answer.Visibility,
                ContextNote = answer.ContextNote,
                AuthorLabel = answer.AuthorLabel,
                AiConfidenceScore = answer.AiConfidenceScore,
                Score = answer.Score,
                Sort = answer.Sort,
                IsAccepted = answer.Id == entity.AcceptedAnswerId,
                IsOfficial = answer.Kind == AnswerKind.Official,
                LastUpdatedAtUtc = answer.UpdatedDate ?? answer.CreatedDate,
                VoteScore = 0,
                FollowUpQuestions = answer.FollowUpQuestions
                    .Where(question =>
                        question.Visibility == VisibilityScope.Public &&
                        question.Status == QuestionStatus.Active)
                    .OrderBy(question => question.Sort)
                    .ThenBy(question => question.Title)
                    .Select(question => new QuestionDto
                    {
                        Id = question.Id,
                        TenantId = question.TenantId,
                        SpaceId = question.SpaceId,
                        SpaceSlug = question.Space.Slug,
                        Title = question.Title,
                        Summary = question.Summary,
                        ContextNote = question.ContextNote,
                        Status = question.Status,
                        Visibility = question.Visibility,
                        OriginChannel = question.OriginChannel,
                        AiConfidenceScore = question.AiConfidenceScore,
                        FeedbackScore = question.FeedbackScore,
                        Sort = question.Sort,
                        AcceptedAnswerId = question.AcceptedAnswer != null &&
                                           question.AcceptedAnswer.Visibility == VisibilityScope.Public &&
                                           question.AcceptedAnswer.Status == AnswerStatus.Active
                            ? question.AcceptedAnswerId
                            : null,
                        ParentAnswerId = question.ParentAnswerId,
                        LastActivityAtUtc = question.LastActivityAtUtc,
                        LastUpdatedAtUtc = question.UpdatedDate ?? question.CreatedDate
                    })
                    .ToList(),
                Sources = answer.Sources
                    .Where(link => includeSources &&
                        (link.Source.UploadStatus == SourceUploadStatus.Verified ||
                         link.Source.UploadStatus == SourceUploadStatus.None && link.Source.StorageKey == null))
                    .OrderBy(source => source.Order)
                    .Select(source => new AnswerSourceLinkDto
                    {
                        Id = source.Id,
                        AnswerId = source.AnswerId,
                        SourceId = source.SourceId,
                        Role = source.Role,
                        Order = source.Order,
                        Source = Citation(source.Source.Id, source.Source.TenantId, source.Source.Label,
                            source.Source.Language, source.Source.MediaType, source.Source.UploadStatus,
                            source.Source.Locator, source.Source.UpdatedDate ?? source.Source.CreatedDate)
                    })
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        entity.Answers = answers;
        entity.AcceptedAnswer = answers.FirstOrDefault(answer => answer.Id == entity.AcceptedAnswerId);
        entity.AcceptedAnswerId = entity.AcceptedAnswer?.Id;

        await PopulateVoteScoresAsync(tenantId, answers, cancellationToken);
    }

    private Task<List<TagDto>> GetTagsAsync(Guid tenantId, Guid questionId, CancellationToken cancellationToken)
    {
        return dbContext.QuestionTags
            .AsNoTracking()
            .Where(link => link.TenantId == tenantId && link.QuestionId == questionId)
            .OrderBy(link => link.Tag.Name)
            .Select(link => new TagDto
            {
                Id = link.Tag.Id,
                TenantId = link.Tag.TenantId,
                Name = link.Tag.Name,
                SpaceUsageCount = link.Tag.Spaces.Count,
                QuestionUsageCount = link.Tag.Questions.Count,
                LastUpdatedAtUtc = link.Tag.UpdatedDate ?? link.Tag.CreatedDate
            })
            .ToListAsync(cancellationToken);
    }

    private Task<List<QuestionSourceLinkDto>> GetSourcesAsync(
        Guid tenantId,
        Guid questionId,
        CancellationToken cancellationToken)
    {
        return dbContext.QuestionSourceLinks
            .AsNoTracking()
            .Where(link =>
                link.TenantId == tenantId &&
                link.QuestionId == questionId &&
                (link.Source.UploadStatus == SourceUploadStatus.Verified ||
                 link.Source.UploadStatus == SourceUploadStatus.None && link.Source.StorageKey == null))
            .OrderBy(link => link.Order)
            .Select(link => new QuestionSourceLinkDto
            {
                Id = link.Id,
                QuestionId = link.QuestionId,
                SourceId = link.SourceId,
                Role = link.Role,
                Order = link.Order,
                Source = Citation(link.Source.Id, link.Source.TenantId, link.Source.Label,
                    link.Source.Language, link.Source.MediaType, link.Source.UploadStatus,
                    link.Source.Locator, link.Source.UpdatedDate ?? link.Source.CreatedDate)
            })
            .ToListAsync(cancellationToken);
    }

    // A public link permits a citation. File locations and operational metadata stay in the Portal.
    private static SourceDto Citation(Guid id, Guid tenantId, string? label, string language,
        string? mediaType, SourceUploadStatus status, string locator, DateTime? updated)
    {
        var external = status == SourceUploadStatus.None &&
                       Uri.TryCreate(locator, UriKind.Absolute, out var url) &&
                       url.Scheme is "http" or "https" && url.UserInfo.Length == 0;
        return new SourceDto
        {
            Id = id,
            TenantId = tenantId,
            Label = label,
            Language = language,
            MediaType = mediaType,
            UploadStatus = status,
            Locator = external ? locator : string.Empty,
            Checksum = string.Empty,
            LastUpdatedAtUtc = updated
        };
    }

    private Task<List<ActivityDto>> GetActivityAsync(
        Guid tenantId,
        Guid questionId,
        CancellationToken cancellationToken)
    {
        return dbContext.Activities
            .AsNoTracking()
            .Where(activity => activity.TenantId == tenantId && activity.QuestionId == questionId &&
                activity.Question.Status == QuestionStatus.Active &&
                activity.Question.Visibility == VisibilityScope.Public &&
                (activity.AnswerId == null
                    ? activity.Kind == ActivityKind.QuestionCreated || activity.Kind == ActivityKind.QuestionUpdated ||
                      activity.Kind == ActivityKind.QuestionActive || activity.Kind == ActivityKind.FeedbackReceived
                    : activity.Answer != null && activity.Answer.Visibility == VisibilityScope.Public &&
                      activity.Answer.Status == AnswerStatus.Active &&
                      (activity.Kind == ActivityKind.AnswerCreated || activity.Kind == ActivityKind.AnswerUpdated ||
                       activity.Kind == ActivityKind.AnswerActive || activity.Kind == ActivityKind.VoteReceived)))
            .OrderByDescending(activity => activity.OccurredAtUtc)
            .Select(activity => new ActivityDto
            {
                Id = activity.Id,
                TenantId = activity.TenantId,
                QuestionId = activity.QuestionId,
                QuestionTitle = activity.Question.Title,
                AnswerId = activity.AnswerId,
                AnswerHeadline = activity.Answer == null ? null : activity.Answer.Headline,
                Kind = activity.Kind,
                ActorKind = activity.ActorKind,
                // Required by the shared DTO. Public clients never receive the actor's identifiers.
                UserPrint = string.Empty,
                Ip = string.Empty,
                UserAgent = string.Empty,
                OccurredAtUtc = activity.OccurredAtUtc
            })
            .ToListAsync(cancellationToken);
    }

    private async Task PopulateVoteScoresAsync(
        Guid tenantId,
        IReadOnlyCollection<AnswerDto> answers,
        CancellationToken cancellationToken)
    {
        if (answers.Count == 0)
            return;

        var answerIds = answers.Select(answer => answer.Id).ToHashSet();
        var questionId = answers.First().QuestionId;
        var voteSignals = await dbContext.Activities
            .AsNoTracking()
            .Where(activity =>
                activity.TenantId == tenantId &&
                activity.QuestionId == questionId &&
                activity.Kind == ActivityKind.VoteReceived &&
                activity.AnswerId.HasValue &&
                answerIds.Contains(activity.AnswerId.Value))
            .Select(activity => new ActivitySignalEntry(
                activity.Kind,
                activity.AnswerId,
                activity.OccurredAtUtc,
                activity.UserPrint,
                activity.MetadataJson))
            .ToListAsync(cancellationToken);

        foreach (var answer in answers)
            answer.VoteScore = ActivitySignals.ComputeVoteScore(voteSignals, answer.Id);
    }
}
