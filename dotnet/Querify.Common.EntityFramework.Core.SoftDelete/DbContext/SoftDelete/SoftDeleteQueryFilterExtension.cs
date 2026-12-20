using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Querify.Common.EntityFramework.Core.SoftDelete.Abstractions;

namespace Querify.Common.EntityFramework.Core.SoftDelete.DbContext.SoftDelete;

public static class SoftDeleteQueryFilterExtension
{
    public static void ApplySoftDeleteFilters(this ModelBuilder modelBuilder)
    {
        foreach (var type in modelBuilder.Model.GetEntityTypes().Select(entity => entity.ClrType)
                     .Where(typeof(ISoftDelete).IsAssignableFrom))
        {
            var row = Expression.Parameter(type, "row");
            var deleted = Expression.Property(row, nameof(ISoftDelete.IsDeleted));
            modelBuilder.Entity(type).HasQueryFilter("SoftDelete", Expression.Lambda(Expression.Not(deleted), row));
        }
    }
}
