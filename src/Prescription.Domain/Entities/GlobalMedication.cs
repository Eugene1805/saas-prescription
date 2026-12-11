using Prescription.Domain.Common;

namespace Prescription.Domain.Entities;

public sealed class GlobalMedication
{
    private GlobalMedication()
    {
    }

    private GlobalMedication(
        Guid id,
        string code,
        string genericName,
        string? commercialName,
        string presentation,
        string displayName,
        string administrationRoute,
        string suggestedDose,
        string suggestedFrequency,
        string suggestedDuration,
        bool active,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc)
    {
        Id = id;
        Code = code;
        GenericName = genericName;
        CommercialName = commercialName;
        Presentation = presentation;
        DisplayName = displayName;
        AdministrationRoute = administrationRoute;
        SuggestedDose = suggestedDose;
        SuggestedFrequency = suggestedFrequency;
        SuggestedDuration = suggestedDuration;
        Active = active;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = updatedAtUtc;
    }

    public Guid Id { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string GenericName { get; private set; } = string.Empty;
    public string? CommercialName { get; private set; }
    public string Presentation { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string AdministrationRoute { get; private set; } = string.Empty;
    public string SuggestedDose { get; private set; } = string.Empty;
    public string SuggestedFrequency { get; private set; } = string.Empty;
    public string SuggestedDuration { get; private set; } = string.Empty;
    public bool Active { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static Result<GlobalMedication> Create(
        Guid id,
        string? code,
        string? genericName,
        string? commercialName,
        string? presentation,
        string? displayName,
        string? administrationRoute,
        string? suggestedDose,
        string? suggestedFrequency,
        string? suggestedDuration,
        DateTimeOffset utcNow,
        bool active = true)
    {
        if (id == Guid.Empty)
        {
            return Result<GlobalMedication>.Failure(
                "INVALID_MEDICATION_ID",
                "El identificador del medicamento es obligatorio.",
                400);
        }

        var normalizedCode = code?.Trim().ToUpperInvariant() ?? string.Empty;
        var normalizedGeneric = genericName?.Trim() ?? string.Empty;
        var normalizedCommercial = string.IsNullOrWhiteSpace(commercialName) ? null : commercialName.Trim();
        var normalizedPresentation = presentation?.Trim() ?? string.Empty;
        var normalizedDisplay = string.IsNullOrWhiteSpace(displayName)
            ? BuildDisplayName(normalizedGeneric, normalizedPresentation)
            : displayName.Trim();
        var normalizedRoute = string.IsNullOrWhiteSpace(administrationRoute) ? "Oral" : administrationRoute.Trim();
        var normalizedDose = suggestedDose?.Trim() ?? string.Empty;
        var normalizedFreq = suggestedFrequency?.Trim() ?? string.Empty;
        var normalizedDur = suggestedDuration?.Trim() ?? string.Empty;

        if (string.IsNullOrEmpty(normalizedCode) || normalizedCode.Length > 40)
        {
            return Result<GlobalMedication>.Failure(
                "INVALID_MEDICATION_CODE",
                "La clave del medicamento es obligatoria (maximo 40 caracteres).",
                400);
        }

        if (string.IsNullOrEmpty(normalizedGeneric) || normalizedGeneric.Length > 150)
        {
            return Result<GlobalMedication>.Failure(
                "INVALID_MEDICATION_NAME",
                "El nombre generico del medicamento es obligatorio (maximo 150 caracteres).",
                400);
        }

        if (normalizedCommercial is not null && normalizedCommercial.Length > 150)
        {
            return Result<GlobalMedication>.Failure(
                "INVALID_MEDICATION_NAME",
                "El nombre comercial no puede exceder 150 caracteres.",
                400);
        }

        if (string.IsNullOrEmpty(normalizedPresentation) || normalizedPresentation.Length > 120)
        {
            return Result<GlobalMedication>.Failure(
                "INVALID_MEDICATION_PRESENTATION",
                "La presentacion del medicamento es obligatoria (maximo 120 caracteres).",
                400);
        }

        if (normalizedDisplay.Length > 200 || normalizedRoute.Length > 60 ||
            normalizedDose.Length > 120 || normalizedFreq.Length > 120 || normalizedDur.Length > 120)
        {
            return Result<GlobalMedication>.Failure(
                "INVALID_MEDICATION_FIELDS",
                "Alguno de los campos del catalogo excede la longitud permitida.",
                400);
        }

        return Result<GlobalMedication>.Success(new GlobalMedication(
            id,
            normalizedCode,
            normalizedGeneric,
            normalizedCommercial,
            normalizedPresentation,
            normalizedDisplay,
            normalizedRoute,
            normalizedDose,
            normalizedFreq,
            normalizedDur,
            active,
            utcNow,
            utcNow));
    }

    public static GlobalMedication ReconstituteSeed(
        Guid id,
        string code,
        string genericName,
        string? commercialName,
        string presentation,
        string displayName,
        string administrationRoute,
        string suggestedDose,
        string suggestedFrequency,
        string suggestedDuration,
        DateTimeOffset utcNow) =>
        new(
            id,
            code,
            genericName,
            commercialName,
            presentation,
            displayName,
            administrationRoute,
            suggestedDose,
            suggestedFrequency,
            suggestedDuration,
            active: true,
            utcNow,
            utcNow);

    public void SetActive(bool active, DateTimeOffset utcNow)
    {
        Active = active;
        UpdatedAtUtc = utcNow;
    }

    private static string BuildDisplayName(string genericName, string presentation) =>
        string.IsNullOrWhiteSpace(presentation)
            ? genericName
            : $"{genericName} {presentation}";
}
