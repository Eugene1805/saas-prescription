using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Prescription.Domain.Entities;

namespace Prescription.Infrastructure.Persistence.Configurations;

internal sealed class PrescriptionAuditEventConfiguration : IEntityTypeConfiguration<PrescriptionAuditEvent>
{
    public void Configure(EntityTypeBuilder<PrescriptionAuditEvent> builder)
    {
        builder.ToTable("prescription_audit_events");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.PrescriptionId).HasColumnName("prescription_id").IsRequired();
        builder.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(x => x.EventType).HasColumnName("event_type").HasMaxLength(48).IsRequired();
        builder.Property(x => x.ActorAccountId).HasColumnName("actor_account_id").IsRequired();
        builder.Property(x => x.ActorName).HasColumnName("actor_name").HasMaxLength(200).IsRequired();
        builder.Property(x => x.ActorRole).HasColumnName("actor_role").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.OccurredAtUtc).HasColumnName("occurred_at_utc").IsRequired();
        builder.Property(x => x.Detail).HasColumnName("detail").HasMaxLength(600);

        builder.HasIndex(x => new { x.PrescriptionId, x.OccurredAtUtc })
            .HasDatabaseName("ix_prescription_audit_time");
    }
}
