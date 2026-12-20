using MediatR;
using Querify.Models.Planning.Dtos.TaskItem;

namespace Querify.Planning.Portal.Business.TaskItem.Commands.UpdateTask;

internal sealed record UpdateTaskCommand(Guid Id, TaskUpdateRequestDto Dto, string Source, string? Details) : IRequest<Guid>;
