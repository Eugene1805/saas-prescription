using Prescription.Application.Ports;
using Prescription.Domain.Common;
using Prescription.Domain.ValueObjects;

namespace Prescription.Application.Features.Medications;

public sealed class SearchMedicationsHandler(IGlobalMedicationCatalogRepository repository)
{
    public async Task<Result<MedicationCatalogSearchResponse>> ExecuteAsync(
        PrescriptionActorContext actor,
        string? query,
        int limit = 15,
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        if (actor.AccountId == Guid.Empty)
        {
            return Result<MedicationCatalogSearchResponse>.Failure(
                "UNAUTHORIZED",
                "Autenticacion requerida para consultar el catalogo global de medicamentos.",
                401);
        }

        var boundedLimit = Math.Clamp(limit <= 0 ? 15 : limit, 1, 50);
        var normalizedQuery = query?.Trim() ?? string.Empty;
        var allowInactive = includeInactive && actor.Role == OrgRole.SUPER_ADMIN;

        var matches = await repository.SearchAsync(
            normalizedQuery,
            boundedLimit,
            allowInactive,
            cancellationToken);

        return Result<MedicationCatalogSearchResponse>.Success(new MedicationCatalogSearchResponse(
            matches.Count,
            normalizedQuery,
            matches.Select(MedicationCatalogItemDto.FromDomain).ToList()));
    }
}
