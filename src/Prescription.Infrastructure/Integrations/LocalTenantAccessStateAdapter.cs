using Microsoft.Extensions.Options;
using Prescription.Application.Ports;
using Prescription.Domain.ValueObjects;
using Prescription.Infrastructure.Persistence;

namespace Prescription.Infrastructure.Integrations;

public sealed class PlatformOptions
{
    public const string SectionName = "Platform";

    public string Mode { get; set; } = "Local";
    public List<LocalTenantConfig> Tenants { get; set; } = [];
}

public sealed class LocalTenantConfig
{
    public Guid TenantId { get; set; }
    public string State { get; set; } = "ACTIVA";
}

internal sealed class LocalTenantAccessStateAdapter(IOptionsMonitor<PlatformOptions> optionsMonitor)
    : ITenantAccessStatePort
{
    private static readonly Dictionary<Guid, TenantOperationalState> DefaultTenants = new()
    {
        [PrescriptionDbInitializer.NorteTenantId] = TenantOperationalState.ACTIVA,
        [PrescriptionDbInitializer.ValleTenantId] = TenantOperationalState.SUSPENDIDA,
        [PrescriptionDbInitializer.AuroraTenantId] = TenantOperationalState.PENDIENTE_ADMIN,
    };

    public Task<TenantAccessState> GetTenantStateAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var opts = optionsMonitor.CurrentValue;
        if (!string.Equals(opts.Mode, "Local", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(
                new TenantAccessState(tenantId, TenantOperationalState.SUSPENDIDA, IsFound: false, IsAvailable: false));
        }

        var configured = opts.Tenants.FirstOrDefault(t => t.TenantId == tenantId);
        if (configured is not null)
        {
            var parsed = Enum.TryParse<TenantOperationalState>(configured.State, ignoreCase: true, out var s)
                ? s
                : TenantOperationalState.SUSPENDIDA;
            return Task.FromResult(new TenantAccessState(tenantId, parsed, IsFound: true, IsAvailable: true));
        }

        if (DefaultTenants.TryGetValue(tenantId, out var fallbackState))
        {
            return Task.FromResult(new TenantAccessState(tenantId, fallbackState, IsFound: true, IsAvailable: true));
        }

        return Task.FromResult(
            new TenantAccessState(tenantId, TenantOperationalState.SUSPENDIDA, IsFound: false, IsAvailable: true));
    }
}
