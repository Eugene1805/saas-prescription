using Prescription.Application.Features.Shared;
using Prescription.Application.Ports;
using Prescription.Domain.Common;
using Prescription.Domain.ValueObjects;

namespace Prescription.Application.Features.UpdateDraft;

public sealed record UpdatePrescriptionDraftCommand(
    Guid PrescriptionId,
    IReadOnlyCollection<PrescriptionItemInputDto>? Items,
    string? GeneralInstructions);

public sealed class UpdatePrescriptionDraftHandler(
    PrescriptionGuardEvaluator guardEvaluator,
    IPrescriptionRepository repository,
    IClockPort clock)
{
    public async Task<Result<PrescriptionDto>> ExecuteAsync(
        PrescriptionActorContext actor,
        UpdatePrescriptionDraftCommand command,
        CancellationToken cancellationToken)
    {
        var actorValidation = await guardEvaluator.ValidateActiveSpecialistAsync(actor, cancellationToken);
        if (!actorValidation.IsSuccess)
        {
            return Result<PrescriptionDto>.Failure(actorValidation.Error);
        }

        var tenantId = actorValidation.Value.TenantId;
        var rx = await repository.GetByIdAsync(tenantId, command.PrescriptionId, cancellationToken);
        if (rx is null)
        {
            return Result<PrescriptionDto>.Failure("RX_NOT_FOUND", "Prescripcion no encontrada en esta clinica.", 404);
        }

        if (rx.Status == PrescriptionStatus.BORRADOR && rx.AuthorAccountId != actor.AccountId)
        {
            return Result<PrescriptionDto>.Failure(
                "FORBIDDEN_RX_AUTHOR",
                "Solo el especialista autor puede consultar o modificar este borrador.",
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

        var updateResult = rx.UpdateDraft(
            actor,
            PrescriptionDto.ToDraftItems(command.Items),
            command.GeneralInstructions,
            clock.UtcNow);
        if (!updateResult.IsSuccess)
        {
            return Result<PrescriptionDto>.Failure(updateResult.Error!);
        }

        var saved = await repository.UpdateAsync(rx, cancellationToken);
        if (!saved)
        {
            return Result<PrescriptionDto>.Failure(
                "RX_CONCURRENCY_CONFLICT",
                "La prescripcion fue modificada concurrentemente. Vuelve a consultarla antes de reintentar.",
                409);
        }

        return Result<PrescriptionDto>.Success(PrescriptionDto.FromDomain(rx, includeAuditLog: true));
    }
}
