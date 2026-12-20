namespace Querify.Common.EntityFramework.Tenant.Entities;

public class EmailOutbox : ControlPlaneMessage
{
    public const int MaxRecipientEmailLength = 320;
    public const int MaxSubjectLength = 255;

    public Guid TenantUserId { get; set; }
    public DateTime ExpiresDateUtc { get; set; }
    public required string RecipientEmail { get; set; }
    public required string Subject { get; set; }
    public required string HtmlBody { get; set; }
    public string? TextBody { get; set; }
    public DateTime QueuedDateUtc { get; set; } = DateTime.UtcNow;
}
