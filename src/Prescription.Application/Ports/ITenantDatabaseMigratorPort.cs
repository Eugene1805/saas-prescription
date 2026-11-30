namespace Prescription.Application.Ports;

public interface ITenantDatabaseMigratorPort
{
    Task EnsureMigratedAsync(Guid tenantId, CancellationToken cancellationToken = default);
}
