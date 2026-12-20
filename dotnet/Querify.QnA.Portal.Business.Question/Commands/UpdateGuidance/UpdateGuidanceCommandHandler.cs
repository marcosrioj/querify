using System.Data;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Models.QnA.Enums;
using Querify.QnA.Common.Domain.BusinessRules.Activities;
using Querify.QnA.Common.Persistence.QnADb.DbContext;
using Querify.QnA.Portal.Business.Question.Guidance;

namespace Querify.QnA.Portal.Business.Question.Commands.UpdateGuidance;

public sealed class UpdateGuidanceCommandHandler(QnADbContext db, ISessionService session, IHttpContextAccessor http)
    : IRequestHandler<UpdateGuidanceCommand, bool>
{
    public async Task<bool> Handle(UpdateGuidanceCommand request, CancellationToken ct)
    {
        var tenant = session.GetTenantId();
        var actor = ActivityActorResolver.ResolvePortalActor(session, http, ActorKind.Integration);
        var input = request.Entry;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var question = await GuidanceDraft.Load(db, tenant, request.Id, input.Version, ct);
        await GuidanceDraft.Apply(db, question, actor, input.Question, input.Answer, input.Tags, false, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }
}
