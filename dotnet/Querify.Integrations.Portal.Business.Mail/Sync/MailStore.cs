using Querify.Integrations.Common.Persistence.IntegrationsDb.Storage;
using Microsoft.Extensions.Configuration;
using Querify.Common.Infrastructure.Core.Abstractions;

namespace Querify.Integrations.Portal.Business.Mail.Sync;

internal sealed class MailStore(IntegrationVault vault, IConfiguration configuration, ISessionService session)
{
    public const string Key = "mail";
    public const string BaseRoute = "api/integrations/mail";
    public const string PushRoute = "push/{tenantId:guid}/{id:guid}";
    public string? Push => vault.Id(Key) is { } id ? Endpoint(session.GetTenantId(), id) : null;

    public string? Endpoint(Guid tenantId, Guid id) =>
        Uri.TryCreate(configuration["Integrations:Google:PushOrigin"], UriKind.Absolute, out var origin)
        && origin.Scheme == "https" && !origin.IsLoopback && string.IsNullOrEmpty(origin.UserInfo)
        && origin.Query.Length == 0 && origin.Fragment.Length == 0
            ? $"{origin.GetLeftPart(UriPartial.Path).TrimEnd('/')}/{BaseRoute}/push/{tenantId:D}/{id:D}"
            : null;

    public MailState Read() => vault.Read<MailState>(Key) ?? new MailState();

    public MailState Update(Func<MailState, MailState> change)
    {
        var state = change(Read());
        vault.Write(Key, state);
        return state;
    }
}
