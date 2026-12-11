using Prescription.Application.Ports;
using Prescription.Domain.Common;
using Prescription.Domain.Entities;
using Prescription.Domain.ValueObjects;

namespace Prescription.Application.Features.Medications;

public sealed class CreateMedicationHandler(
    IGlobalMedicationCatalogRepository repository,
    IClockPort clock)
{
    public async Task<Result<MedicationCatalogItemDto>> ExecuteAsync(
        PrescriptionActorContext actor,
        CreateMedicationCommand command,
        CancellationToken cancellationToken = default)
    {
        if (actor.Role != OrgRole.SUPER_ADMIN)
        {
            return Result<MedicationCatalogItemDto>.Failure(
                "FORBIDDEN_PLATFORM_ADMIN_REQUIRED",
                "Solo el administrador de plataforma (SUPER_ADMIN) puede administrar el catalogo global de medicamentos.",
                403);
        }

        var candidate = GlobalMedication.Create(
            Guid.NewGuid(),
            command.Code,
            command.GenericName,
            command.CommercialName,
            command.Presentation,
            command.DisplayName,
            command.AdministrationRoute,
            command.SuggestedDose,
            command.SuggestedFrequency,
            command.SuggestedDuration,
            clock.UtcNow);

        if (!candidate.IsSuccess)
        {
            return Result<MedicationCatalogItemDto>.Failure(candidate.Error);
        }

        if (await repository.ExistsByCodeAsync(candidate.Value.Code, cancellationToken))
        {
            return Result<MedicationCatalogItemDto>.Failure(
                "MEDICATION_CODE_ALREADY_EXISTS",
                $"Ya existe un medicamento registrado con la clave '{candidate.Value.Code}'.",
                409);
        }

        await repository.AddAsync(candidate.Value, cancellationToken);
        return Result<MedicationCatalogItemDto>.Success(MedicationCatalogItemDto.FromDomain(candidate.Value));
    }
}
