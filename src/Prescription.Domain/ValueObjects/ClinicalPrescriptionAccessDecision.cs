namespace Prescription.Domain.ValueObjects;

public sealed record ClinicalPrescriptionAccessDecision(
    bool Allowed,
    Guid PatientId,
    Guid RecordId,
    Guid EncounterId,
    string? PatientDisplayName = null,
    string? PatientCode = null,
    string? ClinicDisplayName = null,
    string? DenialCode = null,
    string? DenialMessage = null,
    bool IsServiceAvailable = true);
