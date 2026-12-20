using MediatR;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;
using Querify.Models.Integrations.Dtos.OpenAi;

namespace Querify.Integrations.Portal.Business.OpenAi.Commands.CopyOpenAi;

internal sealed record CopyOpenAiCommand(CopyOpenAiRequestDto Request) : IRequest<bool>, IIntegrationRequest;
