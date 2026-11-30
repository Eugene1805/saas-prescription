using Microsoft.EntityFrameworkCore;

namespace Prescription.Infrastructure.Persistence.Tenancy;

internal sealed class NpgsqlTenantPrescriptionDbContextFactory(TenantDataSourcePool dataSourcePool)
    : ITenantPrescriptionDbContextFactory
{
    public PrescriptionDbContext CreateDbContext(Guid tenantId)
    {
        var (_, dataSource) = dataSourcePool.GetConnection(tenantId);
        var optionsBuilder = new DbContextOptionsBuilder<PrescriptionDbContext>();
        optionsBuilder.UseNpgsql(dataSource, npgsql =>
            npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "prescription"));

        return new PrescriptionDbContext(optionsBuilder.Options);
    }
}
