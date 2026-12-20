using Querify.Models.Tenant.Enums;

namespace Querify.Common.EntityFramework.Tenant.Entities;

public class BillingWebhookInbox : ControlPlaneMessage
{
    public const int MaxExternalEventIdLength = 255;
    public const int MaxEventTypeLength = 255;
    public const int MaxSignatureLength = 512;
    public const int MaxProviderAccountIdLength = 255;

    public Guid? TenantId { get; set; }
    public BillingProviderType Provider { get; set; } = BillingProviderType.Unknown;
    public required string ExternalEventId { get; set; }
    public required string EventType { get; set; }
    public required string PayloadJson { get; set; }
    public string? Signature { get; set; }
    public bool SignatureValid { get; set; }
    public bool IsLiveMode { get; set; }
    public string? ProviderAccountId { get; set; }
    public DateTime ReceivedDateUtc { get; set; } = DateTime.UtcNow;
    public DateTime? EventCreatedAtUtc { get; set; }
}
