using Microsoft.EntityFrameworkCore;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Session;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.QnA.Enums;
using Querify.QnA.Common.Persistence.QnADb.DbContext;
using Querify.QnA.Portal.Test.IntegrationTests.Helpers;
using Xunit;
using Data = Querify.QnA.Common.Domain.Entities;

namespace Querify.QnA.Portal.Test.IntegrationTests.Tests.Relationships;

public class TenantReferenceTests
{
    [Theory]
    [InlineData("Question", "SpaceId", "Space")]
    [InlineData("Question", "ParentAnswerId", "Answer")]
    [InlineData("Question", "AcceptedAnswerId", "Answer")]
    [InlineData("Answer", "QuestionId", "Question")]
    [InlineData("Activity", "QuestionId", "Question")]
    [InlineData("Activity", "AnswerId", "Answer")]
    [InlineData("QuestionSourceLink", "QuestionId", "Question")]
    [InlineData("QuestionSourceLink", "SourceId", "Source")]
    [InlineData("AnswerSourceLink", "AnswerId", "Answer")]
    [InlineData("AnswerSourceLink", "SourceId", "Source")]
    [InlineData("SpaceTag", "SpaceId", "Space")]
    [InlineData("SpaceTag", "TagId", "Tag")]
    [InlineData("SpaceSource", "SpaceId", "Space")]
    [InlineData("SpaceSource", "SourceId", "Source")]
    [InlineData("QuestionTag", "QuestionId", "Question")]
    [InlineData("QuestionTag", "TagId", "Tag")]
    [InlineData("SourceGenerationRun", "SourceId", "Source")]
    [InlineData("SourceGenerationRun", "CreatedSpaceId", "Space")]
    public async Task Save_ForeignReference_ReturnsMissingWithoutTenantIds(
        string entity, string foreignKey, string referencedEntity)
    {
        using var context = TestContext.Create();
        var db = context.DbContext;
        var tenant = context.SessionService.TenantId;
        var otherTenant = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<QnADbContext>().UseSqlite(db.Database.GetDbConnection()).Options;
        using var otherDb = new QnADbContext(options, new IntegrationTestSessionService(otherTenant, Guid.NewGuid()));
        var other = await SeedReferencesAsync(otherDb, otherTenant);
        var local = await SeedReferencesAsync(db, tenant);
        db.ChangeTracker.Clear();

        var referencedId = other[referencedEntity];
        var row = await GetLocalRowAsync(db, entity, tenant, local);
        db.Entry(row).Property(foreignKey).CurrentValue = referencedId;

        var error = await Assert.ThrowsAsync<ApiErrorException>(() => db.SaveChangesAsync());
        Assert.Equal(404, error.ErrorCode);
        Assert.Equal($"Referenced {referencedEntity} '{referencedId}' was not found.", error.Message);
        Assert.DoesNotContain(tenant.ToString(), error.Message);
        Assert.DoesNotContain(otherTenant.ToString(), error.Message);
    }

    [Fact]
    public async Task Question_ForeignAndMissingSpace_ReturnIdenticalErrorsForTheSameId()
    {
        using var first = TestContext.Create();
        using var second = TestContext.Create(first.SessionService.TenantId, first.SessionService.UserId);
        var foreign = await TestDataFactory.SeedSpaceAsync(first.DbContext, Guid.NewGuid());

        async Task<ApiErrorException> ChangeSpaceAsync(TestContext context)
        {
            var tenant = context.SessionService.TenantId;
            var space = await TestDataFactory.SeedSpaceAsync(context.DbContext, tenant);
            var question = await TestDataFactory.SeedQuestionAsync(context.DbContext, tenant, space.Id);
            question.SpaceId = foreign.Id;
            return await Assert.ThrowsAsync<ApiErrorException>(() => context.DbContext.SaveChangesAsync());
        }

        var missingError = await ChangeSpaceAsync(second);
        var foreignError = await ChangeSpaceAsync(first);
        Assert.Equal(404, missingError.ErrorCode);
        Assert.Equal($"Referenced Space '{foreign.Id}' was not found.", missingError.Message);
        Assert.Equal(missingError.ErrorCode, foreignError.ErrorCode);
        Assert.Equal(missingError.Message, foreignError.Message);
    }

    private static async Task<Dictionary<string, Guid>> SeedReferencesAsync(QnADbContext db, Guid tenant)
    {
        var space = await TestDataFactory.SeedSpaceAsync(db, tenant);
        var question = await TestDataFactory.SeedQuestionAsync(db, tenant, space.Id);
        var answer = await TestDataFactory.SeedAnswerAsync(db, tenant, question.Id);
        var tag = await TestDataFactory.SeedTagAsync(db, tenant);
        var source = await TestDataFactory.SeedSourceAsync(db, tenant);
        return new Dictionary<string, Guid>
        {
            [nameof(Data.Space)] = space.Id,
            [nameof(Data.Question)] = question.Id,
            [nameof(Data.Answer)] = answer.Id,
            [nameof(Data.Tag)] = tag.Id,
            [nameof(Data.Source)] = source.Id
        };
    }

    private static async Task<object> GetLocalRowAsync(
        QnADbContext db, string entity, Guid tenant, Dictionary<string, Guid> local)
    {
        if (entity == nameof(Data.Question)) return await db.Questions.SingleAsync();
        if (entity == nameof(Data.Answer)) return await db.Answers.SingleAsync();

        var question = local[nameof(Data.Question)];
        var answer = local[nameof(Data.Answer)];
        var source = local[nameof(Data.Source)];
        var tag = local[nameof(Data.Tag)];
        var space = local[nameof(Data.Space)];
        object row = entity switch
        {
            nameof(Data.Activity) => new Data.Activity
            {
                TenantId = tenant, QuestionId = question, AnswerId = answer, Kind = ActivityKind.AnswerCreated,
                ActorKind = ActorKind.Moderator, UserPrint = "tester", Ip = "127.0.0.1", UserAgent = "QnATest/1.0",
                OccurredAtUtc = DateTime.UnixEpoch
            },
            nameof(Data.QuestionSourceLink) => new Data.QuestionSourceLink
            {
                TenantId = tenant, QuestionId = question, SourceId = source, Role = SourceRole.Evidence, Order = 1
            },
            nameof(Data.AnswerSourceLink) => new Data.AnswerSourceLink
            {
                TenantId = tenant, AnswerId = answer, SourceId = source, Role = SourceRole.Evidence, Order = 1
            },
            nameof(Data.SpaceTag) => new Data.SpaceTag { TenantId = tenant, SpaceId = space, TagId = tag },
            nameof(Data.SpaceSource) => new Data.SpaceSource
            {
                TenantId = tenant, SpaceId = space, SourceId = source, Role = SourceRole.Evidence
            },
            nameof(Data.QuestionTag) => new Data.QuestionTag { TenantId = tenant, QuestionId = question, TagId = tag },
            nameof(Data.SourceGenerationRun) => new Data.SourceGenerationRun
            {
                TenantId = tenant, SourceId = source, CreatedSpaceId = space,
                SpaceName = "Generated space", Language = "en-US", Status = SourceGenerationRunStatus.Completed,
                SpaceStatus = SpaceStatus.Active, Visibility = VisibilityScope.Internal,
                AcceptsQuestions = true, AcceptsAnswers = true, MaxTopLevelQuestions = 1, MaxFollowUpDepth = 0,
                MaxAnswersPerQuestion = 1, IncludeFollowUpQuestions = false, TagGenerationMode = SourceGenerationTagMode.None,
                SourceRole = SourceRole.Evidence, RequireEveryAnswerToCiteSource = true
            },
            _ => throw new ArgumentOutOfRangeException(nameof(entity))
        };
        db.Add(row);
        return row;
    }
}
