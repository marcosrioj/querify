using MediatR;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.QnA.Common.Domain.BusinessRules.Text;
using Querify.QnA.Common.Persistence.QnADb.DbContext;
using SpaceEntity = Querify.QnA.Common.Domain.Entities.Space;

namespace Querify.QnA.Portal.Business.Space.Commands.UpdateSpaceText;

public sealed class UpdateSpaceTextCommandHandler(QnADbContext db)
    : IRequestHandler<UpdateSpaceTextCommand, Guid>
{
    public Task<Guid> Handle(UpdateSpaceTextCommand request, CancellationToken token) =>
        TextEditStore.UpdateAsync(db, db.Spaces, request.Id, space =>
        {
            var (field, original, text) = request.Dto;
            if (field != "summary")
                throw new ApiErrorException(TextEditRules.InvalidText, 422);

            space.Summary = TextEditRules.Replace(space.Summary, original, text, SpaceEntity.MaxSummaryLength);
        }, token);
}
