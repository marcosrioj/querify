using Microsoft.EntityFrameworkCore;
using Querify.Common.Infrastructure.Core.Abstractions;
using Querify.Integrations.Common.Domain.Entities;
using Querify.Integrations.Common.Persistence.IntegrationsDb.DbContext.TenantIntegrity;

namespace Querify.Integrations.Common.Persistence.IntegrationsDb.DbContext;

public sealed class IntegrationsDbContext(
    DbContextOptions<IntegrationsDbContext> options,
    ISessionService session) : Microsoft.EntityFrameworkCore.DbContext(options)
{
    internal DbSet<IntegrationProfile> Profiles => Set<IntegrationProfile>();
    internal DbSet<PlanRegistration> Registrations => Set<PlanRegistration>();
    internal Guid TenantId => session.GetTenantId();
    private Guid? userId;
    internal Guid UserId => userId ??= session.GetUserId();

    public static void ConfigurePostgres(Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure.NpgsqlDbContextOptionsBuilder options) =>
        options.MigrationsHistoryTable("__EFMigrationsHistory", "integrations");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("integrations");
        modelBuilder.Entity<PlanRegistration>(entity =>
        {
            entity.HasKey(row => new { row.UserId, row.Id });
            entity.Property(row => row.Revision).IsConcurrencyToken();
            entity.HasQueryFilter(row => row.UserId == UserId);
        });
        modelBuilder.Entity<IntegrationProfile>(entity =>
        {
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Kind).HasMaxLength(48);
            entity.HasIndex(row => new { row.TenantId, row.UserId, row.Kind }).IsUnique();
            entity.Property(row => row.PushSubscriptionKey).HasMaxLength(64);
            entity.Property(row => row.PushMailboxKey).HasMaxLength(64);
            entity.Property(row => row.PushTopicKey).HasMaxLength(64);
            entity.HasIndex(row => row.PushSubscriptionKey).IsUnique()
                .HasFilter("\"PushSubscriptionKey\" IS NOT NULL");
            entity.HasIndex(row => row.PushMailboxKey).HasFilter("\"PushMailboxKey\" IS NOT NULL");
            entity.HasQueryFilter(row => row.TenantId == TenantId && row.UserId == UserId);
            entity.Property(row => row.Revision).IsConcurrencyToken();
            entity.HasOne<PlanRegistration>().WithMany()
                .HasForeignKey(row => new { row.UserId, row.RegistrationId })
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        this.EnsureOwnership();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        this.EnsureOwnership();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}
