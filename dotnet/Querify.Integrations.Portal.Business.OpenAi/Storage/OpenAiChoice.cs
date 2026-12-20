namespace Querify.Integrations.Portal.Business.OpenAi.Storage;

// The connection every OpenAI request uses. Each workspace chooses independently.
internal sealed record OpenAiChoice
{
    internal const string StorageKey = "openai";

    public required string Provider { get; init; }
}
