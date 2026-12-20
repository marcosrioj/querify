using Querify.Models.Integrations.Dtos.OpenAi;
using MediatR;

namespace Querify.Integrations.Portal.Business.OpenAi.Queries.GetOpenAiStatus;

internal sealed record GetOpenAiStatusQuery : IRequest<OpenAiStatusDto>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
