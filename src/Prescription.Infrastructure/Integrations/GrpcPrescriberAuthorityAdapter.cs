using Grpc.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Prescription.Application.Ports;
using Prescription.Domain.ValueObjects;
using Saas.Contracts.IdentityDirectory.V1;

namespace Prescription.Infrastructure.Integrations;

internal sealed class GrpcPrescriberAuthorityAdapter(
    IdentityDirectoryService.IdentityDirectoryServiceClient client,
    IOptionsMonitor<PrescriptionAuthorityOptions> optionsMonitor,
    ILogger<GrpcPrescriberAuthorityAdapter> logger)
    : IPrescriberAuthorityPort
{
    public async Task<PrescriberAuthority> GetPrescriberAuthorityAsync(
        Guid tenantId,
        Guid accountId,
        CancellationToken cancellationToken)
    {
        if (tenantId == Guid.Empty || accountId == Guid.Empty)
        {
            return NotFoundAuthority(tenantId, accountId);
        }

        var opts = optionsMonitor.CurrentValue;
        if (opts.SimulateUnavailable)
        {
            return UnavailableAuthority(tenantId, accountId);
        }

        Metadata? headers = null;
        var resolvedKey = opts.ResolveInternalServiceKey();
        if (!string.IsNullOrWhiteSpace(resolvedKey))
        {
            headers = new Metadata
            {
                { "x-internal-service-key", resolvedKey },
            };
        }

        var deadline = DateTime.UtcNow.AddSeconds(Math.Max(1, opts.TimeoutSeconds));
        var request = new GetSpecialistRequest
        {
            TenantId = tenantId.ToString("D"),
            SpecialistId = accountId.ToString("D"),
        };

        try
        {
            var response = await client.GetSpecialistAsync(
                request,
                headers,
                deadline,
                cancellationToken).ResponseAsync;

            if (!Guid.TryParse(response.TenantId, out var parsedTenantId) ||
                !Guid.TryParse(response.SpecialistId, out var parsedSpecialistId) ||
                parsedTenantId != tenantId ||
                parsedSpecialistId != accountId || string.IsNullOrWhiteSpace(response.FullName))
            {
                logger.LogWarning(
                    "IdentityDirectory devolvio identificadores incompatibles para TenantId={TenantId}, AccountId={AccountId}. Aplicando fallo cerrado.",
                    tenantId,
                    accountId);
                return UnavailableAuthority(tenantId, accountId);
            }

            var licenseCode = response.ProfessionalAttribution is not null &&
                              !string.IsNullOrWhiteSpace(response.ProfessionalAttribution.LicenseCode)
                ? response.ProfessionalAttribution.LicenseCode
                : null;

            var title = response.ProfessionalAttribution is not null &&
                        !string.IsNullOrWhiteSpace(response.ProfessionalAttribution.Title)
                ? response.ProfessionalAttribution.Title
                : null;

            var specialty = string.IsNullOrWhiteSpace(response.Specialty)
                ? null
                : response.Specialty;

            return new PrescriberAuthority(
                parsedSpecialistId,
                parsedTenantId,
                IsFound: true,
                AccountActive: response.Active,
                CanPrescribe: response.CanPrescribe,
                LicenseCode: licenseCode,
                Title: title,
                Specialty: specialty,
                IsServiceAvailable: true, FullName: response.FullName);
        }
        catch (RpcException ex) when (!cancellationToken.IsCancellationRequested && ex.StatusCode is StatusCode.NotFound or StatusCode.FailedPrecondition)
        {
            if (ex.StatusCode == StatusCode.FailedPrecondition)
            {
                logger.LogWarning(
                    "IdentityDirectory rechazo AccountId={AccountId} en TenantId={TenantId} por rol incompatible (FailedPrecondition).",
                    accountId,
                    tenantId);
            }

            return NotFoundAuthority(tenantId, accountId);
        }
        catch (RpcException ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                ex,
                "Fallo al consultar GetSpecialist en IdentityDirectory para TenantId={TenantId}, AccountId={AccountId} (gRPC StatusCode={StatusCode}). Aplicando fallo cerrado.",
                tenantId,
                accountId,
                ex.StatusCode);
            return UnavailableAuthority(tenantId, accountId);
        }
    }

    private static PrescriberAuthority NotFoundAuthority(Guid tenantId, Guid accountId) =>
        new(
            accountId,
            tenantId,
            IsFound: false,
            AccountActive: false,
            CanPrescribe: false,
            LicenseCode: null,
            Title: null,
            Specialty: null,
            IsServiceAvailable: true);

    private static PrescriberAuthority UnavailableAuthority(Guid tenantId, Guid accountId) =>
        new(
            accountId,
            tenantId,
            IsFound: false,
            AccountActive: false,
            CanPrescribe: false,
            LicenseCode: null,
            Title: null,
            Specialty: null,
            IsServiceAvailable: false);
}
