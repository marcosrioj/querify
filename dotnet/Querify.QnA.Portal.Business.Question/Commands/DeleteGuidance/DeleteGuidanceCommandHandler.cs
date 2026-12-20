using System.Data;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.QnA.Common.Persistence.QnADb.DbContext;
using Querify.QnA.Portal.Business.Question.Commands.DeleteQuestion;
using Querify.QnA.Portal.Business.Question.Guidance;

namespace Querify.QnA.Portal.Business.Question.Commands.DeleteGuidance;

public sealed class DeleteGuidanceCommandHandler(QnADbContext db, ISessionService session, ISender sender)
    : IRequestHandler<DeleteGuidanceCommand, bool>
{
    public async Task<bool> Handle(DeleteGuidanceCommand request, CancellationToken ct)
    {
        var tenant = session.GetTenantId();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await GuidanceDraft.Load(db, tenant, request.Id, request.Version, ct);
        await sender.Send(new QuestionsDeleteQuestionCommand { Id = request.Id }, ct);
        await transaction.CommitAsync(ct);
        return true;
    }
}
