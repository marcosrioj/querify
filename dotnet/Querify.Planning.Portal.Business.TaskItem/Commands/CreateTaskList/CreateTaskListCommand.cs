using MediatR;

namespace Querify.Planning.Portal.Business.TaskItem.Commands.CreateTaskList;

internal sealed record CreateTaskListCommand(string Title) : IRequest<Guid>;
