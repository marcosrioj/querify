using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Models.Integrations.Constants;

namespace Querify.Integrations.Portal.Business.Mail.Sync;

internal sealed class MailStore(IntegrationVault vault, ISessionService session)
{
    public const string Key = "mail";
    public string? Push(MailState state) =>
        vault.Id(Key) is { } id ? Endpoint(state.PushOrigin, session.GetTenantId(), id) : null;

    public static string? Endpoint(string? origin, Guid tenantId, Guid id) =>
        origin == null ? null : $"{origin}/{MailRoutes.Push}/{tenantId:D}/{id:D}";

    // This URL is a public destination and OIDC audience. Never make an outbound request to it.
    public static string? NormalizeOrigin(string? input)
    {
        var value = input?.Trim();
        if (string.IsNullOrEmpty(value)) return null;
        if (value.Length > 1024 || !Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || !uri.IsWellFormedOriginalString() || uri.Scheme != Uri.UriSchemeHttps
            || uri.HostNameType != UriHostNameType.Dns || uri.IsLoopback || !uri.Host.Contains('.')
            || uri.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith('.') || uri.Port == 0
            || value.Contains('@') || !string.IsNullOrEmpty(uri.UserInfo)
            || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new ApiErrorException("invalid_google_push_origin", 422);
        var path = Uri.UnescapeDataString(uri.AbsolutePath);
        if (path.Contains("/" + MailRoutes.Base, StringComparison.OrdinalIgnoreCase) ||
            path.Contains(MailRoutes.PortalRedirect, StringComparison.OrdinalIgnoreCase))
            throw new ApiErrorException("invalid_google_push_origin", 422);
        return uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
    }

    // Replacing the profile assigns a fresh opaque URL and releases the old subscription.
    public void Reset(string? origin)
    {
        vault.Remove(Key);
        vault.Write(Key, new MailState { PushOrigin = origin });
    }

    public MailState Read() => vault.Read<MailState>(Key) ?? new MailState();

    public MailState Update(Func<MailState, MailState> change)
    {
        var state = change(Read());
        vault.Write(Key, state);
        return state;
    }
}
