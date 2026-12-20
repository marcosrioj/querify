using Querify.Common.EntityFramework.Core.Configurations;
using Querify.Common.EntityFramework.Tenant.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Querify.Common.EntityFramework.Tenant.Configurations;

public class TenantConnectionConfiguration : BaseConfiguration<TenantConnection>
{
    public override void Configure(EntityTypeBuilder<TenantConnection> builder)
    {
        base.Configure(builder);

        builder.ToTable("TenantConnections");

        builder.Property(p => p.ConnectionString)
            .IsRequired()
            .HasMaxLength(TenantConnection.MaxConnectionStringLength);

        builder.Property(p => p.Module)
            .HasColumnName("Module")
            .IsRequired();

        builder.Property(p => p.IsCurrent)
            .IsRequired();

        builder.HasIndex(p => p.Module)
            .IsUnique()
            .HasFilter("\"IsCurrent\" AND NOT \"IsDeleted\"");
    }
}
