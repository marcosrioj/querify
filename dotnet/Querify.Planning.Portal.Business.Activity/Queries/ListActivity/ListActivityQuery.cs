using MediatR;
using Querify.Models.Planning.Dtos.Activity;

namespace Querify.Planning.Portal.Business.Activity.Queries.ListActivity;

internal sealed record ListActivityQuery(ActivityGetAllRequestDto Dto) : IRequest<ActivityPageDto>;
