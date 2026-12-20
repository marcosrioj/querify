namespace Querify.Integrations.Common.Domain.Entities;

// A rotating refresh token belongs to one user. Authorized copies point to the same rotation state.
public sealed class PlanRegistration
{
    public Guid UserId { get; set; }
    public Guid Id { get; set; }
    public required string ProtectedValue { get; set; }
    public Guid Revision { get; set; }
}
