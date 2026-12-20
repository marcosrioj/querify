using MediatR;
using Querify.Models.Planning.Dtos.TaskItem;

namespace Querify.Planning.Portal.Business.Calendar.Commands.UpdateEventDescription;

internal sealed record UpdateEventDescriptionCommand(Guid Id, DescriptionUpdateRequestDto Dto) : IRequest<Guid>;
