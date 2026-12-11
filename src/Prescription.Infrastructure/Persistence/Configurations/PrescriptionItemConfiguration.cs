using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Prescription.Domain.Entities;

namespace Prescription.Infrastructure.Persistence.Configurations;

internal sealed class PrescriptionItemConfiguration : IEntityTypeConfiguration<PrescriptionItem>
{
    public void Configure(EntityTypeBuilder<PrescriptionItem> builder)
    {
        builder.ToTable("prescription_items");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.PrescriptionId).HasColumnName("prescription_id").IsRequired();
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").IsRequired();
        builder.Property(x => x.MedicationCatalogId).HasColumnName("medication_catalog_id");
        builder.Property(x => x.Medication).HasColumnName("medication").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Dose).HasColumnName("dose").HasMaxLength(120).IsRequired();
        builder.Property(x => x.Frequency).HasColumnName("frequency").HasMaxLength(120).IsRequired();
        builder.Property(x => x.Duration).HasColumnName("duration").HasMaxLength(120).IsRequired();
        builder.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(500);

        builder.HasIndex(x => new { x.PrescriptionId, x.SortOrder })
            .HasDatabaseName("ix_prescription_items_order");
    }
}
