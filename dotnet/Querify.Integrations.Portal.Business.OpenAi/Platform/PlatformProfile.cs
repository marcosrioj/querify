namespace Querify.Integrations.Portal.Business.OpenAi.Platform;

// Encrypted tenant and owner API key and the model chosen for it. Never return the key or write it to logs.
internal sealed record PlatformProfile
{
    internal const string StorageKey = "platform";

    public string? Key { get; init; }
    public DateTimeOffset? SavedUtc { get; init; }
    public string? Model { get; init; }
    public string? Effort { get; init; }
}
