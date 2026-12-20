using Querify.Models.Planning.Dtos.Activity;

namespace Querify.Planning.Portal.Business.Activity.Abstractions;

public interface IActivityService
{
    Task<ActivityPageDto> GetAll(ActivityGetAllRequestDto dto, CancellationToken token);
    Task<Guid> Add(Guid? recordId, string kind, string title, string source, string action, string details,
        CancellationToken token, Guid? parentId = null, string status = "success");
    Task<Guid> AddNote(Guid id, string details, CancellationToken token);
}
