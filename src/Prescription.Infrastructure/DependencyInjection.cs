using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Prescription.Application.Features.Cancel;
using Prescription.Application.Features.CancelAndDuplicate;
using Prescription.Application.Features.CreateDraft;
using Prescription.Application.Features.GetById;
using Prescription.Application.Features.Issue;
using Prescription.Application.Features.List;
using Prescription.Application.Features.Medications;
using Prescription.Application.Features.RenderHtml;
using Prescription.Application.Features.Shared;
using Prescription.Application.Features.UpdateDraft;
using Prescription.Application.Ports;
using Prescription.Infrastructure.Html;
using Prescription.Infrastructure.Integrations;
using Prescription.Infrastructure.Persistence;
using Prescription.Infrastructure.Persistence.Global;
using Prescription.Infrastructure.Persistence.Repositories;
using Prescription.Infrastructure.Persistence.Tenancy;
using Prescription.Infrastructure.Security;
using Saas.Contracts.PlatformIdentity.V1;
using Saas.Contracts.ClinicalAccess.V1;
using Saas.Contracts.IdentityDirectory.V1;

namespace Prescription.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddPrescriptionInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        bool isProduction = false)
    {
        var jwtSection = configuration.GetSection(JwtOptions.SectionName);
        if (!string.IsNullOrWhiteSpace(jwtSection["SigningKey"]))
        {
            throw new InvalidOperationException(
                "IDENTITY-SEC-01: La configuracion heredada Jwt:SigningKey (HS256) no esta permitida. Configura unicamente Jwt:PublicKeyPem o Jwt:PublicKeyPemPath.");
        }

        if (!string.IsNullOrWhiteSpace(jwtSection["PrivateKeyPem"]) ||
            !string.IsNullOrWhiteSpace(jwtSection["PrivateKeyPemPath"]))
        {
            throw new InvalidOperationException(
                "IDENTITY-SEC-01: saas-prescription es un servicio consumidor y no debe recibir Jwt:PrivateKeyPem ni Jwt:PrivateKeyPemPath.");
        }

        services.Configure<JwtOptions>(jwtSection);
        var jwtOptions = jwtSection.Get<JwtOptions>() ?? new JwtOptions();
        services.AddSingleton(JwtPublicKeyMaterial.Create(jwtOptions));

        services.Configure<PlatformOptions>(configuration.GetSection(PlatformOptions.SectionName));
        var authoritySection = configuration.GetSection(PrescriptionAuthorityOptions.SectionName);
        services.Configure<PrescriptionAuthorityOptions>(authoritySection);
        var authorityOptions = authoritySection.Get<PrescriptionAuthorityOptions>() ?? new PrescriptionAuthorityOptions();
        services.Configure<ClinicalAccessOptions>(configuration.GetSection(ClinicalAccessOptions.SectionName));
        var databasesSection = configuration.GetSection(TenantDatabasesOptions.SectionName);
        services.Configure<TenantDatabasesOptions>(databasesSection);
        if (isProduction)
        {
            services.AddOptions<TenantDatabasesOptions>()
                .Validate(options => options.RequireVerifyFull && options.EnforceDestinationPolicy &&
                    options.ExpectedDatabaseName == TenantDatabasesOptions.DefaultDatabaseName &&
                    options.ExpectedUsername == TenantDatabasesOptions.DefaultUsername,
                    "Production requires VerifyFull and the service-private PostgreSQL destination.")
                .ValidateOnStart();
        }

        services.AddSingleton<PostgreSqlTlsTrustResolver>();
        services.AddSingleton<ITenantConnectionResolver, TenantConnectionResolver>();
        services.AddSingleton<TenantDataSourcePool>();
        services.AddSingleton<ITenantPrescriptionDbContextFactory, NpgsqlTenantPrescriptionDbContextFactory>();
        services.AddSingleton<ITenantDatabaseMigratorPort, EfTenantDatabaseMigrator>();
        services.AddScoped<TenantPrescriptionDbContextAccessor>();

        services.AddSingleton<IClockPort, SystemClockAdapter>();
        services.AddSingleton<IPrescriptionHtmlRenderer, PrescriptionHtmlRenderer>();
        services.AddScoped<IPrescriptionRepository, EfPrescriptionRepository>();

        var globalConnectionString = configuration.GetConnectionString("PrescriptionGlobalDb");
        if (!string.IsNullOrWhiteSpace(globalConnectionString))
        {
            services.AddDbContext<GlobalMedicationCatalogDbContext>(options =>
                options.UseNpgsql(
                    globalConnectionString,
                    npgsql => npgsql.MigrationsHistoryTable(
                        GlobalMedicationCatalogDbContext.MigrationsHistoryTableName,
                        GlobalMedicationCatalogDbContext.SchemaName)));
            services.AddScoped<IGlobalMedicationCatalogRepository, EfGlobalMedicationCatalogRepository>();
        }
        else
        {
            services.AddSingleton<IGlobalMedicationCatalogRepository, InMemoryGlobalMedicationCatalogRepository>();
        }
        if (InternalGrpcClient<TenantAccessService.TenantAccessServiceClient>.IsIntegrated(configuration, "Platform", isProduction))
        {
            InternalGrpcClient<TenantAccessService.TenantAccessServiceClient>.Register(services, configuration, "Platform");
            services.AddScoped<ITenantAccessStatePort, GrpcTenantAccessStateAdapter>();
        }
        else
        {
            services.AddScoped<ITenantAccessStatePort, LocalTenantAccessStateAdapter>();
        }

        if (InternalGrpcClient<IdentityDirectoryService.IdentityDirectoryServiceClient>.IsIntegrated(configuration, "PrescriptionAuthority", isProduction))
        {
            var serviceKey = authorityOptions.ResolveInternalServiceKey();
            if (string.IsNullOrWhiteSpace(serviceKey) ||
                Encoding.UTF8.GetByteCount(serviceKey) < 32)
            {
                throw new InvalidOperationException(
                    "PrescriptionAuthority:InternalServiceKey (o InternalServiceKeyFilePath) debe tener al menos 32 bytes UTF-8 cuando PrescriptionAuthority:Mode=Grpc.");
            }

            services.AddSingleton(sp =>
            {
                var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("IdentityDirectoryGrpcChannel");
                var channel = GrpcTlsChannelFactory.CreateChannel(
                    authorityOptions.GrpcAddress,
                    authorityOptions.ServerCaCertificatePath,
                    logger);
                return new IdentityDirectoryService.IdentityDirectoryServiceClient(channel);
            });
            services.AddScoped<IPrescriberAuthorityPort, GrpcPrescriberAuthorityAdapter>();
        }
        else
        {
            services.AddScoped<IPrescriberAuthorityPort, LocalPrescriberAuthorityAdapter>();
        }
        if (InternalGrpcClient<ClinicalAccessService.ClinicalAccessServiceClient>.IsIntegrated(configuration, "ClinicalAccess", isProduction))
        {
            InternalGrpcClient<ClinicalAccessService.ClinicalAccessServiceClient>.Register(services, configuration, "ClinicalAccess");
            services.AddScoped<IClinicalPrescriptionAccessPort, GrpcClinicalPrescriptionAccessAdapter>();
        }
        else
        {
            services.AddScoped<IClinicalPrescriptionAccessPort, LocalClinicalPrescriptionAccessAdapter>();
        }
        services.AddScoped<PrescriptionDbInitializer>();

        services.AddScoped<PrescriptionGuardEvaluator>();
        services.AddScoped<CreatePrescriptionDraftHandler>();
        services.AddScoped<UpdatePrescriptionDraftHandler>();
        services.AddScoped<IssuePrescriptionHandler>();
        services.AddScoped<GetPrescriptionByIdHandler>();
        services.AddScoped<ListPrescriptionsHandler>();
        services.AddScoped<CancelPrescriptionHandler>();
        services.AddScoped<CancelAndDuplicatePrescriptionHandler>();
        services.AddScoped<RenderPrescriptionHtmlHandler>();
        services.AddScoped<SearchMedicationsHandler>();
        services.AddScoped<CreateMedicationHandler>();
        services.AddScoped<UpdateMedicationStatusHandler>();

        return services;
    }
}
