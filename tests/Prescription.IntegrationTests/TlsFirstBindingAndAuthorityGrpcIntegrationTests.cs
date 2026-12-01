using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Prescription.Application.Ports;
using Prescription.Infrastructure;
using Prescription.Infrastructure.Persistence.Tenancy;
using Prescription.Infrastructure.Security;
using Saas.Contracts.IdentityDirectory.V1;
using Testcontainers.PostgreSql;
using Xunit;
using SysDirectory = System.IO.Directory;

namespace Prescription.IntegrationTests;

public sealed class TlsFirstBindingAndAuthorityGrpcIntegrationTests
{
    private const string ServiceKey = "RxDirectoryServiceKey_AtLeast32B!";

    private sealed class StaticOptionsMonitor(TenantDatabasesOptions currentValue)
        : IOptionsMonitor<TenantDatabasesOptions>
    {
        public TenantDatabasesOptions CurrentValue => currentValue;
        public TenantDatabasesOptions Get(string? name) => currentValue;
        public IDisposable? OnChange(Action<TenantDatabasesOptions, string?> listener) => null;
    }

    private sealed class StubIdentityDirectoryService(
        string expectedServiceKey,
        Func<GetSpecialistRequest, Task<GetSpecialistResponse>> handler)
        : IdentityDirectoryService.IdentityDirectoryServiceBase
    {
        public override Task<GetSpecialistResponse> GetSpecialist(
            GetSpecialistRequest request,
            ServerCallContext context)
        {
            var values = context.RequestHeaders
                .Where(h => string.Equals(h.Key, "x-internal-service-key", StringComparison.OrdinalIgnoreCase))
                .Select(h => h.Value)
                .ToArray();

            if (values.Length != 1 || !string.Equals(values[0], expectedServiceKey, StringComparison.Ordinal))
            {
                throw new RpcException(new Status(StatusCode.Unauthenticated, "Credencial de servicio invalida."));
            }

            return handler(request);
        }
    }

    [Fact]
    public async Task PostgreSqlTlsVerifyFullAndAtomicTenantMetadataBinding_EnforcesTrustIsolationAndPartialState()
    {
        var ct = TestContext.Current.CancellationToken;
        var tempDir = Path.Combine(Path.GetTempPath(), $"vital-rx-pg-tls-{Guid.NewGuid():N}");
        SysDirectory.CreateDirectory(tempDir);

        try
        {
            var (caCert, caKey) = TlsTestPkiHelper.CreateCertificateAuthority("CN=Vital Prescription Test PG CA");
            var (wrongCaCert, _) = TlsTestPkiHelper.CreateCertificateAuthority("CN=Vital Prescription Wrong PG CA");
            using var _1 = caCert;
            using var _2 = caKey;
            using var _3 = wrongCaCert;

            var (pgCertPem, pgKeyPem) = TlsTestPkiHelper.CreateSignedServerCertificate(
                "localhost",
                caCert,
                caKey,
                ["localhost", "host.docker.internal"],
                [IPAddress.Loopback]);

            var goodCaPath = Path.Combine(tempDir, "ca.crt");
            var wrongCaPath = Path.Combine(tempDir, "wrong-ca.crt");
            TlsTestPkiHelper.WriteAsciiFile(goodCaPath, caCert.ExportCertificatePem());
            TlsTestPkiHelper.WriteAsciiFile(wrongCaPath, wrongCaCert.ExportCertificatePem());

            const string dbName = "prescription";
            const string dbUser = "prescription_owner";
            const string dbPass = "RxTlsPass!1";

            await using var pgContainer = TlsTestPkiHelper.BuildTlsPostgresContainer(
                dbName,
                dbUser,
                dbPass,
                pgCertPem,
                pgKeyPem);
            await pgContainer.StartAsync(ct);

            var host = pgContainer.Hostname;
            var port = pgContainer.GetMappedPublicPort(5432);
            var tenantA = Guid.Parse("10000000-0000-0000-0000-000000000101");
            var tenantB = Guid.Parse("10000000-0000-0000-0000-000000000202");

            var baseConnStr = $"Host={host};Port={port};Database={dbName};Username={dbUser};Password={dbPass};SslMode=Require;Timeout=5;Command Timeout=15";

            // 1. Wrong CA fails VerifyFull TLS handshake.
            var wrongMonitor = new StaticOptionsMonitor(new TenantDatabasesOptions
            {
                RequireVerifyFull = true,
                TrustDirectory = tempDir,
                CommonCaFileName = "wrong-ca.crt",
                Connections = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    [tenantA.ToString("D")] = baseConnStr,
                },
            });
            var wrongResolver = new TenantConnectionResolver(wrongMonitor, new PostgreSqlTlsTrustResolver(wrongMonitor));
            Assert.True(wrongResolver.TryResolveConnectionString(tenantA, out var wrongVerifiedCs));
            await using (var wrongConn = new NpgsqlConnection(wrongVerifiedCs))
            {
                await Assert.ThrowsAsync<NpgsqlException>(() => wrongConn.OpenAsync(ct));
            }

            // 2. Trusted CA passes VerifyFull + migrates atomically with prescription.tenant_metadata and folio sequence.
            var goodOptions = new TenantDatabasesOptions
            {
                RequireVerifyFull = true,
                TrustDirectory = tempDir,
                CommonCaFileName = "ca.crt",
                PreparationLockTimeoutSeconds = 10,
                Connections = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    [tenantA.ToString("D")] = baseConnStr,
                    [tenantB.ToString("D")] = baseConnStr,
                },
            };
            var goodMonitor = new StaticOptionsMonitor(goodOptions);
            var goodResolver = new TenantConnectionResolver(goodMonitor, new PostgreSqlTlsTrustResolver(goodMonitor));
            await using var pool = new TenantDataSourcePool(goodResolver);
            var factory = new NpgsqlTenantPrescriptionDbContextFactory(pool);
            var migrator = new EfTenantDatabaseMigrator(
                pool,
                factory,
                Options.Create(goodOptions),
                new SystemClockAdapter());

            await migrator.EnsureMigratedAsync(tenantA, ct);
            await migrator.VerifyBoundTenantAsync(tenantA, ct);

            await using (var verifyDb = factory.CreateDbContext(tenantA))
            {
                Assert.False(verifyDb.Database.HasPendingModelChanges());
                var metadata = await verifyDb.TenantMetadata.SingleAsync(ct);
                Assert.Equal(tenantA, metadata.TenantId);
            }

            // 3. Cross-tenant verification rejects with TENANT_IDENTITY_MISMATCH.
            var mismatchEx = await Assert.ThrowsAsync<TenantDatabaseUnavailableException>(
                () => migrator.VerifyBoundTenantAsync(tenantB, ct));
            Assert.Equal("TENANT_IDENTITY_MISMATCH", mismatchEx.ErrorCode);

            var ensureMismatchEx = await Assert.ThrowsAsync<TenantDatabaseUnavailableException>(
                () => migrator.EnsureMigratedAsync(tenantB, ct));
            Assert.Equal("TENANT_IDENTITY_MISMATCH", ensureMismatchEx.ErrorCode);

            // 4. Foreign schema/table rejected cleanly.
            await using var foreignPg = new PostgreSqlBuilder("postgres:17-alpine")
                .WithDatabase(dbName)
                .WithUsername(dbUser)
                .WithPassword(dbPass)
                .Build();
            await foreignPg.StartAsync(ct);

            await using (var foreignConn = new NpgsqlConnection(foreignPg.GetConnectionString()))
            {
                await foreignConn.OpenAsync(ct);
                await using var cmd = new NpgsqlCommand("CREATE TABLE public.stray_table (id int primary key);", foreignConn);
                await cmd.ExecuteNonQueryAsync(ct);
            }

            var foreignOpts = new TenantDatabasesOptions
            {
                RequireVerifyFull = false,
                Connections = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    [tenantA.ToString("D")] = foreignPg.GetConnectionString(),
                },
            };
            var foreignMon = new StaticOptionsMonitor(foreignOpts);
            await using var foreignPool = new TenantDataSourcePool(new TenantConnectionResolver(foreignMon));
            var foreignMigrator = new EfTenantDatabaseMigrator(
                foreignPool,
                new NpgsqlTenantPrescriptionDbContextFactory(foreignPool),
                Options.Create(foreignOpts),
                new SystemClockAdapter());

            var foreignEx = await Assert.ThrowsAsync<TenantDatabaseUnavailableException>(
                () => foreignMigrator.EnsureMigratedAsync(tenantA, ct));
            Assert.Equal("PRESCRIPTION_UNKNOWN_DATABASE_SCHEMA", foreignEx.ErrorCode);

            // 5. Partial schema without prescription.tenant_metadata rejected cleanly.
            await using var partialPg = new PostgreSqlBuilder("postgres:17-alpine")
                .WithDatabase(dbName)
                .WithUsername(dbUser)
                .WithPassword(dbPass)
                .Build();
            await partialPg.StartAsync(ct);

            await using (var partialConn = new NpgsqlConnection(partialPg.GetConnectionString()))
            {
                await partialConn.OpenAsync(ct);
                await using var cmd = new NpgsqlCommand(
                    "CREATE SCHEMA prescription; CREATE TABLE prescription.prescriptions (id uuid primary key);",
                    partialConn);
                await cmd.ExecuteNonQueryAsync(ct);
            }

            var partialOpts = new TenantDatabasesOptions
            {
                RequireVerifyFull = false,
                Connections = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    [tenantA.ToString("D")] = partialPg.GetConnectionString(),
                },
            };
            var partialMon = new StaticOptionsMonitor(partialOpts);
            await using var partialPool = new TenantDataSourcePool(new TenantConnectionResolver(partialMon));
            var partialMigrator = new EfTenantDatabaseMigrator(
                partialPool,
                new NpgsqlTenantPrescriptionDbContextFactory(partialPool),
                Options.Create(partialOpts),
                new SystemClockAdapter());

            var partialEx = await Assert.ThrowsAsync<TenantDatabaseUnavailableException>(
                () => partialMigrator.VerifyBoundTenantAsync(tenantA, ct));
            Assert.Equal("PRESCRIPTION_PARTIAL_PREPARATION_STATE", partialEx.ErrorCode);
        }
        finally
        {
            SysDirectory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task PrescriberAuthorityGrpcClient_OverKestrelTls_ResolvesAttributionAndFailsClosedOnErrors()
    {
        var ct = TestContext.Current.CancellationToken;
        var tempDir = Path.Combine(Path.GetTempPath(), $"vital-rx-dir-tls-{Guid.NewGuid():N}");
        SysDirectory.CreateDirectory(tempDir);

        try
        {
            var (caCert, caKey) = TlsTestPkiHelper.CreateCertificateAuthority("CN=Vital Identity Directory CA");
            var (wrongCaCert, wrongCaKey) = TlsTestPkiHelper.CreateCertificateAuthority("CN=Vital Wrong CA");
            using var _1 = caCert;
            using var _2 = caKey;
            using var _3 = wrongCaCert;
            using var _4 = wrongCaKey;

            var (srvCertPem, srvKeyPem) = TlsTestPkiHelper.CreateSignedServerCertificate(
                "localhost",
                caCert,
                caKey,
                ["localhost"],
                [IPAddress.Loopback]);

            var caPath = Path.Combine(tempDir, "ca.crt");
            var wrongCaPath = Path.Combine(tempDir, "wrong-ca.crt");
            TlsTestPkiHelper.WriteAsciiFile(caPath, caCert.ExportCertificatePem());
            TlsTestPkiHelper.WriteAsciiFile(wrongCaPath, wrongCaCert.ExportCertificatePem());

            using var serverCert = X509Certificate2.CreateFromPem(srvCertPem, srvKeyPem);
            using var serverPfx = X509CertificateLoader.LoadPkcs12(serverCert.Export(X509ContentType.Pkcs12), null);

            var tenantA = Guid.Parse("10000000-0000-0000-0000-000000000001");
            var specCanPrescribe = Guid.Parse("20000000-0000-0000-0000-000000000003");
            var specNoPrescribe = Guid.Parse("20000000-0000-0000-0000-000000000004");
            var nonSpecialist = Guid.Parse("20000000-0000-0000-0000-000000000002");
            var mismatchedRespId = Guid.Parse("20000000-0000-0000-0000-000000000099");

            var port = TlsTestPkiHelper.AllocateFreeLoopbackPort();
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.ConfigureKestrel(kestrel =>
            {
                kestrel.Listen(IPAddress.Loopback, port, listen =>
                {
                    listen.Protocols = HttpProtocols.Http2;
                    listen.UseHttps(serverPfx);
                });
            });
            builder.Services.AddGrpc();
            builder.Services.AddSingleton(new StubIdentityDirectoryService(
                ServiceKey,
                req =>
                {
                    if (req.TenantId == tenantA.ToString("D") && req.SpecialistId == specCanPrescribe.ToString("D"))
                    {
                        return Task.FromResult(new GetSpecialistResponse
                        {
                            SpecialistId = specCanPrescribe.ToString("D"),
                            TenantId = tenantA.ToString("D"),
                            Active = true,
                            FullName = "Dra. Sofia Mendoza",
                            Specialty = "Cardiologia",
                            CanPrescribe = true,
                            ProfessionalAttribution = new ProfessionalAttributionSummary
                            {
                                LicenseCode = "CED-FICT-4012",
                                Title = "Medico Especialista en Cardiologia",
                            },
                        });
                    }

                    if (req.TenantId == tenantA.ToString("D") && req.SpecialistId == specNoPrescribe.ToString("D"))
                    {
                        return Task.FromResult(new GetSpecialistResponse
                        {
                            SpecialistId = specNoPrescribe.ToString("D"),
                            TenantId = tenantA.ToString("D"),
                            Active = false,
                            FullName = "Dr. Mateo Salazar",
                            Specialty = "Medicina General",
                            CanPrescribe = false,
                        });
                    }

                    if (req.TenantId == tenantA.ToString("D") && req.SpecialistId == nonSpecialist.ToString("D"))
                    {
                        throw new RpcException(new Status(StatusCode.FailedPrecondition, "Rol incompatible."));
                    }

                    if (req.TenantId == tenantA.ToString("D") && req.SpecialistId == mismatchedRespId.ToString("D"))
                    {
                        return Task.FromResult(new GetSpecialistResponse
                        {
                            SpecialistId = mismatchedRespId.ToString("D"),
                            TenantId = Guid.NewGuid().ToString("D"),
                            Active = true,
                            FullName = "Mismatch",
                        });
                    }

                    throw new RpcException(new Status(StatusCode.NotFound, "No encontrado."));
                }));

            await using var serverApp = builder.Build();
            serverApp.MapGrpcService<StubIdentityDirectoryService>();
            await serverApp.StartAsync(ct);

            try
            {
                using var rsa = RSA.Create(2048);
                var jwtPem = rsa.ExportSubjectPublicKeyInfoPem();

                ServiceProvider BuildClientProvider(string caFile, string key)
                {
                    var cfg = new ConfigurationBuilder()
                        .AddInMemoryCollection(new Dictionary<string, string?>
                        {
                            ["Jwt:Issuer"] = "saas-identity",
                            ["Jwt:Audience"] = "vital-saas",
                            ["Jwt:PublicKeyPem"] = jwtPem,
                            ["Platform:Mode"] = "Local",
                            ["ClinicalAccess:Mode"] = "Local",
                            ["PrescriptionAuthority:Mode"] = "Grpc",
                            ["PrescriptionAuthority:GrpcAddress"] = $"https://localhost:{port}",
                            ["PrescriptionAuthority:ServerCaCertificatePath"] = caFile,
                            ["PrescriptionAuthority:InternalServiceKey"] = key,
                            ["PrescriptionAuthority:TimeoutSeconds"] = "3",
                        })
                        .Build();
                    return new ServiceCollection().AddLogging().AddPrescriptionInfrastructure(cfg).BuildServiceProvider();
                }

                await using (var goodProvider = BuildClientProvider(caPath, ServiceKey))
                await using (var scope = goodProvider.CreateAsyncScope())
                {
                    var portClient = scope.ServiceProvider.GetRequiredService<IPrescriberAuthorityPort>();

                    var validAuth = await portClient.GetPrescriberAuthorityAsync(tenantA, specCanPrescribe, ct);
                    Assert.True(validAuth.IsServiceAvailable);
                    Assert.True(validAuth.IsFound);
                    Assert.True(validAuth.AccountActive);
                    Assert.True(validAuth.CanPrescribe);
                    Assert.Equal("CED-FICT-4012", validAuth.LicenseCode);
                    Assert.Equal("Medico Especialista en Cardiologia", validAuth.Title);
                    Assert.Equal("Cardiologia", validAuth.Specialty);

                    var noPrescribe = await portClient.GetPrescriberAuthorityAsync(tenantA, specNoPrescribe, ct);
                    Assert.True(noPrescribe.IsServiceAvailable);
                    Assert.True(noPrescribe.IsFound);
                    Assert.False(noPrescribe.AccountActive);
                    Assert.False(noPrescribe.CanPrescribe);
                    Assert.Null(noPrescribe.LicenseCode);
                    Assert.Null(noPrescribe.Title);

                    var missing = await portClient.GetPrescriberAuthorityAsync(tenantA, Guid.NewGuid(), ct);
                    Assert.True(missing.IsServiceAvailable);
                    Assert.False(missing.IsFound);

                    var incompatible = await portClient.GetPrescriberAuthorityAsync(tenantA, nonSpecialist, ct);
                    Assert.True(incompatible.IsServiceAvailable);
                    Assert.False(incompatible.IsFound);

                    var mismatchedTenant = await portClient.GetPrescriberAuthorityAsync(tenantA, mismatchedRespId, ct);
                    Assert.False(mismatchedTenant.IsServiceAvailable);
                    Assert.False(mismatchedTenant.IsFound);
                }

                await using (var wrongKeyProvider = BuildClientProvider(caPath, "WrongKey_WithMoreThanThirtyTwoBytes!!"))
                await using (var scope = wrongKeyProvider.CreateAsyncScope())
                {
                    var portClient = scope.ServiceProvider.GetRequiredService<IPrescriberAuthorityPort>();
                    var res = await portClient.GetPrescriberAuthorityAsync(tenantA, specCanPrescribe, ct);
                    Assert.False(res.IsServiceAvailable);
                }

                await using (var wrongCaProvider = BuildClientProvider(wrongCaPath, ServiceKey))
                await using (var scope = wrongCaProvider.CreateAsyncScope())
                {
                    var portClient = scope.ServiceProvider.GetRequiredService<IPrescriberAuthorityPort>();
                    var res = await portClient.GetPrescriberAuthorityAsync(tenantA, specCanPrescribe, ct);
                    Assert.False(res.IsServiceAvailable);
                }

                await serverApp.StopAsync(ct);

                await using (var downProvider = BuildClientProvider(caPath, ServiceKey))
                await using (var scope = downProvider.CreateAsyncScope())
                {
                    var portClient = scope.ServiceProvider.GetRequiredService<IPrescriberAuthorityPort>();
                    var res = await portClient.GetPrescriberAuthorityAsync(tenantA, specCanPrescribe, ct);
                    Assert.False(res.IsServiceAvailable);
                }
            }
            finally
            {
                await serverApp.DisposeAsync();
            }
        }
        finally
        {
            SysDirectory.Delete(tempDir, recursive: true);
        }
    }
}
