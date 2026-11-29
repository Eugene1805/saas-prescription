using Prescription.Application.Features.Shared;
using Prescription.Application.Ports;
using Prescription.Domain.Common;
using Prescription.Domain.Policies;
using Prescription.Domain.ValueObjects;

namespace Prescription.Application.Features.List;

public sealed class ListPrescriptionsHandler(
    PrescriptionGuardEvaluator guardEvaluator,
    IPrescriptionRepository repository,
    IClinicalPrescriptionAccessPort clinicalAccessPort)
{
    public async Task<Result<PrescriptionListResponse>> ExecuteAsync(
        PrescriptionActorContext actor,
        Guid? recordId,
        Guid? patientId,
        Guid? encounterId,
        PrescriptionStatus? status,
        CancellationToken cancellationToken)
    {
        var actorValidation = await guardEvaluator.ValidateActiveSpecialistAsync(actor, cancellationToken);
        if (!actorValidation.IsSuccess)
        {
            return Result<PrescriptionListResponse>.Failure(actorValidation.Error);
        }

        var tenantId = actorValidation.Value.TenantId;
        var candidates = await repository.ListAsync(
            tenantId,
            recordId,
            patientId,
            encounterId,
            status,
            cancellationToken);

        var accessCache = new Dictionary<(Guid PatientId, Guid RecordId, Guid EncounterId), ClinicalPrescriptionAccessDecision>();
        var visible = new List<PrescriptionDto>(candidates.Count);

        foreach (var rx in candidates)
        {
            if (rx.Status == PrescriptionStatus.BORRADOR && rx.AuthorAccountId != actor.AccountId)
            {
                continue;
            }

            var key = (rx.PatientId, rx.RecordId, rx.EncounterId);
            if (!accessCache.TryGetValue(key, out var decision))
            {
                decision = await clinicalAccessPort.EvaluateEncounterAccessAsync(
                    tenantId,
                    actor.AccountId,
                    rx.PatientId,
                    rx.RecordId,
                    rx.EncounterId,
                    cancellationToken);

                var accessCheck = PrescriptionPolicy.EnsureClinicalAccess(decision);
                if (!accessCheck.IsSuccess && !decision.IsServiceAvailable)
                {
                    return Result<PrescriptionListResponse>.Failure(accessCheck.Error!);
                }

                accessCache[key] = decision;
            }

            if (PrescriptionPolicy.CanViewPrescription(actor, rx, decision))
            {
                visible.Add(PrescriptionDto.FromDomain(rx, includeAuditLog: false));
            }
        }

        return Result<PrescriptionListResponse>.Success(new PrescriptionListResponse(visible.Count, visible));
    }
}
