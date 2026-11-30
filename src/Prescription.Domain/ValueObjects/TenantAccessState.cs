namespace Prescription.Domain.ValueObjects;

public enum TenantOperationalState
{
    PENDIENTE_ADMIN = 0,
    ACTIVA = 1,
    SUSPENDIDA = 2,
}

public sealed record TenantAccessState(
    Guid TenantId,
    TenantOperationalState State,
    bool IsFound,
    bool IsAvailable = true)
{
    public bool MayOperateClinical => IsAvailable && IsFound && State == TenantOperationalState.ACTIVA;
}
