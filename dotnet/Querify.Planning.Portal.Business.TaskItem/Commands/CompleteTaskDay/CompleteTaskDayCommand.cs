using MediatR;
using Querify.Models.Planning.Dtos.TaskItem;

namespace Querify.Planning.Portal.Business.TaskItem.Commands.CompleteTaskDay;

internal sealed record CompleteTaskDayCommand(Guid Id, TaskDayRequestDto Dto, string Source, string? Details) : IRequest<bool>;
