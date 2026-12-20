using System.Text.RegularExpressions;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Models.Integrations.Dtos.Mail;

namespace Querify.Integrations.Portal.Business.Mail.Google;

// Keep the secret in its own encrypted profile. Resolving an incoming notification never opens it.
internal sealed partial record GoogleClient(string Id, string Secret)
{
    public const string Key = "gmail-client";

    [GeneratedRegex(@"\A[A-Za-z0-9_-]+\.apps\.googleusercontent\.com\z")]
    private static partial Regex ClientId();

    public static GoogleClient From(GoogleSettingsRequestDto request, GoogleClient? previous)
    {
        var id = request.ClientId?.Trim();
        var secret = request.ClientSecret?.Trim();
        if (string.IsNullOrEmpty(secret) && previous?.Id == id)
            secret = previous?.Secret;
        if (id is not { Length: <= 512 } || !ClientId().IsMatch(id)
            || secret is not { Length: > 0 and <= 512 } || secret.Any(c => c is < '!' or > '~'))
            throw new ApiErrorException("invalid_google_client", 422);
        return new GoogleClient(id, secret);
    }

    public override string ToString() => nameof(GoogleClient);
}
