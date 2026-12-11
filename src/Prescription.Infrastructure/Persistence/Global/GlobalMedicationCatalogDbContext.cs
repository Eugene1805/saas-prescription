using Microsoft.EntityFrameworkCore;
using Prescription.Domain.Entities;

namespace Prescription.Infrastructure.Persistence.Global;

public sealed class GlobalMedicationCatalogDbContext(
    DbContextOptions<GlobalMedicationCatalogDbContext> options) : DbContext(options)
{
    public const string SchemaName = "prescription_global";
    public const string MigrationsHistoryTableName = "__ef_migrations_history";

    public DbSet<GlobalMedication> Medications => Set<GlobalMedication>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(SchemaName);

        modelBuilder.Entity<GlobalMedication>(builder =>
        {
            builder.ToTable("medications");

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(40).IsRequired();
            builder.Property(x => x.GenericName).HasColumnName("generic_name").HasMaxLength(150).IsRequired();
            builder.Property(x => x.CommercialName).HasColumnName("commercial_name").HasMaxLength(150);
            builder.Property(x => x.Presentation).HasColumnName("presentation").HasMaxLength(120).IsRequired();
            builder.Property(x => x.DisplayName).HasColumnName("display_name").HasMaxLength(200).IsRequired();
            builder.Property(x => x.AdministrationRoute).HasColumnName("administration_route").HasMaxLength(60).IsRequired();
            builder.Property(x => x.SuggestedDose).HasColumnName("suggested_dose").HasMaxLength(120).IsRequired();
            builder.Property(x => x.SuggestedFrequency).HasColumnName("suggested_frequency").HasMaxLength(120).IsRequired();
            builder.Property(x => x.SuggestedDuration).HasColumnName("suggested_duration").HasMaxLength(120).IsRequired();
            builder.Property(x => x.Active).HasColumnName("active").IsRequired();
            builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();

            builder.HasIndex(x => x.Code)
                .IsUnique()
                .HasDatabaseName("uq_global_medications_code");

            builder.HasIndex(x => x.GenericName)
                .HasDatabaseName("ix_global_medications_generic_name");

            builder.HasIndex(x => x.DisplayName)
                .HasDatabaseName("ix_global_medications_display_name");
        });
    }
}
