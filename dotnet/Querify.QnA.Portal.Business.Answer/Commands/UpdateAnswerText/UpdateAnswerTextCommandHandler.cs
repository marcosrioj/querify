using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Models.QnA.Enums;
using Querify.QnA.Common.Domain.BusinessRules.Activities;
using Querify.QnA.Common.Domain.BusinessRules.Text;
using Querify.QnA.Common.Persistence.QnADb.DbContext;
using AnswerEntity = Querify.QnA.Common.Domain.Entities.Answer;

namespace Querify.QnA.Portal.Business.Answer.Commands.UpdateAnswerText;

public sealed class UpdateAnswerTextCommandHandler(QnADbContext db, ISessionService session, IHttpContextAccessor http)
    : IRequestHandler<UpdateAnswerTextCommand, Guid>
{
    public Task<Guid> Handle(UpdateAnswerTextCommand request, CancellationToken token) =>
        TextEditStore.UpdateAsync(db, db.Answers.Include(a => a.Question).Include(a => a.FollowUpQuestions),
            request.Id, answer =>
            {
                var (field, original, text) = request.Dto;
                var before = ActivityEntityMetadata.SnapshotAnswer(answer);
                switch (field)
                {
                    case "body":
                        answer.Body = TextEditRules.Replace(answer.Body, original, text, AnswerEntity.MaxBodyLength);
                        break;
                    case "contextNote":
                        answer.ContextNote = TextEditRules.Replace(answer.ContextNote, original, text,
                            AnswerEntity.MaxContextNoteLength);
                        break;
                    default:
                        throw new ApiErrorException(TextEditRules.InvalidText, 422);
                }

                var actor = ActivityActorResolver.ResolvePortalActor(session, http, ActorKind.Moderator);
                ActivityAppender.AddAnswerActivity(answer, ActivityKind.AnswerUpdated, actor, "Updated",
                    before, ActivityEntityMetadata.SnapshotAnswer(answer), ActivityEntityMetadata.AnswerContext(answer));
            }, token);
}
