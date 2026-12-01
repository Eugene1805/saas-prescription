using Prescription.Domain.ValueObjects;

namespace Prescription.Application.Ports;

public interface IPrescriberAuthorityPort
{
    Task<PrescriberAuthority> GetPrescriberAuthorityAsync(
        Guid tenantId,
        Guid accountId,
        CancellationToken cancellationToken);
}
