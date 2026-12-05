using Prescription.Application.Features.Shared;
using Prescription.Application.Ports;
using Prescription.Domain.Common;
using Prescription.Domain.ValueObjects;

namespace Prescription.Application.Features.Issue;

public sealed record IssuePrescriptionCommand(
    Guid PrescriptionId,
    IReadOnlyCollection<PrescriptionItemInputDto>? Items = null,
    string? GeneralInstructions = null);

public sealed class IssuePrescriptionHandler(
    PrescriptionGuardEvaluator guardEvaluator,
    IPrescriptionRepository repository,
    IClockPort clock)
{
    public async Task<Result<PrescriptionDto>> ExecuteAsync(
        PrescriptionActorContext actor,
        IssuePrescriptionCommand command,
        CancellationToken cancellationToken)
    {
        var actorValidation = await guardEvaluator.ValidateActiveSpecialistAsync(actor, cancellationToken);
        if (!actorValidation.IsSuccess)
        {
            return Result<PrescriptionDto>.Failure(actorValidation.Error);
        }

        var validatedActor = actorValidation.Value;
        var rx = await repository.GetByIdAsync(validatedActor.TenantId, command.PrescriptionId, cancellationToken);
        if (rx is null)
        {
            return Result<PrescriptionDto>.Failure("RX_NOT_FOUND", "Prescripcion no encontrada en esta clinica.", 404);
        }

        if (rx.Status == PrescriptionStatus.BORRADOR && rx.AuthorAccountId != actor.AccountId)
        {
            return Result<PrescriptionDto>.Failure(
                "FORBIDDEN_RX_AUTHOR",
                "Solo el especialista autor puede emitir este borrador.",
                403);
        }

        var clinicalResult = await guardEvaluator.ValidateClinicalAccessAsync(
            validatedActor,
            rx.PatientId,
            rx.RecordId,
            rx.EncounterId,
            cancellationToken);
        if (!clinicalResult.IsSuccess)
        {
            return Result<PrescriptionDto>.Failure(clinicalResult.Error);
        }

        var itemsOverride = command.Items is not null ? PrescriptionDto.ToDraftItems(command.Items) : null;
        var issueResult = rx.Issue(
            actor with { FullName = validatedActor.Authority.FullName ?? actor.FullName },
            validatedActor.Authority,
            clinicalResult.Value,
            clock.UtcNow,
            itemsOverride,
            command.GeneralInstructions);
        if (!issueResult.IsSuccess)
        {
            return Result<PrescriptionDto>.Failure(issueResult.Error!);
        }

        var saved = await repository.UpdateAsync(rx, cancellationToken);
        if (!saved)
        {
            return Result<PrescriptionDto>.Failure(
                "RX_CONCURRENCY_CONFLICT",
                "La prescripcion cambio de estado concurrentemente. Vuelve a consultarla.",
                409);
        }

        return Result<PrescriptionDto>.Success(PrescriptionDto.FromDomain(rx, includeAuditLog: true));
    }
}
