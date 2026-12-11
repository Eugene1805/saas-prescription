using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Prescription.Application.Ports;
using Prescription.Domain.Entities;
using Prescription.Infrastructure.Persistence.Global;
using Prescription.Infrastructure.Persistence.Tenancy;
using DomainPrescription = Prescription.Domain.Entities.Prescription;

namespace Prescription.Infrastructure.Persistence;

public sealed class PrescriptionDbInitializer(
    ITenantPrescriptionDbContextFactory tenantDbContextFactory,
    ITenantDatabaseMigratorPort tenantDatabaseMigrator,
    ITenantConnectionResolver tenantConnectionResolver,
    IConfiguration configuration,
    IServiceProvider serviceProvider)
{
    public static readonly Guid NorteTenantId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    public static readonly Guid ValleTenantId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    public static readonly Guid AuroraTenantId = Guid.Parse("10000000-0000-0000-0000-000000000003");

    public static readonly Guid SuperAdminAccountId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    public static readonly Guid AdminNorteAccountId = Guid.Parse("20000000-0000-0000-0000-000000000002");
    public static readonly Guid MendozaNorteAccountId = Guid.Parse("20000000-0000-0000-0000-000000000003");
    public static readonly Guid SalazarNorteAccountId = Guid.Parse("20000000-0000-0000-0000-000000000004");
    public static readonly Guid AuxRamirezNorteAccountId = Guid.Parse("20000000-0000-0000-0000-000000000005");
    public static readonly Guid AdminValleAccountId = Guid.Parse("20000000-0000-0000-0000-000000000007");
    public static readonly Guid MendozaValleAccountId = Guid.Parse("20000000-0000-0000-0000-000000000008");

    public static readonly Guid Pat0101Id = Guid.Parse("30000000-0000-0000-0000-000000000101");
    public static readonly Guid Pat0102Id = Guid.Parse("30000000-0000-0000-0000-000000000102");
    public static readonly Guid Pat0103Id = Guid.Parse("30000000-0000-0000-0000-000000000103");
    public static readonly Guid Pat0104Id = Guid.Parse("30000000-0000-0000-0000-000000000104");
    public static readonly Guid Pat0201Id = Guid.Parse("30000000-0000-0000-0000-000000000201");

    public static readonly Guid Rec0101Id = Guid.Parse("35000000-0000-0000-0000-000000000101");
    public static readonly Guid Rec0102Id = Guid.Parse("35000000-0000-0000-0000-000000000102");
    public static readonly Guid Rec0103Id = Guid.Parse("35000000-0000-0000-0000-000000000103");
    public static readonly Guid Rec0104Id = Guid.Parse("35000000-0000-0000-0000-000000000104");
    public static readonly Guid Rec0201Id = Guid.Parse("35000000-0000-0000-0000-000000000201");

    public static readonly Guid Enc0101_1Id = Guid.Parse("40000000-0000-0000-0000-000000000101");
    public static readonly Guid Enc0101_2Id = Guid.Parse("40000000-0000-0000-0000-000000000102");
    public static readonly Guid Enc0102_1Id = Guid.Parse("40000000-0000-0000-0000-000000000103");
    public static readonly Guid Enc0104_1Id = Guid.Parse("40000000-0000-0000-0000-000000000104");
    public static readonly Guid Enc0101_InProgressId = Guid.Parse("40000000-0000-0000-0000-000000000105");
    public static readonly Guid Enc0201_1Id = Guid.Parse("40000000-0000-0000-0000-000000000201");

    public static readonly Guid SeedPrescription0101Id = Guid.Parse("90000000-0000-0000-0000-000000000101");

    public async Task InitializeConfiguredTenantsAsync(
        bool isProduction,
        CancellationToken cancellationToken = default)
    {
        var globalDb = serviceProvider.GetService<GlobalMedicationCatalogDbContext>();
        if (globalDb is not null)
        {
            await globalDb.Database.MigrateAsync(cancellationToken);
            if (!await globalDb.Medications.AnyAsync(cancellationToken))
            {
                await globalDb.Medications.AddRangeAsync(
                    GlobalMedicationCatalogSeed.CreateInitialCatalog(),
                    cancellationToken);
                await globalDb.SaveChangesAsync(cancellationToken);
            }
        }

        foreach (var tenantId in tenantConnectionResolver.ListConfiguredTenantIds())
        {
            await tenantDatabaseMigrator.EnsureMigratedAsync(tenantId, cancellationToken);
        }

        if (isProduction || !configuration.GetValue("SeedDemoData", false))
        {
            return;
        }

        if (!tenantConnectionResolver.TryResolveConnectionString(NorteTenantId, out _))
        {
            return;
        }

        await using var dbContext = tenantDbContextFactory.CreateDbContext(NorteTenantId);
        if (await dbContext.Prescriptions.AnyAsync(cancellationToken))
        {
            return;
        }

        var seedRx = DomainPrescription.ReconstituteSeed(
            SeedPrescription0101Id,
            "RX-2026-0001",
            NorteTenantId,
            Rec0101Id,
            Pat0101Id,
            Enc0101_1Id,
            MendozaNorteAccountId,
            "Dra. Sofia Mendoza",
            "Cardiologia",
            "CED-FICT-4012",
            "Medico Especialista en Cardiologia",
            "Lucia Navarro Campos",
            "PAT-0101",
            "Clinica Medica del Norte",
            [
                new PrescriptionItemDraft(
                    "Losartan 50 mg tableta",
                    "1 tableta",
                    "Cada 24 horas (manana)",
                    "30 dias",
                    "No suspender sin valoracion medica."),
            ],
            "Mantener hidratacion adecuada y acudir a control en 30 dias.",
            DateTimeOffset.Parse("2026-11-14T12:20:00-06:00", System.Globalization.CultureInfo.InvariantCulture).ToUniversalTime(),
            DateTimeOffset.Parse("2026-11-14T12:25:00-06:00", System.Globalization.CultureInfo.InvariantCulture).ToUniversalTime());

        await dbContext.Prescriptions.AddAsync(seedRx, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync(
            "SELECT setval('prescription.prescription_folio_seq', 1, true);",
            cancellationToken);
    }
}
