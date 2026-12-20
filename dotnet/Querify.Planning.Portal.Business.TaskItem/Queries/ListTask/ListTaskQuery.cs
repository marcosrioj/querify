using MediatR;
using Querify.Models.Planning.Dtos.TaskItem;

namespace Querify.Planning.Portal.Business.TaskItem.Queries.ListTask;

internal sealed record ListTaskQuery(TaskGetAllRequestDto Dto) : IRequest<TaskPageDto>;
