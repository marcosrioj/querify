using Querify.Common.EntityFramework.Core.Entities;
using Querify.Common.EntityFramework.Tenant.Enums;

namespace Querify.Common.EntityFramework.Tenant.Entities;

public abstract class ControlPlaneMessage : BaseEntity
{
    public const int MaxLastErrorLength = 2048;

    public ControlPlaneMessageStatus Status { get; set; } = ControlPlaneMessageStatus.Pending;
    public int AttemptCount { get; set; }
    public DateTime? LastAttemptDateUtc { get; set; }
    public DateTime? NextAttemptDateUtc { get; set; }
    public DateTime? ProcessedDateUtc { get; set; }
    public DateTime? LockedUntilDateUtc { get; set; }
    public Guid? ProcessingToken { get; set; }
    public string? LastError { get; set; }
}
