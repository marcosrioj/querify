using Querify.Common.EntityFramework.Core.Tenant.Abstractions;

namespace Querify.Integrations.Common.Domain.Entities;

public sealed class IntegrationProfile : IMustHaveTenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public required string Kind { get; set; }
    public required string ProtectedValue { get; set; }
    public Guid Revision { get; set; }
    public Guid? RegistrationId { get; set; }

    /// <summary>Restricts a Pub/Sub subscription to a single destination without exposing the resource name.</summary>
    public string? PushSubscriptionKey { get; set; }

    /// <summary>Identifies other configured destinations for this Gmail mailbox without decrypting their grants.</summary>
    public string? PushMailboxKey { get; set; }

    /// <summary>Detects incompatible Gmail watch topics on the same mailbox.</summary>
    public string? PushTopicKey { get; set; }
}
