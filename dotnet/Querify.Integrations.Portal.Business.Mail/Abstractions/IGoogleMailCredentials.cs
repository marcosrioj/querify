namespace Querify.Integrations.Portal.Business.Mail.Abstractions;

// Access to the current member's Gmail connection in this workspace.
public interface IGoogleMailCredentials
{
    string? Account();

    // True when the grant also includes Gmail management. Never requires a provider call.
    bool CanModify();

    ValueTask<GoogleMailAccess?> GetAccess(CancellationToken ct);
}
