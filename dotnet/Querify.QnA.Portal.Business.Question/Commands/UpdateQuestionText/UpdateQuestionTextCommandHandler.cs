using MediatR;
using Microsoft.AspNetCore.Http;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Models.QnA.Enums;
using Querify.QnA.Common.Domain.BusinessRules.Activities;
using Querify.QnA.Common.Domain.BusinessRules.Text;
using Querify.QnA.Common.Persistence.QnADb.DbContext;
using QuestionEntity = Querify.QnA.Common.Domain.Entities.Question;

namespace Querify.QnA.Portal.Business.Question.Commands.UpdateQuestionText;

public sealed class UpdateQuestionTextCommandHandler(QnADbContext db, ISessionService session, IHttpContextAccessor http)
    : IRequestHandler<UpdateQuestionTextCommand, Guid>
{
    public Task<Guid> Handle(UpdateQuestionTextCommand request, CancellationToken token) =>
        TextEditStore.UpdateAsync(db, db.Questions, request.Id, question =>
        {
            var (field, original, text) = request.Dto;
            var before = ActivityEntityMetadata.SnapshotQuestion(question);
            switch (field)
            {
                case "summary":
                    question.Summary = TextEditRules.Replace(question.Summary, original, text,
                        QuestionEntity.MaxSummaryLength);
                    break;
                case "contextNote":
                    question.ContextNote = TextEditRules.Replace(question.ContextNote, original, text,
                        QuestionEntity.MaxContextNoteLength);
                    break;
                default:
                    throw new ApiErrorException(TextEditRules.InvalidText, 422);
            }

            var actor = ActivityActorResolver.ResolvePortalActor(session, http, ActorKind.Moderator);
            ActivityAppender.AddQuestionActivity(question, ActivityKind.QuestionUpdated, actor, "Updated",
                before, ActivityEntityMetadata.SnapshotQuestion(question), ActivityEntityMetadata.QuestionContext(question));
        }, token);
}
