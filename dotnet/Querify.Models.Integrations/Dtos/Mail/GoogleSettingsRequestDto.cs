namespace Querify.Models.Integrations.Dtos.Mail;

// Omit the secret to keep it for the same client. A null origin disables push delivery.
public sealed record GoogleSettingsRequestDto(string ClientId, string? ClientSecret, string? PushOrigin)
{
    public override string ToString() => nameof(GoogleSettingsRequestDto);
}
