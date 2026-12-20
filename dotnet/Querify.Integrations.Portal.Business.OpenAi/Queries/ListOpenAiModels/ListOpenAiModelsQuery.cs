using Querify.Models.Integrations.Dtos.OpenAi;
using MediatR;

namespace Querify.Integrations.Portal.Business.OpenAi.Queries.ListOpenAiModels;

internal sealed record ListOpenAiModelsQuery(string Provider) : IRequest<OpenAiModelDto[]>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
