using System.Globalization;
using System.Text;
using Prescription.Application.Ports;
using Prescription.Domain.Entities;

namespace Prescription.Infrastructure.Persistence.Global;

internal static class MedicationSearchMatcher
{
    public static IReadOnlyList<GlobalMedication> FilterAndRank(
        IEnumerable<GlobalMedication> source,
        string? query,
        int limit,
        bool includeInactive)
    {
        var items = includeInactive ? source : source.Where(m => m.Active);
        var normalizedQuery = Normalize(query);

        if (string.IsNullOrEmpty(normalizedQuery))
        {
            return items
                .OrderBy(m => m.DisplayName, StringComparer.OrdinalIgnoreCase)
                .Take(limit)
                .ToList();
        }

        return items
            .Select(m => new { Medication = m, Score = ComputeScore(m, normalizedQuery) })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Medication.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .Select(x => x.Medication)
            .ToList();
    }

    private static int ComputeScore(GlobalMedication med, string q)
    {
        var generic = Normalize(med.GenericName);
        var display = Normalize(med.DisplayName);
        var commercial = Normalize(med.CommercialName);
        var code = Normalize(med.Code);
        var presentation = Normalize(med.Presentation);

        if (generic.StartsWith(q, StringComparison.Ordinal) || display.StartsWith(q, StringComparison.Ordinal))
        {
            return 100;
        }

        if (commercial.StartsWith(q, StringComparison.Ordinal) || code.StartsWith(q, StringComparison.Ordinal))
        {
            return 80;
        }

        if (display.Contains(q, StringComparison.Ordinal) || generic.Contains(q, StringComparison.Ordinal))
        {
            return 60;
        }

        if (commercial.Contains(q, StringComparison.Ordinal) ||
            presentation.Contains(q, StringComparison.Ordinal) ||
            code.Contains(q, StringComparison.Ordinal))
        {
            return 40;
        }

        return 0;
    }

    internal static string Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var decomposed = input.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(ch);
            }
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}

public sealed class InMemoryGlobalMedicationCatalogRepository : IGlobalMedicationCatalogRepository
{
    private readonly List<GlobalMedication> _items = [.. GlobalMedicationCatalogSeed.CreateInitialCatalog()];
    private readonly object _gate = new();

    public Task<IReadOnlyList<GlobalMedication>> SearchAsync(
        string? query,
        int limit,
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult(MedicationSearchMatcher.FilterAndRank(_items, query, limit, includeInactive));
        }
    }

    public Task<GlobalMedication?> GetByIdAsync(Guid medicationId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_items.FirstOrDefault(m => m.Id == medicationId));
        }
    }

    public Task<bool> ExistsByCodeAsync(string normalizedCode, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_items.Any(m => string.Equals(m.Code, normalizedCode, StringComparison.OrdinalIgnoreCase)));
        }
    }

    public Task AddAsync(GlobalMedication medication, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _items.Add(medication);
        }

        return Task.CompletedTask;
    }

    public Task UpdateAsync(GlobalMedication medication, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
