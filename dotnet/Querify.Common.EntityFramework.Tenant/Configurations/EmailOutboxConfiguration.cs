using Querify.Common.EntityFramework.Core.Configurations;
using Querify.Common.EntityFramework.Tenant.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Querify.Common.EntityFramework.Tenant.Configurations;

public sealed class EmailOutboxConfiguration : BaseConfiguration<EmailOutbox>
{
    public override void Configure(EntityTypeBuilder<EmailOutbox> builder)
    {
        base.Configure(builder);

        builder.ToTable("EmailOutboxes");

        builder.HasOne<TenantUser>()
            .WithMany()
            .HasForeignKey(entry => entry.TenantUserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(entry => entry.ProcessingToken).IsConcurrencyToken();

        builder.Property(entry => entry.RecipientEmail)
            .IsRequired()
            .HasMaxLength(EmailOutbox.MaxRecipientEmailLength);

        builder.Property(entry => entry.Subject)
            .IsRequired()
            .HasMaxLength(EmailOutbox.MaxSubjectLength);

        builder.Property(entry => entry.HtmlBody)
            .IsRequired()
            .HasColumnType("text");

        builder.Property(entry => entry.TextBody)
            .HasColumnType("text");

        builder.Property(entry => entry.Status)
            .IsRequired();

        builder.Property(entry => entry.AttemptCount)
            .IsRequired();

        builder.Property(entry => entry.QueuedDateUtc)
            .IsRequired();

        builder.Property(entry => entry.LastError)
            .HasMaxLength(EmailOutbox.MaxLastErrorLength);

        builder.HasIndex(entry => new { entry.Status, entry.NextAttemptDateUtc, entry.LockedUntilDateUtc })
            .HasDatabaseName("IX_EmailOutbox_Status_NextAttempt_LockedUntil");

        builder.HasIndex(entry => entry.QueuedDateUtc)
            .HasDatabaseName("IX_EmailOutbox_QueuedDateUtc");
    }
}
