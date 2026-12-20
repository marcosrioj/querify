using MediatR;
using Querify.Models.QnA.Dtos.Space;

namespace Querify.QnA.Portal.Business.Space.Commands.UpdateSpaceText;

public sealed record UpdateSpaceTextCommand(Guid Id, SpaceTextUpdateRequestDto Dto) : IRequest<Guid>;
