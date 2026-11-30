using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Prescription.Infrastructure.Persistence;

public sealed class PrescriptionDbContextFactory : IDesignTimeDbContextFactory<PrescriptionDbContext>
{
    public PrescriptionDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("DESIGNTIME_PRESCRIPTION_DB_CS")
            ?? "Host=127.0.0.1;Port=5448;Database=vital_prescription_design;Username=design_only;Password=design_only_placeholder";

        var builder = new DbContextOptionsBuilder<PrescriptionDbContext>();
        builder.UseNpgsql(cs, npgsql =>
            npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "prescription"));

        return new PrescriptionDbContext(builder.Options);
    }
}
