using Querify.Common.EntityFramework.Core.Tenant.Abstractions;
using Querify.Common.EntityFramework.Core.Entities;

namespace Querify.Planning.Common.Domain.Entities;

public sealed class PlanningRecord : BaseEntity, IMustHaveTenant
{
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public required string Kind { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public Guid Revision { get; set; }
    public string? ExternalId { get; set; }
    public Guid? SeriesId { get; set; }
    public string? ScheduleJson { get; set; }
    public DateOnly? OccurrenceDate { get; set; }
    public string Recurrence { get; set; } = "none";
    public DateOnly? DueDate { get; set; }
    public DateTime? CompletedUtc { get; set; }
    public Guid? ListId { get; set; }
    public Guid? ParentId { get; set; }
    public DateOnly? Deadline { get; set; }
    public DateOnly? AgendaDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public DateTime? StartUtc { get; set; }
    public DateTime? EndUtc { get; set; }
    public string Zone { get; set; } = "UTC";
    public string Location { get; set; } = "";
    public string Visibility { get; set; } = "default";
    public string Transparency { get; set; } = "opaque";
    public string? ColorId { get; set; }
    public string ReminderMode { get; set; } = "default";
    public string RemindersJson { get; set; } = "[]";
}
