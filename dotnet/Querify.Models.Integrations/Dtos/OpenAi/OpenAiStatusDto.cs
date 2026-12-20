namespace Querify.Models.Integrations.Dtos.OpenAi;

// Provider stays null until the user explicitly chooses a connection in this workspace.
public sealed record OpenAiStatusDto(
    string? Provider,
    bool Ready,
    string? Problem,
    ChatGptStatusDto ChatGpt,
    PlatformStatusDto Platform,
    bool ChatGptAvailable
);
