using Querify.Common.EntityFramework.Core.Audit.DbContext.AuditableEntity;
using Querify.Common.EntityFramework.Core.Helpers;
using Querify.Common.EntityFramework.Core.SoftDelete.DbContext.SoftDelete;
using Querify.Common.EntityFramework.Core.Tenant.Abstractions;
using Querify.Common.EntityFramework.Core.Tenant.DbContext.Tenant;
using Querify.Common.Infrastructure.Core.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Querify.Common.EntityFramework.Core;

public abstract class BaseDbContext<TContext> : DbContext, ITenantFilterState
    where TContext : DbContext
{
    private readonly ISessionService _sessionService;

    protected BaseDbContext(DbContextOptions<TContext> options, ISessionService sessionService)
        : base(options)
    {
        _sessionService = sessionService;
    }

    protected virtual bool IsWorkspaceDatabase => true;

    protected virtual IEnumerable<string> ConfigurationNamespaces => [];

    public Guid SessionTenantId => _sessionService.GetTenantId();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        OnBeforeSaveChangesRules();
        this.ApplySoftDeleteRules();
        this.ApplyAuditRules(ResolveUserId());
        NormalizeTrackedDateTimesToUtc();
        OnBeforeSaveChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        OnBeforeSaveChangesRules();
        this.ApplySoftDeleteRules();
        this.ApplyAuditRules(ResolveUserId());
        NormalizeTrackedDateTimesToUtc();
        OnBeforeSaveChanges();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return SaveChangesAsync(acceptAllChangesOnSuccess: true, cancellationToken);
    }

    protected virtual void OnBeforeSaveChanges()
    {
    }

    protected virtual void OnBeforeSaveChangesRules()
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var configurationLoader = new EfConfigurationLoader<TContext>();
        foreach (var configurationNamespace in ConfigurationNamespaces)
        {
            configurationLoader.LoadFromNameSpace(modelBuilder, configurationNamespace);
        }

        modelBuilder.ApplySoftDeleteFilters();
        modelBuilder.ApplyTenantBoundaries(IsWorkspaceDatabase ? this : null);
    }

    private void NormalizeTrackedDateTimesToUtc()
    {
        foreach (var entry in ChangeTracker.Entries()
                     .Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            foreach (var property in entry.Properties)
            {
                if (property.Metadata.ClrType != typeof(DateTime) &&
                    property.Metadata.ClrType != typeof(DateTime?))
                {
                    continue;
                }

                if (property.CurrentValue is DateTime currentValue)
                {
                    property.CurrentValue = NormalizeDateTimeToUtc(currentValue);
                }
            }
        }
    }

    private static DateTime NormalizeDateTimeToUtc(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }

    private string? ResolveUserId()
    {
        var userId = _sessionService.GetUserId();
        return userId == Guid.Empty ? null : userId.ToString();
    }
}
