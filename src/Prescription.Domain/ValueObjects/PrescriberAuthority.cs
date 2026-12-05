namespace Prescription.Domain.ValueObjects;

public sealed record PrescriberAuthority(
    Guid AccountId,
    Guid TenantId,
    bool IsFound,
    bool AccountActive,
    bool CanPrescribe,
    string? LicenseCode,
    string? Title,
    string? Specialty,
    bool IsServiceAvailable = true,
    string? FullName = null);
