using Prescription.Domain.Entities;

namespace Prescription.Application.Ports;

public interface IGlobalMedicationCatalogRepository
{
    Task<IReadOnlyList<GlobalMedication>> SearchAsync(
        string? query,
        int limit,
        bool includeInactive,
        CancellationToken cancellationToken = default);

    Task<GlobalMedication?> GetByIdAsync(Guid medicationId, CancellationToken cancellationToken = default);

    Task<bool> ExistsByCodeAsync(string normalizedCode, CancellationToken cancellationToken = default);

    Task AddAsync(GlobalMedication medication, CancellationToken cancellationToken = default);

    Task UpdateAsync(GlobalMedication medication, CancellationToken cancellationToken = default);
}
