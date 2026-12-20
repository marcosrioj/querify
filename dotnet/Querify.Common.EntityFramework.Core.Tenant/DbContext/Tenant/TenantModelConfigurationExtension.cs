using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Querify.Common.EntityFramework.Core.Tenant.Abstractions;

namespace Querify.Common.EntityFramework.Core.Tenant.DbContext.Tenant;

public static class TenantModelConfigurationExtension
{
    public static void ApplyTenantBoundaries(this ModelBuilder modelBuilder, ITenantFilterState? workspace)
    {
        foreach (var type in modelBuilder.Model.GetEntityTypes().Select(entity => entity.ClrType)
                     .Where(typeof(IMustHaveTenant).IsAssignableFrom))
        {
            var entity = modelBuilder.Entity(type);
            entity.HasIndex(nameof(IMustHaveTenant.TenantId)).HasDatabaseName($"IX_{type.Name}_TenantId");
            if (workspace == null) continue;

            var row = Expression.Parameter(type, "row");
            var tenant = Expression.Property(row, nameof(IMustHaveTenant.TenantId));
            var selected = Expression.Property(Expression.Constant(workspace, typeof(ITenantFilterState)),
                nameof(ITenantFilterState.SessionTenantId));
            entity.HasQueryFilter("Workspace", Expression.Lambda(Expression.Equal(tenant, selected), row));
        }
    }
}
