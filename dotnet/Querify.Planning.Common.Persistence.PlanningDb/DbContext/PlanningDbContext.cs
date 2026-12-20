using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Querify.Common.EntityFramework.Core;
using Querify.Common.EntityFramework.Core.AutoHistory.DbContext.AutoHistory;
using Querify.Common.Infrastructure.ApiErrorHandling.Exception;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Planning.Common.Domain.Entities;
using Querify.Planning.Common.Persistence.PlanningDb.DbContext.TenantIntegrity;

namespace Querify.Planning.Common.Persistence.PlanningDb.DbContext;

public sealed class PlanningDbContext(
    DbContextOptions<PlanningDbContext> options,
    ISessionService session)
    : BaseDbContext<PlanningDbContext>(options, session)
{
    public DbSet<PlanningRecord> Records => Set<PlanningRecord>();
    public DbSet<PlanningActivity> Activities => Set<PlanningActivity>();
    public DbSet<TaskList> Lists => Set<TaskList>();
    private readonly Lazy<Guid> _user = new(session.GetUserId);
    public Guid UserId => _user.Value is var id && id != Guid.Empty
        ? id : throw new ApiErrorException("A signed-in user is required.", 401);
    public Guid TenantId => SessionTenantId is Guid id && id != Guid.Empty
        ? id : throw new ApiErrorException("A workspace is required.", 403);

    public static void ConfigurePostgres(Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure.NpgsqlDbContextOptionsBuilder options) =>
        options.MigrationsHistoryTable("__EFMigrationsHistory", "planning");

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema("planning");
        model.EnableAutoHistory();
        model.Entity<PlanningRecord>(b =>
        {
            b.HasQueryFilter("Owner", r => r.UserId == UserId);
            b.Property(r => r.Revision).IsConcurrencyToken();
            // SQLite drops DateTime.Kind. Keep UTC instants independent of the server's local offset.
            var utc = new ValueConverter<DateTime, DateTime>(
                value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
            b.Property(r => r.StartUtc).HasConversion(utc);
            b.Property(r => r.EndUtc).HasConversion(utc);
            b.Property(r => r.UpdatedDate).HasConversion(utc);
            b.Property(r => r.CompletedUtc).HasConversion(utc);
            b.Property(r => r.Title).HasMaxLength(1024);
            b.Property(r => r.Description).HasMaxLength(8192);
            b.HasIndex(r => new { r.TenantId, r.UserId, r.ExternalId }).IsUnique()
                .HasFilter("\"ExternalId\" IS NOT NULL");
            b.HasIndex(r => new { r.TenantId, r.UserId, r.Kind, r.AgendaDate });
            b.HasIndex(r => new { r.TenantId, r.UserId, r.Kind, r.StartUtc });
            b.HasIndex(r => new { r.TenantId, r.UserId, r.Kind, r.Deadline });
            b.HasIndex(r => new { r.TenantId, r.UserId, r.Kind, r.UpdatedDate });
            b.HasIndex(r => new { r.TenantId, r.UserId, r.SeriesId, r.DueDate });
            b.HasIndex(r => new { r.TenantId, r.UserId, r.SeriesId, r.OccurrenceDate })
                .IsUnique().HasDatabaseName("UX_Planning_Occurrence").HasFilter("\"SeriesId\" IS NOT NULL");
            b.HasIndex(r => new { r.TenantId, r.UserId, r.Kind, r.OccurrenceDate })
                .HasFilter("\"ScheduleJson\" IS NOT NULL");
            b.HasOne<TaskList>().WithMany().HasForeignKey(r => new { r.TenantId, r.UserId, r.ListId })
                .HasPrincipalKey(l => new { l.TenantId, l.UserId, l.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<PlanningRecord>().WithMany().HasForeignKey(r => new { r.TenantId, r.UserId, r.ParentId })
                .HasPrincipalKey(r => new { r.TenantId, r.UserId, r.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<TaskList>(b =>
        {
            b.HasQueryFilter("Owner", l => l.UserId == UserId);
            b.HasIndex(l => new { l.TenantId, l.UserId, l.Title }).IsUnique();
        });
        model.Entity<PlanningActivity>(b =>
        {
            b.HasQueryFilter("Owner", a => a.UserId == UserId);
            b.HasIndex(a => new { a.TenantId, a.UserId, a.CreatedDate });
            b.HasIndex(a => new { a.TenantId, a.UserId, a.RecordId, a.CreatedDate });
            b.HasIndex(a => new { a.TenantId, a.UserId, a.Source, a.Action, a.Status });
            b.HasOne<PlanningActivity>().WithMany().HasForeignKey(a => new { a.TenantId, a.UserId, a.ParentId })
                .HasPrincipalKey(a => new { a.TenantId, a.UserId, a.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        base.OnModelCreating(model);
    }

    protected override void OnBeforeSaveChangesRules()
    {
        this.EnsureRecordTenantIntegrity();
        this.EnsureActivityTenantIntegrity();
        foreach (var entry in ChangeTracker.Entries<TaskList>().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
            this.EnsureOwner(entry.Entity.TenantId, entry.Entity.UserId);
    }

    internal bool IsProjectingOccurrences { get; set; }

    protected override void OnBeforeSaveChanges()
    {
        // A projected date is derived from the recorded creation, not another user action.
        if (!IsProjectingOccurrences) this.EnsureAutoHistory();
    }
}
