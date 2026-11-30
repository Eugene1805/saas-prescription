using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using Xunit;

namespace Prescription.IntegrationTests;

public sealed class MultiPostgresFixture : IAsyncLifetime
{
    public static readonly Guid ClinicAId = Guid.Parse("10000000-0000-0000-0000-0000000000a1");
    public static readonly Guid ClinicBId = Guid.Parse("10000000-0000-0000-0000-0000000000b2");
    public static readonly Guid ClinicSuspendedId = Guid.Parse("10000000-0000-0000-0000-0000000000d4");
    public static readonly Guid ClinicUnconfiguredId = Guid.Parse("10000000-0000-0000-0000-0000000000c3");

    public static readonly Guid SuperAdminId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    public static readonly Guid AdminAId = Guid.Parse("20000000-0000-0000-0000-000000000a01");
    public static readonly Guid SpecA1Id = Guid.Parse("20000000-0000-0000-0000-000000000a02");
    public static readonly Guid SpecA2Id = Guid.Parse("20000000-0000-0000-0000-000000000a03");
    public static readonly Guid AuxAId = Guid.Parse("20000000-0000-0000-0000-000000000a04");
    public static readonly Guid SpecB1Id = Guid.Parse("20000000-0000-0000-0000-000000000b02");
    public static readonly Guid SpecSuspendedId = Guid.Parse("20000000-0000-0000-0000-000000000d02");
    public static readonly Guid SpecUnconfiguredId = Guid.Parse("20000000-0000-0000-0000-000000000c02");

    public static readonly Guid PatAId = Guid.Parse("30000000-0000-0000-0000-000000000a01");
    public static readonly Guid RecAId = Guid.Parse("35000000-0000-0000-0000-000000000a01");
    public static readonly Guid EncAId = Guid.Parse("40000000-0000-0000-0000-000000000a01");

    public static readonly Guid PatBId = Guid.Parse("30000000-0000-0000-0000-000000000b01");
    public static readonly Guid RecBId = Guid.Parse("35000000-0000-0000-0000-000000000b01");
    public static readonly Guid EncBId = Guid.Parse("40000000-0000-0000-0000-000000000b01");

    public static readonly string JwtPrivateKeyPem;
    public static readonly string JwtPublicKeyPem;

    static MultiPostgresFixture()
    {
        using var rsa = RSA.Create(2048);
        JwtPrivateKeyPem = rsa.ExportPkcs8PrivateKeyPem();
        JwtPublicKeyPem = rsa.ExportSubjectPublicKeyInfoPem();
    }

    private readonly List<PostgreSqlContainer> _containers = [];

    public string TenantADbConnectionString { get; private set; } = string.Empty;
    public string TenantBDbConnectionString { get; private set; } = string.Empty;

    public async ValueTask InitializeAsync()
    {
        var extA = Environment.GetEnvironmentVariable("TEST_TENANT_A_DB_CS");
        var extB = Environment.GetEnvironmentVariable("TEST_TENANT_B_DB_CS");

        if (!string.IsNullOrWhiteSpace(extA) && !string.IsNullOrWhiteSpace(extB))
        {
            TenantADbConnectionString = extA;
            TenantBDbConnectionString = extB;
            return;
        }

        var containerA = BuildPostgres("prescription_alfa", "alfa_u", "alfa_p");
        var containerB = BuildPostgres("prescription_beta", "beta_u", "beta_p");

        _containers.AddRange([containerA, containerB]);
        await Task.WhenAll(_containers.Select(c => c.StartAsync()));

        TenantADbConnectionString = containerA.GetConnectionString();
        TenantBDbConnectionString = containerB.GetConnectionString();
    }

    public WebApplicationFactory<Program> CreateFactory()
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");

            var settings = new Dictionary<string, string?>
            {
                [$"TenantDatabases:Connections:{ClinicAId}"] = TenantADbConnectionString,
                [$"TenantDatabases:Connections:{ClinicBId}"] = TenantBDbConnectionString,
                ["Jwt:Issuer"] = "saas-identity",
                ["Jwt:Audience"] = "vital-saas",
                ["Jwt:PublicKeyPem"] = JwtPublicKeyPem,
                ["Platform:Mode"] = "Local",
                ["PrescriptionAuthority:Mode"] = "Local",
                ["ClinicalAccess:Mode"] = "Local",
                ["SeedDemoData"] = "false",
                ["OpenApi:Enabled"] = "false",

                ["Platform:Tenants:0:TenantId"] = ClinicAId.ToString(),
                ["Platform:Tenants:0:State"] = "ACTIVA",
                ["Platform:Tenants:1:TenantId"] = ClinicBId.ToString(),
                ["Platform:Tenants:1:State"] = "ACTIVA",
                ["Platform:Tenants:2:TenantId"] = ClinicSuspendedId.ToString(),
                ["Platform:Tenants:2:State"] = "SUSPENDIDA",
                ["Platform:Tenants:3:TenantId"] = ClinicUnconfiguredId.ToString(),
                ["Platform:Tenants:3:State"] = "ACTIVA",

                ["PrescriptionAuthority:Specialists:0:TenantId"] = ClinicAId.ToString(),
                ["PrescriptionAuthority:Specialists:0:AccountId"] = SpecA1Id.ToString(),
                ["PrescriptionAuthority:Specialists:0:Active"] = "true",
                ["PrescriptionAuthority:Specialists:0:CanPrescribe"] = "true",
                ["PrescriptionAuthority:Specialists:0:LicenseCode"] = "CED-FICT-A1",
                ["PrescriptionAuthority:Specialists:0:Title"] = "Medico Cardiologo",
                ["PrescriptionAuthority:Specialists:0:Specialty"] = "Cardiologia",

                ["PrescriptionAuthority:Specialists:1:TenantId"] = ClinicAId.ToString(),
                ["PrescriptionAuthority:Specialists:1:AccountId"] = SpecA2Id.ToString(),
                ["PrescriptionAuthority:Specialists:1:Active"] = "true",
                ["PrescriptionAuthority:Specialists:1:CanPrescribe"] = "false",
                ["PrescriptionAuthority:Specialists:1:Specialty"] = "Medicina General",

                ["PrescriptionAuthority:Specialists:2:TenantId"] = ClinicBId.ToString(),
                ["PrescriptionAuthority:Specialists:2:AccountId"] = SpecB1Id.ToString(),
                ["PrescriptionAuthority:Specialists:2:Active"] = "true",
                ["PrescriptionAuthority:Specialists:2:CanPrescribe"] = "true",
                ["PrescriptionAuthority:Specialists:2:LicenseCode"] = "CED-FICT-B1",
                ["PrescriptionAuthority:Specialists:2:Title"] = "Medico Internista",
                ["PrescriptionAuthority:Specialists:2:Specialty"] = "Medicina Interna",

                ["PrescriptionAuthority:Specialists:3:TenantId"] = ClinicUnconfiguredId.ToString(),
                ["PrescriptionAuthority:Specialists:3:AccountId"] = SpecUnconfiguredId.ToString(),
                ["PrescriptionAuthority:Specialists:3:Active"] = "true",
                ["PrescriptionAuthority:Specialists:3:CanPrescribe"] = "true",
                ["PrescriptionAuthority:Specialists:3:LicenseCode"] = "CED-FICT-C1",
                ["PrescriptionAuthority:Specialists:3:Specialty"] = "Pediatria",

                ["ClinicalAccess:Patients:0:PatientId"] = PatAId.ToString(),
                ["ClinicalAccess:Patients:0:TenantId"] = ClinicAId.ToString(),
                ["ClinicalAccess:Patients:0:RecordId"] = RecAId.ToString(),
                ["ClinicalAccess:Patients:0:PrimarySpecialistId"] = SpecA1Id.ToString(),
                ["ClinicalAccess:Patients:0:TreatingSpecialistIds:0"] = SpecA2Id.ToString(),
                ["ClinicalAccess:Patients:0:FullName"] = "Paciente Alfa Demo",
                ["ClinicalAccess:Patients:0:PatientCode"] = "PAT-A1",
                ["ClinicalAccess:Patients:0:ClinicDisplayName"] = "Clinica Alfa",

                ["ClinicalAccess:Patients:1:PatientId"] = PatBId.ToString(),
                ["ClinicalAccess:Patients:1:TenantId"] = ClinicBId.ToString(),
                ["ClinicalAccess:Patients:1:RecordId"] = RecBId.ToString(),
                ["ClinicalAccess:Patients:1:PrimarySpecialistId"] = SpecB1Id.ToString(),
                ["ClinicalAccess:Patients:1:FullName"] = "Paciente Beta Demo",
                ["ClinicalAccess:Patients:1:PatientCode"] = "PAT-B1",
                ["ClinicalAccess:Patients:1:ClinicDisplayName"] = "Clinica Beta",

                ["ClinicalAccess:Encounters:0:EncounterId"] = EncAId.ToString(),
                ["ClinicalAccess:Encounters:0:TenantId"] = ClinicAId.ToString(),
                ["ClinicalAccess:Encounters:0:PatientId"] = PatAId.ToString(),
                ["ClinicalAccess:Encounters:0:RecordId"] = RecAId.ToString(),

                ["ClinicalAccess:Encounters:1:EncounterId"] = EncBId.ToString(),
                ["ClinicalAccess:Encounters:1:TenantId"] = ClinicBId.ToString(),
                ["ClinicalAccess:Encounters:1:PatientId"] = PatBId.ToString(),
                ["ClinicalAccess:Encounters:1:RecordId"] = RecBId.ToString(),
            };

            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }
        });
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var container in _containers)
        {
            await container.DisposeAsync();
        }
    }

    private static PostgreSqlContainer BuildPostgres(string db, string user, string pass) =>
        new PostgreSqlBuilder("postgres:17-alpine")
            .WithDatabase(db)
            .WithUsername(user)
            .WithPassword(pass)
            .Build();
}
