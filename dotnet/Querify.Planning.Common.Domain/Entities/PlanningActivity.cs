using Querify.Common.EntityFramework.Core.Tenant.Abstractions;
using Querify.Common.EntityFramework.Core.Entities;

namespace Querify.Planning.Common.Domain.Entities;

public sealed class PlanningActivity : BaseEntity, IMustHaveTenant
{
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public Guid? ParentId { get; set; }
    public Guid? RecordId { get; set; }
    public required string Kind { get; set; }
    public required string Title { get; set; }
    public required string Source { get; set; }
    public required string Action { get; set; }
    public required string Details { get; set; }
    public required string Status { get; set; }
}
