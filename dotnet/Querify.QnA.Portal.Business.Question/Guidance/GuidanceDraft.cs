using System.Text;
using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.QnA.Enums;
using Querify.QnA.Common.Domain.BusinessRules.Activities;
using Querify.QnA.Common.Domain.BusinessRules.Questions;
using Querify.QnA.Common.Domain.BusinessRules.Spaces;
using Querify.QnA.Common.Domain.Entities;
using Querify.QnA.Common.Persistence.QnADb.DbContext;
using QuestionEntity = Querify.QnA.Common.Domain.Entities.Question;

namespace Querify.QnA.Portal.Business.Question.Guidance;

internal static class GuidanceDraft
{
    public static async Task<QuestionEntity> Load(QnADbContext db, Guid tenant, Guid id, string version,
        CancellationToken ct)
    {
        var question = await db.Questions.Include(q => q.Space)
            .Include(q => q.Answers).ThenInclude(a => a.FollowUpQuestions)
            .Include(q => q.Tags).ThenInclude(link => link.Tag)
            .AsSplitQuery().FirstOrDefaultAsync(q => q.TenantId == tenant && q.Id == id, ct)
            ?? throw new ApiErrorException("Question not found.", 404);

        if (question.Status != QuestionStatus.Draft || question.Visibility != VisibilityScope.Internal ||
            question.Answers.Count > 1 || question.Answers.Any(a => a.Status != AnswerStatus.Draft ||
                a.Visibility != VisibilityScope.Internal || a.FollowUpQuestions.Count != 0))
            throw new ApiErrorException("Use the Portal to edit published or linked QnA content.", 422);

        var current = GuidanceRevision.Version(question.Id, question.UpdatedDate ?? question.CreatedDate,
            question.Answers.Max(a => a.UpdatedDate ?? a.CreatedDate), question.Tags.Select(link => link.Tag.Name));
        if (!string.Equals(current, version, StringComparison.Ordinal))
            throw new ApiErrorException("The question changed. Refresh before retrying.", 409);
        return question;
    }

    public static async Task Apply(QnADbContext db, QuestionEntity question, ActivityActor actor, string title,
        string? answer, string[] tags, bool create, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Length > QuestionEntity.MaxTitleLength || title.Contains('\0') ||
            answer?.Length > Answer.MaxBodyLength || answer?.Contains('\0') == true || tags is null or { Length: > 12 })
            throw new ApiErrorException("Invalid question, answer or tags.", 422);

        var before = create ? new Dictionary<string, object?>() : ActivityEntityMetadata.SnapshotQuestion(question);
        before["Tags"] = string.Join(", ", question.Tags.Select(t => t.Tag.Name).Order(StringComparer.Ordinal));
        if (create || question.Title != title) question.Title = title.Trim();
        await ApplyTags(db, question, tags, actor.AuditUserId, ct);
        var after = ActivityEntityMetadata.SnapshotQuestion(question);
        after["Tags"] = string.Join(", ", question.Tags.Select(t => t.Tag.Name).Order(StringComparer.Ordinal));
        ActivityAppender.AddQuestionActivity(question, create ? ActivityKind.QuestionCreated : ActivityKind.QuestionUpdated,
            actor, create ? "Created" : "Updated", before, after, ActivityEntityMetadata.QuestionContext(question));
        ApplyAnswer(db, question, actor, answer);
        question.LastActivityAtUtc = DateTime.UtcNow;
    }

    private static void ApplyAnswer(QnADbContext db, QuestionEntity question, ActivityActor actor, string? text)
    {
        var item = question.Answers.SingleOrDefault();
        // question_get presents a missing body as its headline. Echoing that text while
        // editing tags must preserve the stored fields and must not create an answer edit.
        if (item != null && text == (item.Body ?? item.Headline)) return;
        text = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        if (text == null)
        {
            if (item != null) db.Answers.Remove(item);
            return;
        }
        if (item == null) SpaceRules.EnsureAcceptsAnswers(question.Space);
        var create = item == null;
        var before = create ? new Dictionary<string, object?>() : ActivityEntityMetadata.SnapshotAnswer(item!);
        var headline = text.Length <= Answer.MaxHeadlineLength ? text : text[..(Answer.MaxHeadlineLength - 1)];
        if (char.IsHighSurrogate(headline[^1])) headline = headline[..^1];
        if (item == null)
        {
            item = new Answer
            {
                Id = Guid.NewGuid(), TenantId = question.TenantId, QuestionId = question.Id, Question = question,
                Headline = headline, Kind = AnswerKind.Imported, Status = AnswerStatus.Draft,
                Visibility = VisibilityScope.Internal, AiConfidenceScore = 0, Score = 0, Sort = 0
            };
            db.Answers.Add(item);
        }
        if (item.Body == null || item.Body.StartsWith(item.Headline, StringComparison.Ordinal))
            item.Headline = headline;
        item.Body = text;
        ActivityAppender.AddAnswerActivity(item, create ? ActivityKind.AnswerCreated : ActivityKind.AnswerUpdated,
            actor, create ? "Created" : "Updated", before, ActivityEntityMetadata.SnapshotAnswer(item),
            ActivityEntityMetadata.AnswerContext(item));
    }

    private static async Task ApplyTags(QnADbContext db, QuestionEntity question, string[] tags, string userId,
        CancellationToken ct)
    {
        var names = tags.Select(NormalizeTag).Distinct().ToArray();
        foreach (var link in question.Tags.Where(link => !names.Contains(link.Tag.Name.ToLowerInvariant())).ToArray())
        {
            question.Tags.Remove(link);
            db.QuestionTags.Remove(link);
        }
        if (names.Length == 0) return;

        var tenant = question.TenantId;
        var known = await db.Tags.Where(tag => tag.TenantId == tenant && names.Contains(tag.Name.ToLower()))
            .OrderBy(tag => tag.Id).ToListAsync(ct);
        // The unique index includes soft-deleted links. Restore a removed tag on reattachment.
        var knownIds = known.Select(tag => tag.Id).ToArray();
        var removed = knownIds.Length == 0 ? [] :
            await db.QuestionTags.IgnoreQueryFilters(["SoftDelete"]).AsNoTracking()
                .Where(link => link.TenantId == tenant && link.QuestionId == question.Id && link.IsDeleted &&
                    knownIds.Contains(link.TagId)).ToListAsync(ct);
        foreach (var name in names)
        {
            if (question.Tags.Any(link => string.Equals(link.Tag.Name, name, StringComparison.OrdinalIgnoreCase))) continue;
            var tag = known.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)) ??
                db.Tags.Add(new Tag { Id = Guid.NewGuid(), TenantId = tenant, Name = name }).Entity;
            var prior = removed.FirstOrDefault(link => link.TagId == tag.Id);
            if (prior == null)
                QuestionRules.EnsureTagLink(question, tag, tenant, userId);
            else
            {
                db.QuestionTags.Attach(prior);
                prior.IsDeleted = false;
                prior.DeletedBy = null;
                prior.DeletedDate = null;
            }
        }
    }

    private static string NormalizeTag(string? value)
    {
        var tag = value?.Trim().Normalize().ToLowerInvariant();
        if (tag is not { Length: > 0 and <= 48 } ||
            tag.EnumerateRunes().Any(r => !Rune.IsLetterOrDigit(r) && r.Value is not (' ' or '.' or '-' or '_')))
            throw new ApiErrorException("Invalid tag.", 422);
        return tag;
    }
}
