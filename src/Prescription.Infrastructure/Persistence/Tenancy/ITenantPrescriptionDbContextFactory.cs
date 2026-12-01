namespace Prescription.Infrastructure.Persistence.Tenancy;

public interface ITenantPrescriptionDbContextFactory
{
    PrescriptionDbContext CreateDbContext(Guid tenantId);
}
