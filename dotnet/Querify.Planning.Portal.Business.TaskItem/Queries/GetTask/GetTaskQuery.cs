using MediatR;
using Querify.Models.Planning.Dtos.TaskItem;

namespace Querify.Planning.Portal.Business.TaskItem.Queries.GetTask;

internal sealed record GetTaskQuery(Guid Id) : IRequest<TaskItemDto>;
