namespace Querify.Models.Integrations.Dtos.Mail;

public sealed record MailSettingsRequestDto(
    string? Topic,
    string? Subscription,
    string? ServiceAccount,
    bool TriageEnabled,
    string? TaskListId,
    string Zone
);
