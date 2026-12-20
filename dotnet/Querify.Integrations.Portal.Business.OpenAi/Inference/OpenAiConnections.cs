using Querify.Integrations.Portal.Business.OpenAi.ChatGpt;
using Querify.Integrations.Portal.Business.OpenAi.Platform;
using Querify.Integrations.Portal.Business.OpenAi.Storage;
using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Integrations.Constants;

namespace Querify.Integrations.Portal.Business.OpenAi.Inference;

// Resolves the selected connection, its credential and the model saved for it. Both connections send
// the same Responses request; only the credential, the catalogue and the failure codes differ.
internal sealed class OpenAiConnections(
    IntegrationVault store,
    ChatGptAccount chatgpt,
    PlatformAccount platform
)
{
    public static string Checked(string? provider) =>
        OpenAiProviders.IsValid(provider)
            ? provider!
            : throw new ApiErrorException("openai_provider_invalid", 422);

    public string? Provider() =>
        store.Read<OpenAiChoice>(OpenAiChoice.StorageKey) is { } choice ? Checked(choice.Provider) : null;

    public void Select(string provider) =>
        store.Write(OpenAiChoice.StorageKey, new OpenAiChoice { Provider = Checked(provider) });

    public async Task<OpenAiConnection> Open(string provider, CancellationToken ct) =>
        Checked(provider) == OpenAiProviders.Platform
            ? new OpenAiConnection(provider, platform.Profile().Key!)
            : new OpenAiConnection(provider, await chatgpt.AccessToken(ct));

    // The model saved for the provider, or null when none was chosen yet.
    public (string? Model, string? Effort) Saved(string provider)
    {
        if (Checked(provider) == OpenAiProviders.Platform)
        {
            var key = platform.Profile();
            return (key.Model, key.Effort);
        }
        var account = chatgpt.Profile();
        return (account.Model, account.Effort);
    }
}
