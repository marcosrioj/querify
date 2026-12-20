using Querify.Integrations.Portal.Business.OpenAi.Commands.CopyOpenAi;
using Querify.Integrations.Portal.Business.OpenAi.Commands.CompleteChatGpt;
using Querify.Models.Integrations.Dtos.Connection;
using Querify.Integrations.Portal.Business.OpenAi.Abstractions;
using Querify.Integrations.Portal.Business.OpenAi.Commands.AuthorizeChatGpt;
using Querify.Integrations.Portal.Business.OpenAi.Commands.ConfigureOpenAi;
using Querify.Integrations.Portal.Business.OpenAi.Commands.CreateOpenAiResponse;
using Querify.Integrations.Portal.Business.OpenAi.Commands.DisconnectChatGpt;
using Querify.Integrations.Portal.Business.OpenAi.Commands.RemovePlatformKey;
using Querify.Integrations.Portal.Business.OpenAi.Commands.SavePlatformKey;
using Querify.Integrations.Portal.Business.OpenAi.Queries.GetOpenAiStatus;
using Querify.Integrations.Portal.Business.OpenAi.Queries.ListOpenAiModels;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Telemetry;
using Querify.Models.Integrations.Dtos.OpenAi;
using MediatR;

namespace Querify.Integrations.Portal.Business.OpenAi.Service;

public sealed class OpenAiService(ISender sender) : IOpenAiService
{
    public async Task<OpenAiStatusDto> Status(CancellationToken ct)
    {
        using var activity = FeatureTelemetry.Start("OpenAi.Status");
        return await sender.Send(new GetOpenAiStatusQuery(), ct);
    }

    public async Task<OpenAiModelDto[]> Models(string provider, CancellationToken ct)
    {
        using var activity = FeatureTelemetry.Start("OpenAi.Models");
        return await sender.Send(new ListOpenAiModelsQuery(provider), ct);
    }

    public async Task<bool> Configure(OpenAiSettingsRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = FeatureTelemetry.Start("OpenAi.Configure");
        return await sender.Send(new ConfigureOpenAiCommand(request), ct);
    }

    public async Task<string> BeginChatGpt(CancellationToken ct)
    {
        using var activity = FeatureTelemetry.Start("OpenAi.AuthorizeChatGpt");
        return await sender.Send(new AuthorizeChatGptCommand(), ct);
    }

    public async Task<bool> DisconnectChatGpt(CancellationToken ct)
    {
        using var activity = FeatureTelemetry.Start("OpenAi.DisconnectChatGpt");
        return await sender.Send(new DisconnectChatGptCommand(), ct);
    }

    public async Task<bool> SavePlatformKey(OpenAiKeyRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = FeatureTelemetry.Start("OpenAi.SavePlatformKey");
        return await sender.Send(new SavePlatformKeyCommand(request), ct);
    }

    public async Task<bool> RemovePlatformKey(CancellationToken ct)
    {
        using var activity = FeatureTelemetry.Start("OpenAi.RemovePlatformKey");
        return await sender.Send(new RemovePlatformKeyCommand(), ct);
    }

    public async Task<string> Respond(OpenAiPrompt prompt, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        using var activity = FeatureTelemetry.Start("OpenAi.Respond");
        return await sender.Send(new CreateOpenAiResponseCommand(prompt), ct);
    }

    public async Task<bool> CompleteChatGpt(AuthorizationRequestDto request, CancellationToken ct)
    {
        using var activity = FeatureTelemetry.Start("OpenAi.CompleteChatGpt");
        return await sender.Send(new CompleteChatGptCommand(request), ct);
    }

    public async Task<bool> CopyOpenAi(CopyOpenAiRequestDto request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = FeatureTelemetry.Start("OpenAi.CopyOpenAi");
        return await sender.Send(new CopyOpenAiCommand(request), ct);
    }
}
