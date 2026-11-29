using Prescription.Domain.ValueObjects;
using DomainPrescription = Prescription.Domain.Entities.Prescription;

namespace Prescription.Application.Ports;

public sealed record CancelAndDuplicateCommitResult(
    DomainPrescription CancelledOriginal,
    DomainPrescription DuplicatedDraft,
    bool IdempotentReplay);

public interface IPrescriptionRepository
{
    Task<string> NextFolioAsync(Guid tenantId, int yearGmt6, CancellationToken cancellationToken);

    Task<DomainPrescription?> GetByIdAsync(
        Guid tenantId,
        Guid prescriptionId,
        CancellationToken cancellationToken);

    Task<DomainPrescription?> FindByCancelDuplicateIdempotencyKeyAsync(
        Guid tenantId,
        string idempotencyKey,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<DomainPrescription>> ListAsync(
        Guid tenantId,
        Guid? recordId,
        Guid? patientId,
        Guid? encounterId,
        PrescriptionStatus? status,
        CancellationToken cancellationToken);

    Task AddAsync(DomainPrescription prescription, CancellationToken cancellationToken);

    Task<bool> UpdateAsync(DomainPrescription prescription, CancellationToken cancellationToken);

    Task<CancelAndDuplicateCommitResult> SaveCancelAndDuplicateAsync(
        Guid tenantId,
        DomainPrescription cancelledOriginal,
        DomainPrescription duplicatedDraft,
        CancellationToken cancellationToken);
}
