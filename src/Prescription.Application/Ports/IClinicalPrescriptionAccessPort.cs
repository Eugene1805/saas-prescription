using Prescription.Domain.ValueObjects;

namespace Prescription.Application.Ports;

public interface IClinicalPrescriptionAccessPort
{
    Task<ClinicalPrescriptionAccessDecision> EvaluateEncounterAccessAsync(
        Guid tenantId,
        Guid specialistAccountId,
        Guid patientId,
        Guid recordId,
        Guid encounterId,
        CancellationToken cancellationToken);
}
