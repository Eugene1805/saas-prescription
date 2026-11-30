namespace Prescription.Domain.ValueObjects;

public sealed record PrescriptionActorContext(
    Guid AccountId,
    Guid? TenantId,
    OrgRole Role,
    string FullName);
