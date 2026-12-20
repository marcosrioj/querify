using System.Net;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Models.QnA.Dtos.Space;
using Querify.Models.QnA.Enums;
using Querify.QnA.Common.Persistence.QnADb.DbContext;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Querify.QnA.Public.Business.Space.Queries.GetSpaceBySlug;

public sealed class SpacesGetSpaceBySlugQueryHandler(
    QnADbContext dbContext,
    ISessionService sessionService)
    : IRequestHandler<SpacesGetSpaceBySlugQuery, SpaceDto>
{
    public async Task<SpaceDto> Handle(SpacesGetSpaceBySlugQuery request,
        CancellationToken cancellationToken)
    {
        var tenantId = sessionService.GetTenantId();
        var entity = await dbContext.Spaces
            .AsNoTracking()
            .Where(space =>
                space.TenantId == tenantId &&
                space.Slug == request.Slug &&
                space.Visibility == VisibilityScope.Public &&
                space.Status == SpaceStatus.Active)
            .Select(space => new SpaceDto
            {
                Id = space.Id,
                TenantId = space.TenantId,
                Name = space.Name,
                Slug = space.Slug,
                Summary = space.Summary,
                Language = space.Language,
                Status = space.Status,
                Visibility = space.Visibility,
                AcceptsQuestions = space.AcceptsQuestions,
                AcceptsAnswers = space.AcceptsAnswers,
                QuestionCount = space.Questions.Count,
                LastUpdatedAtUtc = space.UpdatedDate ?? space.CreatedDate
            })
            .FirstOrDefaultAsync(cancellationToken);

        return entity is null
            ? throw new ApiErrorException($"Space '{request.Slug}' was not found.",
                (int)HttpStatusCode.NotFound)
            : entity;
    }
}
