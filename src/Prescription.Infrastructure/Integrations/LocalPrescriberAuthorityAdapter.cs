using Microsoft.Extensions.Options;
using Prescription.Application.Ports;
using Prescription.Domain.ValueObjects;
using Prescription.Infrastructure.Persistence;

namespace Prescription.Infrastructure.Integrations;

public sealed class PrescriptionAuthorityOptions
{
    public const string SectionName = "PrescriptionAuthority";

    public string Mode { get; set; } = "Local";
    public List<LocalPrescriberConfig> Specialists { get; set; } = [];
}

public sealed class LocalPrescriberConfig
{
    public Guid TenantId { get; set; }
    public Guid AccountId { get; set; }
    public bool Active { get; set; } = true;
    public bool CanPrescribe { get; set; }
    public string? LicenseCode { get; set; }
    public string? Title { get; set; }
    public string? Specialty { get; set; }
}

internal sealed class LocalPrescriberAuthorityAdapter(IOptionsMonitor<PrescriptionAuthorityOptions> optionsMonitor)
    : IPrescriberAuthorityPort
{
    private static readonly Dictionary<(Guid TenantId, Guid AccountId), PrescriberAuthority> DefaultSpecialists = new()
    {
        [(PrescriptionDbInitializer.NorteTenantId, PrescriptionDbInitializer.MendozaNorteAccountId)] = new(
            PrescriptionDbInitializer.MendozaNorteAccountId,
            PrescriptionDbInitializer.NorteTenantId,
            IsFound: true,
            AccountActive: true,
            CanPrescribe: true,
            LicenseCode: "CED-FICT-4012",
            Title: "Medico Especialista en Cardiologia",
            Specialty: "Cardiologia"),

        [(PrescriptionDbInitializer.NorteTenantId, PrescriptionDbInitializer.SalazarNorteAccountId)] = new(
            PrescriptionDbInitializer.SalazarNorteAccountId,
            PrescriptionDbInitializer.NorteTenantId,
            IsFound: true,
            AccountActive: true,
            CanPrescribe: false,
            LicenseCode: null,
            Title: null,
            Specialty: "Medicina General"),

        [(PrescriptionDbInitializer.ValleTenantId, PrescriptionDbInitializer.MendozaValleAccountId)] = new(
            PrescriptionDbInitializer.MendozaValleAccountId,
            PrescriptionDbInitializer.ValleTenantId,
            IsFound: true,
            AccountActive: true,
            CanPrescribe: true,
            LicenseCode: "CED-FICT-4012",
            Title: "Medico Especialista en Cardiologia",
            Specialty: "Cardiologia"),
    };

    public Task<PrescriberAuthority> GetPrescriberAuthorityAsync(
        Guid tenantId,
        Guid accountId,
        CancellationToken cancellationToken)
    {
        var opts = optionsMonitor.CurrentValue;
        if (!string.Equals(opts.Mode, "Local", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new PrescriberAuthority(
                accountId,
                tenantId,
                IsFound: false,
                AccountActive: false,
                CanPrescribe: false,
                LicenseCode: null,
                Title: null,
                Specialty: null,
                IsServiceAvailable: false));
        }

        var configured = opts.Specialists.FirstOrDefault(s => s.TenantId == tenantId && s.AccountId == accountId);
        if (configured is not null)
        {
            return Task.FromResult(new PrescriberAuthority(
                configured.AccountId,
                configured.TenantId,
                IsFound: true,
                AccountActive: configured.Active,
                CanPrescribe: configured.CanPrescribe,
                LicenseCode: configured.LicenseCode,
                Title: configured.Title,
                Specialty: configured.Specialty,
                IsServiceAvailable: true));
        }

        if (DefaultSpecialists.TryGetValue((tenantId, accountId), out var known))
        {
            return Task.FromResult(known);
        }

        return Task.FromResult(new PrescriberAuthority(
            accountId,
            tenantId,
            IsFound: false,
            AccountActive: false,
            CanPrescribe: false,
            LicenseCode: null,
            Title: null,
            Specialty: null,
            IsServiceAvailable: true));
    }
}
