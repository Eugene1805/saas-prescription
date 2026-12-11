using Prescription.Application.Ports;
using Prescription.Domain.Common;
using Prescription.Domain.ValueObjects;

namespace Prescription.Application.Features.Medications;

public sealed class UpdateMedicationStatusHandler(
    IGlobalMedicationCatalogRepository repository,
    IClockPort clock)
{
    public async Task<Result<MedicationCatalogItemDto>> ExecuteAsync(
        PrescriptionActorContext actor,
        Guid medicationId,
        bool active,
        CancellationToken cancellationToken = default)
    {
        if (actor.Role != OrgRole.SUPER_ADMIN)
        {
            return Result<MedicationCatalogItemDto>.Failure(
                "FORBIDDEN_PLATFORM_ADMIN_REQUIRED",
                "Solo el administrador de plataforma (SUPER_ADMIN) puede actualizar el catalogo global de medicamentos.",
                403);
        }

        if (medicationId == Guid.Empty)
        {
            return Result<MedicationCatalogItemDto>.Failure(
                "INVALID_MEDICATION_ID",
                "El identificador del medicamento es invalido.",
                400);
        }

        var medication = await repository.GetByIdAsync(medicationId, cancellationToken);
        if (medication is null)
        {
            return Result<MedicationCatalogItemDto>.Failure(
                "MEDICATION_NOT_FOUND",
                "El medicamento solicitado no existe en el catalogo global.",
                404);
        }

        medication.SetActive(active, clock.UtcNow);
        await repository.UpdateAsync(medication, cancellationToken);

        return Result<MedicationCatalogItemDto>.Success(MedicationCatalogItemDto.FromDomain(medication));
    }
}
