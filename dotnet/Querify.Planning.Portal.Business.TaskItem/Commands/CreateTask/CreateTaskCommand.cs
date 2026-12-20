using MediatR;
using Querify.Models.Planning.Dtos.TaskItem;

namespace Querify.Planning.Portal.Business.TaskItem.Commands.CreateTask;

internal sealed record CreateTaskCommand(TaskCreateRequestDto Dto, string Source, string? Details, string? ExternalId) : IRequest<Guid>;
