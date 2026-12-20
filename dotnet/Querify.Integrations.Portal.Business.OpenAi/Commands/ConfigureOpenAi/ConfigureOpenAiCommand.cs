using Querify.Models.Integrations.Dtos.OpenAi;
using MediatR;

namespace Querify.Integrations.Portal.Business.OpenAi.Commands.ConfigureOpenAi;

internal sealed record ConfigureOpenAiCommand(OpenAiSettingsRequestDto Request) : IRequest<bool>, Querify.Integrations.Common.Persistence.IntegrationsDb.Storage.IIntegrationRequest;
