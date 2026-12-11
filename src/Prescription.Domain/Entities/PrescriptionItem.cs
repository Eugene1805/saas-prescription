namespace Prescription.Domain.Entities;

public sealed record PrescriptionItemDraft(
    string Medication,
    string Dose,
    string Frequency,
    string Duration,
    string? Notes,
    Guid? MedicationCatalogId = null);

public sealed class PrescriptionItem
{
    private PrescriptionItem()
    {
    }

    internal PrescriptionItem(
        Guid id,
        Guid prescriptionId,
        int sortOrder,
        string medication,
        string dose,
        string frequency,
        string duration,
        string? notes,
        Guid? medicationCatalogId = null)
    {
        Id = id;
        PrescriptionId = prescriptionId;
        SortOrder = sortOrder;
        Medication = medication;
        Dose = dose;
        Frequency = frequency;
        Duration = duration;
        Notes = notes;
        MedicationCatalogId = medicationCatalogId;
    }

    public Guid Id { get; private set; }
    public Guid PrescriptionId { get; private set; }
    public int SortOrder { get; private set; }
    public Guid? MedicationCatalogId { get; private set; }
    public string Medication { get; private set; } = string.Empty;
    public string Dose { get; private set; } = string.Empty;
    public string Frequency { get; private set; } = string.Empty;
    public string Duration { get; private set; } = string.Empty;
    public string? Notes { get; private set; }
}
