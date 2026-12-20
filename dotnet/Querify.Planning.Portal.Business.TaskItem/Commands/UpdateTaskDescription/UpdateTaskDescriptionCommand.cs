using MediatR;
using Querify.Models.Planning.Dtos.TaskItem;

namespace Querify.Planning.Portal.Business.TaskItem.Commands.UpdateTaskDescription;

internal sealed record UpdateTaskDescriptionCommand(Guid Id, DescriptionUpdateRequestDto Dto) : IRequest<Guid>;
