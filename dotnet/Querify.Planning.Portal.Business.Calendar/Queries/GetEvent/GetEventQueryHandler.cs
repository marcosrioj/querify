using MediatR;
using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Planning.Dtos.Calendar;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;

namespace Querify.Planning.Portal.Business.Calendar.Queries.GetEvent;

internal sealed class GetEventQueryHandler(PlanningDbContext db) : IRequestHandler<GetEventQuery, CalendarEventDto>
{
    public async Task<CalendarEventDto> Handle(GetEventQuery request, CancellationToken token)
    {
        return await EventView.Select(db.Records.AsNoTracking().Where(r => r.Kind == "event" && r.Id == request.Id))
            .FirstOrDefaultAsync(token) ?? throw new ApiErrorException("Planning record was not found.", 404);
    }
}
