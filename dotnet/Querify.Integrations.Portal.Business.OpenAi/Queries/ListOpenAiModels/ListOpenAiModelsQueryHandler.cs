using Querify.Integrations.Portal.Business.OpenAi.Inference;
using Querify.Models.Integrations.Dtos.OpenAi;
using MediatR;

namespace Querify.Integrations.Portal.Business.OpenAi.Queries.ListOpenAiModels;

internal sealed class ListOpenAiModelsQueryHandler(OpenAiConnections connections, OpenAiCatalog catalog)
    : IRequestHandler<ListOpenAiModelsQuery, OpenAiModelDto[]>
{
    public async Task<OpenAiModelDto[]> Handle(ListOpenAiModelsQuery query, CancellationToken ct) =>
        await catalog.List(await connections.Open(query.Provider, ct), ct);
}
