using Prescription.Application.Features.Shared;
using Prescription.Application.Ports;
using Prescription.Domain.Common;
using Prescription.Domain.Policies;
using Prescription.Domain.ValueObjects;

namespace Prescription.Application.Features.GetById;

public sealed class GetPrescriptionByIdHandler(
    PrescriptionGuardEvaluator guardEvaluator,
    IPrescriptionRepository repository)
{
    public async Task<Result<PrescriptionDto>> ExecuteAsync(
        PrescriptionActorContext actor,
        Guid prescriptionId,
        CancellationToken cancellationToken)
    {
        var actorValidation = await guardEvaluator.ValidateActiveSpecialistAsync(actor, cancellationToken);
        if (!actorValidation.IsSuccess)
        {
            return Result<PrescriptionDto>.Failure(actorValidation.Error);
        }

        var tenantId = actorValidation.Value.TenantId;
        var rx = await repository.GetByIdAsync(tenantId, prescriptionId, cancellationToken);
        if (rx is null)
        {
            return Result<PrescriptionDto>.Failure("RX_NOT_FOUND", "Prescripcion no encontrada en esta clinica.", 404);
        }

        if (rx.Status == PrescriptionStatus.BORRADOR && rx.AuthorAccountId != actor.AccountId)
        {
            return Result<PrescriptionDto>.Failure(
                "FORBIDDEN_PRIVATE_DRAFT",
                "Los borradores de receta pertenecen exclusivamente a su autor (CU-07 / CU-08 A2).",
                403);
        }

        var clinicalResult = await guardEvaluator.ValidateClinicalAccessAsync(
            tenantId,
            actor.AccountId,
            rx.PatientId,
            rx.RecordId,
            rx.EncounterId,
            cancellationToken);
        if (!clinicalResult.IsSuccess)
        {
            return Result<PrescriptionDto>.Failure(clinicalResult.Error);
        }

        if (!PrescriptionPolicy.CanViewPrescription(actor, rx, clinicalResult.Value))
        {
            return Result<PrescriptionDto>.Failure(
                "FORBIDDEN_PRESCRIPTION_READ",
                "No cuentas con acceso autorizado para consultar esta prescripcion.",
                403);
        }

        return Result<PrescriptionDto>.Success(PrescriptionDto.FromDomain(rx, includeAuditLog: true));
    }
}
