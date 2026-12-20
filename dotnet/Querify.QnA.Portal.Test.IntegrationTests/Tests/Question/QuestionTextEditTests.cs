using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.QnA.Enums;
using Querify.QnA.Portal.Business.Answer.Commands.UpdateAnswerText;
using Querify.QnA.Portal.Business.Question.Commands.UpdateQuestionText;
using Querify.QnA.Portal.Business.Space.Commands.UpdateSpaceText;
using Querify.QnA.Portal.Test.IntegrationTests.Helpers;
using Xunit;

namespace Querify.QnA.Portal.Test.IntegrationTests.Tests.Question;

public sealed class QuestionTextEditTests
{
    [Fact]
    public async Task FocusedTextEditsPreserveAcceptanceAndFollowUpsAndLogOnlyTheChangedField()
    {
        using var context = TestContext.Create();
        var db = context.DbContext;
        var tenant = context.SessionService.TenantId;
        var space = await TestDataFactory.SeedSpaceAsync(db, tenant);
        var question = await TestDataFactory.SeedQuestionAsync(db, tenant, space.Id, visibility: VisibilityScope.Public);
        var answer = await TestDataFactory.SeedAnswerAsync(db, tenant, question.Id,
            visibility: VisibilityScope.Public, accept: true);
        var followUp = await TestDataFactory.SeedQuestionAsync(db, tenant, space.Id);
        followUp.ParentAnswerId = answer.Id;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var questions = new UpdateQuestionTextCommandHandler(db, context.SessionService, context.HttpContextAccessor);
        var answers = new UpdateAnswerTextCommandHandler(db, context.SessionService, context.HttpContextAccessor);
        const string text = "- [x] Step";
        await questions.Handle(new(question.Id, new("summary", question.Summary!, text)), default);
        db.ChangeTracker.Clear();
        await answers.Handle(new(answer.Id, new("body", answer.Body!, text)), default);
        await answers.Handle(new(answer.Id, new("body", text, text)), default);
        db.ChangeTracker.Clear();

        var saved = await db.Questions.SingleAsync(q => q.Id == question.Id);
        Assert.Equal(answer.Id, saved.AcceptedAnswerId);
        Assert.Equal(QuestionStatus.Active, saved.Status);
        Assert.Equal(VisibilityScope.Public, saved.Visibility);
        Assert.Equal(question.Sort, saved.Sort);
        Assert.Equal(question.ContextNote, saved.ContextNote);
        Assert.Equal(text, saved.Summary);
        var reply = await db.Answers.Include(a => a.FollowUpQuestions).SingleAsync();
        Assert.Equal(followUp.Id, Assert.Single(reply.FollowUpQuestions).Id);
        Assert.Equal(answer.ContextNote, reply.ContextNote);
        Assert.Equal(answer.Headline, reply.Headline);
        Assert.Equal(answer.Sort, reply.Sort);
        Assert.Equal(text, reply.Body);
        foreach (var (kind, field, original) in new[]
                 {
                     (ActivityKind.QuestionUpdated, "Summary", question.Summary),
                     (ActivityKind.AnswerUpdated, "Body", answer.Body)
                 })
        {
            var update = await db.Activities.SingleAsync(a => a.QuestionId == question.Id && a.Kind == kind);
            using var metadata = JsonDocument.Parse(update.MetadataJson!);
            Assert.Equal(field, Assert.Single(metadata.RootElement.GetProperty("ChangedFields").EnumerateArray()).GetString());
            var change = metadata.RootElement.GetProperty("Changes").GetProperty(field);
            Assert.Equal(original, change.GetProperty("Before").GetString());
            Assert.Equal(text, change.GetProperty("After").GetString());
        }
    }

    [Fact]
    public async Task ValidationRejectsOversizeTextAndNullCharactersBeforePersistence()
    {
        using var context = TestContext.Create();
        var db = context.DbContext;
        var tenant = context.SessionService.TenantId;
        var space = await TestDataFactory.SeedSpaceAsync(db, tenant);
        var question = await TestDataFactory.SeedQuestionAsync(db, tenant, space.Id);
        var answer = await TestDataFactory.SeedAnswerAsync(db, tenant, question.Id);
        var spaces = new UpdateSpaceTextCommandHandler(db);
        var questions = new UpdateQuestionTextCommandHandler(db, context.SessionService, context.HttpContextAccessor);
        var answers = new UpdateAnswerTextCommandHandler(db, context.SessionService, context.HttpContextAccessor);
        var count = await db.Activities.CountAsync();
        Assert.Equal(422, (await Assert.ThrowsAsync<ApiErrorException>(() =>
            spaces.Handle(new(space.Id, new("summary", space.Summary!, new string('a', 2001))), default))).ErrorCode);
        Assert.Equal(422, (await Assert.ThrowsAsync<ApiErrorException>(() =>
            questions.Handle(new(question.Id, new("summary", question.Summary!, new string('a', 501))), default))).ErrorCode);
        Assert.Equal(422, (await Assert.ThrowsAsync<ApiErrorException>(() =>
            answers.Handle(new(answer.Id, new("body", answer.Body!, new string('a', 6001))), default))).ErrorCode);
        Assert.Equal(422, (await Assert.ThrowsAsync<ApiErrorException>(() =>
            answers.Handle(new(answer.Id, new("contextNote", answer.ContextNote!, "bad\0data")), default))).ErrorCode);
        Assert.Equal(count, await db.Activities.CountAsync());
        Assert.False(db.ChangeTracker.HasChanges());
    }
}
