using MediatR;
using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Planning.Common.Domain.Entities;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;

namespace Querify.Planning.Portal.Business.Activity.Commands.AddNote;

internal sealed class AddNoteCommandHandler(PlanningDbContext db) : IRequestHandler<AddNoteCommand, Guid>
{
    public async Task<Guid> Handle(AddNoteCommand request, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(request.Details) || request.Details.Length > 2000)
            throw new ApiErrorException("Enter a note of up to 2000 characters.", 422);
        var parent = await db.Activities.AsNoTracking().Where(a => a.Id == request.Id)
            .Select(a => new { a.Title, a.RecordId, a.Kind }).FirstOrDefaultAsync(token)
            ?? throw new ApiErrorException("Activity was not found.", 404);
        var note = new PlanningActivity
        {
            Id = Guid.CreateVersion7(), TenantId = db.TenantId, UserId = db.UserId,
            ParentId = request.Id, Title = parent.Title, RecordId = parent.RecordId, Kind = parent.Kind,
            Action = "note", Source = "portal", Details = request.Details.Trim(), Status = "success"
        };
        db.Activities.Add(note);
        await db.SaveChangesAsync(token);
        return note.Id;
    }
}
