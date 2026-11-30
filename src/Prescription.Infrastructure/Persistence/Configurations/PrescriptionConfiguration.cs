using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using DomainPrescription = Prescription.Domain.Entities.Prescription;

namespace Prescription.Infrastructure.Persistence.Configurations;

internal sealed class PrescriptionConfiguration : IEntityTypeConfiguration<DomainPrescription>
{
    public void Configure(EntityTypeBuilder<DomainPrescription> builder)
    {
        builder.ToTable("prescriptions");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.Folio).HasColumnName("folio").HasMaxLength(32).IsRequired();
        builder.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(x => x.RecordId).HasColumnName("record_id").IsRequired();
        builder.Property(x => x.PatientId).HasColumnName("patient_id").IsRequired();
        builder.Property(x => x.EncounterId).HasColumnName("encounter_id").IsRequired();

        builder.Property(x => x.AuthorAccountId).HasColumnName("author_account_id").IsRequired();
        builder.Property(x => x.AuthorName).HasColumnName("author_name").HasMaxLength(200).IsRequired();
        builder.Property(x => x.AuthorSpecialty).HasColumnName("author_specialty").HasMaxLength(150).IsRequired();
        builder.Property(x => x.AuthorLicenseCode).HasColumnName("author_license_code").HasMaxLength(80);
        builder.Property(x => x.AuthorTitle).HasColumnName("author_title").HasMaxLength(200);

        builder.Property(x => x.PatientDisplayName).HasColumnName("patient_display_name").HasMaxLength(200).IsRequired();
        builder.Property(x => x.PatientCode).HasColumnName("patient_code").HasMaxLength(64);
        builder.Property(x => x.ClinicDisplayName).HasColumnName("clinic_display_name").HasMaxLength(200).IsRequired();

        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.GeneralInstructions).HasColumnName("general_instructions").HasMaxLength(2000).IsRequired();

        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        builder.Property(x => x.IssuedAtUtc).HasColumnName("issued_at_utc");

        builder.Property(x => x.CancelledAtUtc).HasColumnName("cancelled_at_utc");
        builder.Property(x => x.CancelledByAccountId).HasColumnName("cancelled_by_account_id");
        builder.Property(x => x.CancelledByName).HasColumnName("cancelled_by_name").HasMaxLength(200);
        builder.Property(x => x.CancellationReason).HasColumnName("cancellation_reason").HasMaxLength(500);

        builder.Property(x => x.DuplicatedFromPrescriptionId).HasColumnName("duplicated_from_prescription_id");
        builder.Property(x => x.CancelDuplicateIdempotencyKey).HasColumnName("cancel_duplicate_idempotency_key").HasMaxLength(128);

        builder.Property<uint>("xmin").IsRowVersion();

        builder.HasMany(x => x.Items)
            .WithOne()
            .HasForeignKey(i => i.PrescriptionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.AuditEvents)
            .WithOne()
            .HasForeignKey(e => e.PrescriptionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(x => x.AuditEvents).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => new { x.TenantId, x.Folio })
            .IsUnique()
            .HasDatabaseName("ux_prescriptions_tenant_folio");

        builder.HasIndex(x => new { x.TenantId, x.CancelDuplicateIdempotencyKey })
            .IsUnique()
            .HasFilter("cancel_duplicate_idempotency_key IS NOT NULL")
            .HasDatabaseName("ux_prescriptions_tenant_idempotency");

        builder.HasIndex(x => new { x.TenantId, x.RecordId, x.CreatedAtUtc })
            .HasDatabaseName("ix_prescriptions_tenant_record_created");

        builder.HasIndex(x => new { x.TenantId, x.EncounterId })
            .HasDatabaseName("ix_prescriptions_tenant_encounter");
    }
}
