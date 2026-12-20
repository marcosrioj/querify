using Querify.Integrations.Portal.Business.OpenAi.ChatGpt;
using Querify.Integrations.Portal.Business.OpenAi.Inference;
using Querify.Integrations.Portal.Business.OpenAi.Platform;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Integrations.Constants;
using Querify.Models.Integrations.Dtos.OpenAi;
using MediatR;

namespace Querify.Integrations.Portal.Business.OpenAi.Queries.GetOpenAiStatus;

// Problem names the first step that keeps the selected connection from answering.
internal sealed class GetOpenAiStatusQueryHandler(
    OpenAiConnections connections,
    ChatGptAccount chatgpt,
    PlatformAccount platform
) : IRequestHandler<GetOpenAiStatusQuery, OpenAiStatusDto>
{
    public Task<OpenAiStatusDto> Handle(GetOpenAiStatusQuery query, CancellationToken ct)
    {
        var plan = chatgpt.Status();
        var key = platform.Status();
        string? provider;
        try
        {
            provider = connections.Provider();
        }
        catch (ApiErrorException)
        {
            return Task.FromResult(
                new OpenAiStatusDto(null, false, "openai_storage_unavailable", plan, key, chatgpt.Available)
            );
        }
        var problem = provider switch
        {
            null => "openai_provider_required",
            OpenAiProviders.Platform when !key.Connected => "openai_key_required",
            OpenAiProviders.Platform when key.Model == null => "openai_model_required",
            OpenAiProviders.ChatGpt when !chatgpt.Available => "chatgpt_unavailable",
            OpenAiProviders.ChatGpt when plan.SignInError == "storage" => "openai_storage_unavailable",
            OpenAiProviders.ChatGpt when !plan.Connected => "chatgpt_disconnected",
            OpenAiProviders.ChatGpt when !plan.PlanEnabled => "chatgpt_plan_disabled",
            OpenAiProviders.ChatGpt when plan.Model == null => "openai_model_required",
            _ => null
        };
        return Task.FromResult(new OpenAiStatusDto(provider, problem == null, problem, plan, key, chatgpt.Available));
    }
}
