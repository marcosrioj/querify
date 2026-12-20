using Querify.Common.Infrastructure.Core.Services;

namespace Querify.Integrations.Portal.Business.Mail.Recording;

internal static class PrivateMailText
{
    public static string Protect(string? text) => text switch
    {
        null => "",
        { Length: > 16384 } => "[value too long]",
        _ when text.Contains('\0') || SensitiveText.ContainsCredential(text) => "[redacted]",
        _ => text
    };
}
