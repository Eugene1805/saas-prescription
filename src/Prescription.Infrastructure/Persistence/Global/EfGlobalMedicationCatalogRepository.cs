using Microsoft.EntityFrameworkCore;
using Prescription.Application.Ports;
using Prescription.Domain.Entities;

namespace Prescription.Infrastructure.Persistence.Global;

public sealed class EfGlobalMedicationCatalogRepository(GlobalMedicationCatalogDbContext dbContext)
    : IGlobalMedicationCatalogRepository
{
    public async Task<IReadOnlyList<GlobalMedication>> SearchAsync(
        string? query,
        int limit,
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var all = await dbContext.Medications
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return MedicationSearchMatcher.FilterAndRank(all, query, limit, includeInactive);
    }

    public Task<GlobalMedication?> GetByIdAsync(Guid medicationId, CancellationToken cancellationToken = default) =>
        dbContext.Medications.FirstOrDefaultAsync(m => m.Id == medicationId, cancellationToken);

    public Task<bool> ExistsByCodeAsync(string normalizedCode, CancellationToken cancellationToken = default) =>
        dbContext.Medications.AnyAsync(m => m.Code == normalizedCode, cancellationToken);

    public async Task AddAsync(GlobalMedication medication, CancellationToken cancellationToken = default)
    {
        await dbContext.Medications.AddAsync(medication, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(GlobalMedication medication, CancellationToken cancellationToken = default)
    {
        dbContext.Medications.Update(medication);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
