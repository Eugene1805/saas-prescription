using Prescription.Domain.ValueObjects;

namespace Prescription.Application.Ports;

public interface ITenantAccessStatePort
{
    Task<TenantAccessState> GetTenantStateAsync(Guid tenantId, CancellationToken cancellationToken);
}
