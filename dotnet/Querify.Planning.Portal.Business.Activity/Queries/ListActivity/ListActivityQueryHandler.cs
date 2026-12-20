using MediatR;
using Microsoft.EntityFrameworkCore;
using Querify.Models.Planning.Dtos.Activity;
using Querify.Planning.Common.Domain.BusinessRules.Schedule;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;

namespace Querify.Planning.Portal.Business.Activity.Queries.ListActivity;

internal sealed class ListActivityQueryHandler(PlanningDbContext db) : IRequestHandler<ListActivityQuery, ActivityPageDto>
{
    public async Task<ActivityPageDto> Handle(ListActivityQuery request, CancellationToken token)
    {
        var dto = request.Dto;
        var offset = ScheduleRules.Offset(dto.Offset, dto.Page, dto.PageSize);
        var query = db.Activities.AsNoTracking();
        if (dto.RecordId is Guid id) query = query.Where(a => a.RecordId == id);
        if (dto.InteractionId is Guid parent) query = query.Where(a => a.Id == parent || a.ParentId == parent);
        if (!string.IsNullOrWhiteSpace(dto.Source)) query = query.Where(a => a.Source == dto.Source);
        if (!string.IsNullOrWhiteSpace(dto.Action)) query = query.Where(a => a.Action == dto.Action);
        if (!string.IsNullOrWhiteSpace(dto.Status)) query = query.Where(a => a.Status == dto.Status);
        if (dto.ChangesOnly)
            query = query.Where(a => a.Action == "delete" || (a.Action == "update" && a.Details.Contains(" → ")));
        if (!string.IsNullOrWhiteSpace(dto.Search))
        {
            var search = dto.Search.Trim().ToLowerInvariant();
            query = query.Where(a => a.Title.ToLower().Contains(search) || a.Details.ToLower().Contains(search));
        }
        var total = await query.CountAsync(token);
        var page = await query.OrderByDescending(a => a.CreatedDate).ThenByDescending(a => a.Id)
            .Skip(offset).Take(dto.PageSize)
            .Select(a => new ActivityDto(a.Id, a.RecordId, a.Kind, a.Title, a.Source, a.Action, a.Details,
                a.CreatedDate!.Value, a.UserId, a.ParentId, a.Status)).ToArrayAsync(token);
        return new ActivityPageDto(page, total);
    }
}
