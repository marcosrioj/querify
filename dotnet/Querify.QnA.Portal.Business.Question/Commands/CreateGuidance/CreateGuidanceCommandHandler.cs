using System.Data;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Models.QnA.Enums;
using Querify.QnA.Common.Domain.BusinessRules.Activities;
using Querify.QnA.Common.Domain.BusinessRules.Spaces;
using Querify.QnA.Common.Persistence.QnADb.DbContext;
using Querify.QnA.Portal.Business.Question.Guidance;

namespace Querify.QnA.Portal.Business.Question.Commands.CreateGuidance;

public sealed class CreateGuidanceCommandHandler(QnADbContext db, ISessionService session, IHttpContextAccessor http)
    : IRequestHandler<CreateGuidanceCommand, Guid>
{
    public async Task<Guid> Handle(CreateGuidanceCommand request, CancellationToken ct)
    {
        var tenant = session.GetTenantId();
        var actor = ActivityActorResolver.ResolvePortalActor(session, http, ActorKind.Integration);
        var input = request.Entry;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var space = await db.Spaces.FirstOrDefaultAsync(s => s.Id == input.SpaceId && s.TenantId == tenant, ct)
            ?? throw new ApiErrorException("Space not found.", 404);
        SpaceRules.EnsureAcceptsQuestions(space);
        var question = new Common.Domain.Entities.Question
        {
            Id = Guid.NewGuid(), SpaceId = space.Id, Space = space, TenantId = tenant, Title = input.Question,
            Status = QuestionStatus.Draft, Visibility = VisibilityScope.Internal, OriginChannel = ChannelKind.Api,
            AiConfidenceScore = 0, FeedbackScore = 0, Sort = 0
        };
        db.Questions.Add(question);
        await GuidanceDraft.Apply(db, question, actor, input.Question, input.Answer, input.Tags, true, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return question.Id;
    }
}
