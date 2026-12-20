using Querify.Models.Planning.Dtos.TaskItem;
using Querify.Models.Planning.Dtos.Calendar;

namespace Querify.Planning.Portal.Business.Calendar.Abstractions;

public interface ICalendarService
{
    Task<CalendarPageDto> GetAll(CalendarGetAllRequestDto dto, CancellationToken token);
    Task<CalendarEventDto> GetById(Guid id, CancellationToken token);
    Task<Guid> Create(CalendarCreateRequestDto dto, CancellationToken token, string source = "portal",
        string? details = null, string? externalId = null);
    Task<Guid> Update(Guid id, CalendarUpdateRequestDto dto, CancellationToken token, string source = "portal",
        string? details = null);
    Task<Guid> UpdateDescription(Guid id, DescriptionUpdateRequestDto dto, CancellationToken token);
    Task<bool> Delete(Guid id, string etag, CancellationToken token, string source = "portal", string? details = null);
    Task<bool> SetCompletion(Guid id, string etag, bool completed, CancellationToken token,
        string source = "portal", string? details = null);
}
