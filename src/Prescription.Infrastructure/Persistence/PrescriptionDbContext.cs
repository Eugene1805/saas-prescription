using Microsoft.EntityFrameworkCore;
using Prescription.Domain.Entities;
using DomainPrescription = Prescription.Domain.Entities.Prescription;

namespace Prescription.Infrastructure.Persistence;

public sealed class PrescriptionDbContext(DbContextOptions<PrescriptionDbContext> options)
    : DbContext(options)
{
    public DbSet<DomainPrescription> Prescriptions => Set<DomainPrescription>();
    public DbSet<PrescriptionItem> PrescriptionItems => Set<PrescriptionItem>();
    public DbSet<PrescriptionAuditEvent> AuditEvents => Set<PrescriptionAuditEvent>();
    public DbSet<TenantMetadataRow> TenantMetadata => Set<TenantMetadataRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("prescription");
        modelBuilder.HasSequence<long>("prescription_folio_seq", "prescription")
            .StartsAt(1)
            .IncrementsBy(1);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PrescriptionDbContext).Assembly);
    }
}
