using Prescription.Application.Features.Shared;
using Prescription.Application.Ports;
using Prescription.Domain.Common;
using Prescription.Domain.ValueObjects;
using DomainPrescription = Prescription.Domain.Entities.Prescription;

namespace Prescription.Application.Features.CancelAndDuplicate;

public sealed record CancelAndDuplicatePrescriptionCommand(
    Guid PrescriptionId,
    string? Reason,
    string? IdempotencyKey);

public sealed class CancelAndDuplicatePrescriptionHandler(
    PrescriptionGuardEvaluator guardEvaluator,
    IPrescriptionRepository repository,
    IClockPort clock)
{
    public async Task<Result<CancelAndDuplicatePrescriptionResponse>> ExecuteAsync(
        PrescriptionActorContext actor,
        CancelAndDuplicatePrescriptionCommand command,
        CancellationToken cancellationToken)
    {
        var actorValidation = await guardEvaluator.ValidateActiveSpecialistAsync(actor, cancellationToken);
        if (!actorValidation.IsSuccess)
        {
            return Result<CancelAndDuplicatePrescriptionResponse>.Failure(actorValidation.Error);
        }

        var validatedActor = actorValidation.Value;
        var tenantId = validatedActor.TenantId;

        string? normalizedKey = null;
        if (!string.IsNullOrWhiteSpace(command.IdempotencyKey))
        {
            normalizedKey = command.IdempotencyKey.Trim();
            if (normalizedKey.Length > 128)
            {
                return Result<CancelAndDuplicatePrescriptionResponse>.Failure(
                    "INVALID_IDEMPOTENCY_KEY",
                    "La cabecera Idempotency-Key no puede exceder 128 caracteres.",
                    400);
            }
        }

        var original = await repository.GetByIdAsync(tenantId, command.PrescriptionId, cancellationToken);
        if (original is null)
        {
            return Result<CancelAndDuplicatePrescriptionResponse>.Failure(
                "RX_NOT_FOUND",
                "Prescripcion no encontrada en esta clinica.",
                404);
        }

        if (original.AuthorAccountId != actor.AccountId)
        {
            return Result<CancelAndDuplicatePrescriptionResponse>.Failure(
                "FORBIDDEN_RX_AUTHOR",
                "Solo el especialista autor puede anular y duplicar esta receta (CU-07).",
                403);
        }

        var clinicalResult = await guardEvaluator.ValidateClinicalAccessAsync(
            tenantId,
            actor.AccountId,
            original.PatientId,
            original.RecordId,
            original.EncounterId,
            cancellationToken);
        if (!clinicalResult.IsSuccess)
        {
            return Result<CancelAndDuplicatePrescriptionResponse>.Failure(clinicalResult.Error);
        }

        if (normalizedKey is not null)
        {
            var existingDuplicate = await repository.FindByCancelDuplicateIdempotencyKeyAsync(
                tenantId,
                normalizedKey,
                cancellationToken);
            if (existingDuplicate is not null)
            {
                if (existingDuplicate.DuplicatedFromPrescriptionId != original.Id)
                {
                    return Result<CancelAndDuplicatePrescriptionResponse>.Failure(
                        "IDEMPOTENCY_KEY_CONFLICT",
                        "La clave Idempotency-Key ya fue utilizada en otra receta distinta.",
                        409);
                }

                return Result<CancelAndDuplicatePrescriptionResponse>.Success(
                    new CancelAndDuplicatePrescriptionResponse(
                        PrescriptionDto.FromDomain(original, includeAuditLog: true),
                        PrescriptionDto.FromDomain(existingDuplicate, includeAuditLog: true),
                        IdempotentReplay: true));
            }
        }

        var utcNow = clock.UtcNow;
        var cancelResult = original.Cancel(
            actor,
            command.Reason,
            utcNow,
            auditEventType: "CANCELLED_AND_DUPLICATED");
        if (!cancelResult.IsSuccess)
        {
            return Result<CancelAndDuplicatePrescriptionResponse>.Failure(cancelResult.Error!);
        }

        var newFolio = await repository.NextFolioAsync(
            tenantId,
            Gmt6Clock.GetYearGmt6(utcNow),
            cancellationToken);

        var duplicatedDraft = DomainPrescription.CreateDuplicatedDraftFrom(
            original,
            Guid.NewGuid(),
            newFolio,
            actor,
            validatedActor.Authority,
            clinicalResult.Value,
            normalizedKey,
            utcNow);

        var commit = await repository.SaveCancelAndDuplicateAsync(
            tenantId,
            original,
            duplicatedDraft,
            cancellationToken);

        return Result<CancelAndDuplicatePrescriptionResponse>.Success(
            new CancelAndDuplicatePrescriptionResponse(
                PrescriptionDto.FromDomain(commit.CancelledOriginal, includeAuditLog: true),
                PrescriptionDto.FromDomain(commit.DuplicatedDraft, includeAuditLog: true),
                commit.IdempotentReplay));
    }
}
