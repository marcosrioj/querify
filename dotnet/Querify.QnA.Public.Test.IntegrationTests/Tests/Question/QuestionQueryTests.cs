using System.Text.Json;
using Querify.Common.Infrastructure.Core.Services;
using Querify.Models.QnA.Dtos.Question;
using Querify.Models.QnA.Enums;
using Querify.QnA.Common.Domain.Entities;
using Querify.QnA.Public.Business.Question.Commands.CreateQuestion;
using Querify.QnA.Public.Business.Question.Queries.GetQuestion;
using Querify.QnA.Public.Business.Question.Queries.GetQuestionList;
using Querify.QnA.Public.Business.Space.Queries.GetSpaceBySlug;
using Querify.QnA.Public.Test.IntegrationTests.Helpers;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Querify.QnA.Public.Test.IntegrationTests.Tests.Question;

public class QuestionQueryTests
{
    [Fact]
    public async Task QuestionPublication_IsIndependentOfSpaceVisibilityAndGlobalQuestionCount()
    {
        using var context = TestContext.Create();
        var db = context.DbContext;
        var tenant = context.TenantId;
        var published = await TestDataFactory.SeedSpaceAsync(db, tenant);
        var other = await TestDataFactory.SeedSpaceAsync(db, tenant, visibility: VisibilityScope.Internal);
        var first = await TestDataFactory.SeedQuestionAsync(db, tenant, published.Id);
        await TestDataFactory.SeedQuestionAsync(db, tenant, published.Id, "Draft",
            status: QuestionStatus.Draft, visibility: VisibilityScope.Internal);
        var second = await TestDataFactory.SeedQuestionAsync(db, tenant, other.Id, "Published separately");

        var space = await new SpacesGetSpaceBySlugQueryHandler(db, context.SessionService)
            .Handle(new SpacesGetSpaceBySlugQuery { Slug = published.Slug }, default);
        Assert.Equal(2, space.QuestionCount);

        var handler = new QuestionsGetQuestionListQueryHandler(db, context.SessionService);
        var request = new QuestionsGetQuestionListQuery
        {
            Request = new QuestionGetAllRequestDto
            {
                SpaceId = published.Id, MaxResultCount = 20, Status = QuestionStatus.Draft,
                Visibility = VisibilityScope.Internal, SourceId = Guid.NewGuid(), TagId = Guid.NewGuid(),
                AcceptedAnswerId = Guid.NewGuid()
            }
        };
        Assert.Equal(first.Id, Assert.Single((await handler.Handle(request, default)).Items).Id);
        request.Request.SpaceId = other.Id;
        Assert.Equal(second.Id, Assert.Single((await handler.Handle(request, default)).Items).Id);
    }

    [Fact]
    public async Task PublicHistory_OnlyReturnsVisibleEventsWithoutActorOrAuditDetails()
    {
        using var context = TestContext.Create();
        var db = context.DbContext;
        var tenant = context.TenantId;
        var space = await TestDataFactory.SeedSpaceAsync(db, tenant);
        var question = await TestDataFactory.SeedQuestionAsync(db, tenant, space.Id);
        var visible = await TestDataFactory.SeedAnswerAsync(db, tenant, question.Id, "Published");
        await TestDataFactory.SeedAnswerAsync(db, tenant, question.Id, "Internal", visibility: VisibilityScope.Internal);
        await TestDataFactory.SeedAnswerAsync(db, tenant, question.Id, "Draft",
            status: AnswerStatus.Draft, visibility: VisibilityScope.Internal);
        db.Activities.Add(new Activity
        {
            TenantId = tenant, QuestionId = question.Id, AnswerId = visible.Id, Kind = ActivityKind.AnswerUpdated,
            ActorKind = ActorKind.Customer, ActorLabel = "Private name", UserPrint = "Private identity",
            Ip = "192.0.2.72", UserAgent = "Private agent", Notes = "Private note",
            MetadataJson = """{"before":"Private draft"}""", OccurredAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var handler = new QuestionsGetQuestionQueryHandler(db, context.SessionService);
        var result = await handler.Handle(new QuestionsGetQuestionQuery
        {
            Id = question.Id,
            Request = new QuestionGetRequestDto { IncludeActivity = true, IncludeAnswers = false }
        }, default);

        Assert.Equal(3, result.Activity.Count);
        Assert.Contains(result.Activity, item => item.Kind == ActivityKind.AnswerUpdated &&
            item.AnswerId == visible.Id && item.AnswerHeadline == "Published");
        Assert.All(result.Activity, item =>
        {
            Assert.True(item.AnswerId == null || item.AnswerId == visible.Id);
            Assert.Null(item.ActorLabel);
            Assert.Empty(item.UserPrint);
            Assert.Empty(item.Ip);
            Assert.Empty(item.UserAgent);
            Assert.Null(item.MetadataJson);
            Assert.Null(item.Notes);
        });
        Assert.Equal(5, await db.Activities.CountAsync());
        Assert.Contains("Private draft", (await db.Activities.SingleAsync(a => a.Kind == ActivityKind.AnswerUpdated)).MetadataJson);
    }

    [Theory]
    [InlineData("https://example.org/guide", "https://example.org/guide")]
    [InlineData("https://Private@example.org/guide", "")]
    [InlineData("file:///Private", "")]
    public async Task PublicSources_UseSameCitationFieldsAndIncludeFlagForQuestionsAndAnswers(
        string locator, string expectedLocator)
    {
        using var context = TestContext.Create();
        var db = context.DbContext;
        var tenant = context.TenantId;
        var space = await TestDataFactory.SeedSpaceAsync(db, tenant);
        var question = await TestDataFactory.SeedQuestionAsync(db, tenant, space.Id);
        var answer = await TestDataFactory.SeedAnswerAsync(db, tenant, question.Id, accept: true);
        foreach (var status in Enum.GetValues<SourceUploadStatus>())
        {
            var source = new Source
            {
                TenantId = tenant, Language = "en-US", Label = "Reference", UploadStatus = status,
                StorageKey = status == SourceUploadStatus.None ? null : $"Private key {status}",
                Locator = status == SourceUploadStatus.None ? locator : "Private file",
                Checksum = "Private checksum", MetadataJson = """{"name":"Private"}""",
                ContextNote = "Private context", ExternalId = "Private ID"
            };
            db.Sources.Add(source);
            db.QuestionSourceLinks.Add(new QuestionSourceLink
            {
                TenantId = tenant, SourceId = source.Id, QuestionId = question.Id, Role = SourceRole.Reference, Order = (int)status
            });
            db.AnswerSourceLinks.Add(new AnswerSourceLink
            {
                TenantId = tenant, SourceId = source.Id, AnswerId = answer.Id, Role = SourceRole.Reference, Order = (int)status
            });
        }
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var handler = new QuestionsGetQuestionQueryHandler(db, context.SessionService);
        var request = new QuestionsGetQuestionQuery { Id = question.Id, Request = new QuestionGetRequestDto() };
        var detail = await handler.Handle(request, default);

        Assert.Empty(detail.Activity);
        Assert.Equal(2, detail.Sources.Count);
        Assert.Equal(2, Assert.Single(detail.Answers).Sources.Count);
        Assert.DoesNotContain("Private", JsonSerializer.Serialize(detail));
        Assert.All(detail.Sources.Select(link => link.Source).Concat(detail.Answers[0].Sources.Select(link => link.Source)),
            source =>
            {
                Assert.NotNull(source);
                Assert.Equal("Reference", source.Label);
                Assert.Equal(source.UploadStatus == SourceUploadStatus.None ? expectedLocator : "", source.Locator);
                Assert.Null(source.StorageKey);
                Assert.Null(source.MetadataJson);
                Assert.Empty(source.Checksum);
            });

        request.Request.IncludeSources = false;
        var withoutSources = await handler.Handle(request, default);
        Assert.Empty(withoutSources.Sources);
        Assert.Empty(Assert.Single(withoutSources.Answers).Sources);
        Assert.Empty(withoutSources.AcceptedAnswer!.Sources);
    }

    [Fact]
    public async Task CreateQuestion_AppendsCreatedActivityWithPublicUserPrint()
    {
        using var context = TestContext.Create();
        var space = await TestDataFactory.SeedSpaceAsync(context.DbContext, context.TenantId);
        var handler = new QuestionsCreateQuestionCommandHandler(
            context.DbContext,
            context.SessionService,
            new ClaimService(context.HttpContextAccessor),
            context.HttpContextAccessor);

        var questionId = await handler.Handle(new QuestionsCreateQuestionCommand
        {
            Request = new QuestionCreateRequestDto
            {
                SpaceId = space.Id,
                Title = "Can I invite teammates?",
                Summary = "Team invitations",
                ContextNote = "Asked from public help center",
                Status = QuestionStatus.Active,
                Visibility = VisibilityScope.Public,
                OriginChannel = ChannelKind.Widget,
                Sort = 3
            }
        }, CancellationToken.None);

        var activity = await context.DbContext.Activities
            .SingleAsync(entity => entity.QuestionId == questionId && entity.Kind == ActivityKind.QuestionCreated);

        Assert.Contains(activity.UserPrint, activity.Notes);

        using var metadata = JsonDocument.Parse(activity.MetadataJson!);
        var metadataContext = metadata.RootElement.GetProperty("Context");
        Assert.Equal("Public", metadataContext.GetProperty("ActorSource").GetString());
        Assert.Equal(activity.UserPrint, metadataContext.GetProperty("ActorUserId").GetString());
        Assert.Equal(activity.UserPrint, metadataContext.GetProperty("ActorUserName").GetString());
        Assert.NotEqual(context.SessionService.UserName, metadataContext.GetProperty("ActorUserName").GetString());
    }

    [Fact]
    public async Task GetQuestionById_ReturnsOnlyPublicAnswersAndAcceptedAnswer()
    {
        using var context = TestContext.Create();
        var space = await TestDataFactory.SeedSpaceAsync(context.DbContext, context.TenantId);
        var question = await TestDataFactory.SeedQuestionAsync(context.DbContext, context.TenantId, space.Id);
        var accepted = await TestDataFactory.SeedAnswerAsync(
            context.DbContext,
            context.TenantId,
            question.Id,
            "Public accepted answer",
            accept: true);
        await TestDataFactory.SeedAnswerAsync(
            context.DbContext,
            context.TenantId,
            question.Id,
            "Internal answer",
            AnswerStatus.Active,
            VisibilityScope.Internal,
            rank: 9);
        await TestDataFactory.SeedAnswerAsync(
            context.DbContext,
            context.TenantId,
            question.Id,
            "Authenticated answer",
            AnswerStatus.Active,
            VisibilityScope.Authenticated,
            rank: 10);

        var handler = new QuestionsGetQuestionQueryHandler(
            context.DbContext,
            context.SessionService);
        var result = await handler.Handle(new QuestionsGetQuestionQuery
        {
            Id = question.Id,
            Request = new QuestionGetRequestDto()
        }, CancellationToken.None);

        Assert.NotNull(result.AcceptedAnswer);
        Assert.Equal(accepted.Id, result.AcceptedAnswer!.Id);
        Assert.Single(result.Answers);
        Assert.Equal("Public accepted answer", result.Answers[0].Headline);
    }

    [Fact]
    public async Task GetQuestionById_DoesNotExposeInternalParentAnswerId()
    {
        using var context = TestContext.Create();
        var space = await TestDataFactory.SeedSpaceAsync(context.DbContext, context.TenantId);
        var parentQuestion = await TestDataFactory.SeedQuestionAsync(context.DbContext, context.TenantId, space.Id);
        var internalParentAnswer = await TestDataFactory.SeedAnswerAsync(
            context.DbContext,
            context.TenantId,
            parentQuestion.Id,
            "Internal parent answer",
            AnswerStatus.Active,
            VisibilityScope.Internal);
        var followUpQuestion = await TestDataFactory.SeedQuestionAsync(
            context.DbContext,
            context.TenantId,
            space.Id,
            "Can I continue this path?");

        context.DbContext.ChangeTracker.Clear();
        var persistedFollowUpQuestion = await context.DbContext.Questions
            .SingleAsync(entity => entity.Id == followUpQuestion.Id);
        persistedFollowUpQuestion.ParentAnswerId = internalParentAnswer.Id;
        await context.DbContext.SaveChangesAsync();

        var handler = new QuestionsGetQuestionQueryHandler(
            context.DbContext,
            context.SessionService);
        var result = await handler.Handle(new QuestionsGetQuestionQuery
        {
            Id = followUpQuestion.Id,
            Request = new QuestionGetRequestDto()
        }, CancellationToken.None);

        Assert.Null(result.ParentAnswerId);
    }

    [Fact]
    public async Task GetQuestionList_ExposesOnlyPublicParentAnswerIds()
    {
        using var context = TestContext.Create();
        var space = await TestDataFactory.SeedSpaceAsync(context.DbContext, context.TenantId);
        var parentQuestion = await TestDataFactory.SeedQuestionAsync(context.DbContext, context.TenantId, space.Id);
        var publicParentAnswer = await TestDataFactory.SeedAnswerAsync(
            context.DbContext,
            context.TenantId,
            parentQuestion.Id,
            "Public parent answer");
        var internalParentAnswer = await TestDataFactory.SeedAnswerAsync(
            context.DbContext,
            context.TenantId,
            parentQuestion.Id,
            "Internal parent answer",
            AnswerStatus.Active,
            VisibilityScope.Internal);
        var publicFollowUpQuestion = await TestDataFactory.SeedQuestionAsync(
            context.DbContext,
            context.TenantId,
            space.Id,
            "Can I continue this public path?");
        var internalParentFollowUpQuestion = await TestDataFactory.SeedQuestionAsync(
            context.DbContext,
            context.TenantId,
            space.Id,
            "Can I continue this internal path?");

        context.DbContext.ChangeTracker.Clear();
        var followUpQuestions = await context.DbContext.Questions
            .Where(entity =>
                entity.Id == publicFollowUpQuestion.Id ||
                entity.Id == internalParentFollowUpQuestion.Id)
            .ToDictionaryAsync(entity => entity.Id);
        followUpQuestions[publicFollowUpQuestion.Id].ParentAnswerId = publicParentAnswer.Id;
        followUpQuestions[internalParentFollowUpQuestion.Id].ParentAnswerId = internalParentAnswer.Id;
        await context.DbContext.SaveChangesAsync();

        var handler = new QuestionsGetQuestionListQueryHandler(
            context.DbContext,
            context.SessionService);
        var result = await handler.Handle(new QuestionsGetQuestionListQuery
        {
            Request = new QuestionGetAllRequestDto
            {
                MaxResultCount = 20
            }
        }, CancellationToken.None);

        var returnedQuestions = result.Items.ToDictionary(question => question.Id);
        Assert.Equal(publicParentAnswer.Id, returnedQuestions[publicFollowUpQuestion.Id].ParentAnswerId);
        Assert.Null(returnedQuestions[internalParentFollowUpQuestion.Id].ParentAnswerId);
    }
}
