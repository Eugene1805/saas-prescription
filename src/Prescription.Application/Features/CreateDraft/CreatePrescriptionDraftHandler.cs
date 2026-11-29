using Prescription.Application.Features.Shared;
using Prescription.Application.Ports;
using Prescription.Domain.Common;
using Prescription.Domain.ValueObjects;
using DomainPrescription = Prescription.Domain.Entities.Prescription;

namespace Prescription.Application.Features.CreateDraft;

public sealed record CreatePrescriptionDraftCommand(
    Guid PatientId,
    Guid RecordId,
    Guid EncounterId,
    IReadOnlyCollection<PrescriptionItemInputDto>? Items,
    string? GeneralInstructions);

public sealed class CreatePrescriptionDraftHandler(
    PrescriptionGuardEvaluator guardEvaluator,
    IPrescriptionRepository repository,
    IClockPort clock)
{
    public async Task<Result<PrescriptionDto>> ExecuteAsync(
        PrescriptionActorContext actor,
        CreatePrescriptionDraftCommand command,
        CancellationToken cancellationToken)
    {
        var actorValidation = await guardEvaluator.ValidateActiveSpecialistAsync(actor, cancellationToken);
        if (!actorValidation.IsSuccess)
        {
            return Result<PrescriptionDto>.Failure(actorValidation.Error);
        }

        if (command.PatientId == Guid.Empty || command.RecordId == Guid.Empty || command.EncounterId == Guid.Empty)
        {
            return Result<PrescriptionDto>.Failure(
                "INVALID_RX_IDENTIFIERS",
                "Los campos patientId, recordId y encounterId son obligatorios y deben ser UUID validos.",
                400);
        }

        var validatedActor = actorValidation.Value;
        var clinicalResult = await guardEvaluator.ValidateClinicalAccessAsync(
            validatedActor.TenantId,
            actor.AccountId,
            command.PatientId,
            command.RecordId,
            command.EncounterId,
            cancellationToken);
        if (!clinicalResult.IsSuccess)
        {
            return Result<PrescriptionDto>.Failure(clinicalResult.Error);
        }

        var utcNow = clock.UtcNow;
        var folio = await repository.NextFolioAsync(
            validatedActor.TenantId,
            Gmt6Clock.GetYearGmt6(utcNow),
            cancellationToken);

        var created = DomainPrescription.CreateDraft(
            Guid.NewGuid(),
            folio,
            validatedActor.TenantId,
            command.RecordId,
            command.PatientId,
            command.EncounterId,
            actor,
            validatedActor.Authority,
            clinicalResult.Value,
            PrescriptionDto.ToDraftItems(command.Items),
            command.GeneralInstructions,
            utcNow);

        if (!created.IsSuccess)
        {
            return Result<PrescriptionDto>.Failure(created.Error);
        }

        await repository.AddAsync(created.Value, cancellationToken);
        return Result<PrescriptionDto>.Success(PrescriptionDto.FromDomain(created.Value, includeAuditLog: true));
    }
}
