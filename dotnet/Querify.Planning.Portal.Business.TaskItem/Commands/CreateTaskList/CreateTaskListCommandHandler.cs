using MediatR;
using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Planning.Common.Domain.Entities;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext;

namespace Querify.Planning.Portal.Business.TaskItem.Commands.CreateTaskList;

internal sealed class CreateTaskListCommandHandler(PlanningDbContext db) : IRequestHandler<CreateTaskListCommand, Guid>
{
    public async Task<Guid> Handle(CreateTaskListCommand request, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Length > 128)
            throw new ApiErrorException("Enter a valid list title.", 422);
        var title = request.Title.Trim();
        if (await db.Lists.AnyAsync(l => l.Title == title, token))
            throw new ApiErrorException("A task list with this title already exists.", 409);
        var list = new TaskList { Id = Guid.CreateVersion7(), TenantId = db.TenantId, UserId = db.UserId, Title = title };
        db.Lists.Add(list);
        await db.SaveChangesAsync(token);
        return list.Id;
    }
}
