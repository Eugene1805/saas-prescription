using Prescription.Domain.Common;
using Prescription.Domain.Entities;

namespace Prescription.Application.Features.Medications;

public sealed record MedicationCatalogItemDto(
    Guid Id,
    string Code,
    string GenericName,
    string? CommercialName,
    string Presentation,
    string DisplayName,
    string AdministrationRoute,
    string SuggestedDose,
    string SuggestedFrequency,
    string SuggestedDuration,
    bool Active,
    string UpdatedAtGmt6)
{
    public static MedicationCatalogItemDto FromDomain(GlobalMedication entity) =>
        new(
            entity.Id,
            entity.Code,
            entity.GenericName,
            entity.CommercialName,
            entity.Presentation,
            entity.DisplayName,
            entity.AdministrationRoute,
            entity.SuggestedDose,
            entity.SuggestedFrequency,
            entity.SuggestedDuration,
            entity.Active,
            Gmt6Clock.FormatIsoGmt6(entity.UpdatedAtUtc));
}

public sealed record MedicationCatalogSearchResponse(
    int Total,
    string Query,
    IReadOnlyList<MedicationCatalogItemDto> Items);

public sealed record CreateMedicationCommand(
    string? Code,
    string? GenericName,
    string? CommercialName,
    string? Presentation,
    string? DisplayName,
    string? AdministrationRoute,
    string? SuggestedDose,
    string? SuggestedFrequency,
    string? SuggestedDuration);
