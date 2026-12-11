using Prescription.Domain.Common;
using Prescription.Domain.ValueObjects;

namespace Prescription.Domain.Entities;

public sealed class Prescription
{
    private readonly List<PrescriptionItem> _items = [];
    private readonly List<PrescriptionAuditEvent> _auditEvents = [];

    private Prescription()
    {
    }

    public Guid Id { get; private set; }
    public string Folio { get; private set; } = string.Empty;
    public Guid TenantId { get; private set; }
    public Guid RecordId { get; private set; }
    public Guid PatientId { get; private set; }
    public Guid EncounterId { get; private set; }

    public Guid AuthorAccountId { get; private set; }
    public string AuthorName { get; private set; } = string.Empty;
    public string AuthorSpecialty { get; private set; } = string.Empty;
    public string? AuthorLicenseCode { get; private set; }
    public string? AuthorTitle { get; private set; }

    public string PatientDisplayName { get; private set; } = string.Empty;
    public string? PatientCode { get; private set; }
    public string ClinicDisplayName { get; private set; } = string.Empty;

    public PrescriptionStatus Status { get; private set; }
    public string GeneralInstructions { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public DateTimeOffset? IssuedAtUtc { get; private set; }

    public DateTimeOffset? CancelledAtUtc { get; private set; }
    public Guid? CancelledByAccountId { get; private set; }
    public string? CancelledByName { get; private set; }
    public string? CancellationReason { get; private set; }

    public Guid? DuplicatedFromPrescriptionId { get; private set; }
    public string? CancelDuplicateIdempotencyKey { get; private set; }

    public IReadOnlyCollection<PrescriptionItem> Items => _items.AsReadOnly();
    public IReadOnlyCollection<PrescriptionAuditEvent> AuditEvents => _auditEvents.AsReadOnly();

    public static Result<Prescription> CreateDraft(
        Guid id,
        string folio,
        Guid tenantId,
        Guid recordId,
        Guid patientId,
        Guid encounterId,
        PrescriptionActorContext author,
        PrescriberAuthority authority,
        ClinicalPrescriptionAccessDecision clinicalContext,
        IReadOnlyCollection<PrescriptionItemDraft> items,
        string? generalInstructions,
        DateTimeOffset utcNow)
    {
        if (id == Guid.Empty || tenantId == Guid.Empty || recordId == Guid.Empty || patientId == Guid.Empty || encounterId == Guid.Empty)
        {
            return Result<Prescription>.Failure(
                "INVALID_RX_IDENTIFIERS",
                "Los identificadores de tenant, paciente, expediente y atencion son obligatorios.",
                400);
        }

        if (string.IsNullOrWhiteSpace(folio))
        {
            return Result<Prescription>.Failure(
                "INVALID_RX_FOLIO",
                "El folio de la prescripcion es obligatorio.",
                400);
        }

        var normalizedItemsResult = NormalizeItems(items, requireReadyForIssue: false);
        if (!normalizedItemsResult.IsSuccess)
        {
            return Result<Prescription>.Failure(normalizedItemsResult.Error);
        }

        var instructions = NormalizeInstructions(generalInstructions);
        if (instructions is null)
        {
            return Result<Prescription>.Failure(
                "INVALID_RX_INSTRUCTIONS",
                "Las indicaciones generales no pueden exceder 2000 caracteres.",
                400);
        }

        var entity = new Prescription
        {
            Id = id,
            Folio = folio.Trim(),
            TenantId = tenantId,
            RecordId = recordId,
            PatientId = patientId,
            EncounterId = encounterId,
            AuthorAccountId = author.AccountId,
            AuthorName = NormalizeAuthorName(author.FullName),
            AuthorSpecialty = NormalizeText(authority.Specialty, "Especialidad clinica"),
            AuthorLicenseCode = TrimOrNull(authority.LicenseCode),
            AuthorTitle = TrimOrNull(authority.Title),
            PatientDisplayName = NormalizeText(clinicalContext.PatientDisplayName, "Paciente clinico"),
            PatientCode = TrimOrNull(clinicalContext.PatientCode),
            ClinicDisplayName = NormalizeText(clinicalContext.ClinicDisplayName, "Clinica SaaS Vital"),
            Status = PrescriptionStatus.BORRADOR,
            GeneralInstructions = instructions,
            CreatedAtUtc = utcNow,
            UpdatedAtUtc = utcNow,
        };

        entity.ReplaceItems(normalizedItemsResult.Value);
        entity._auditEvents.Add(new PrescriptionAuditEvent(
            Guid.NewGuid(),
            entity.Id,
            entity.TenantId,
            "CREATED_DRAFT",
            author.AccountId,
            entity.AuthorName,
            author.Role,
            utcNow,
            "Borrador de prescripcion creado."));

        return Result<Prescription>.Success(entity);
    }

    public Result UpdateDraft(
        PrescriptionActorContext actor,
        IReadOnlyCollection<PrescriptionItemDraft> items,
        string? generalInstructions,
        DateTimeOffset utcNow)
    {
        if (Status != PrescriptionStatus.BORRADOR)
        {
            return Result.Failure(
                "RX_IMMUTABLE",
                "Las recetas emitidas o anuladas no admiten edicion ordinaria (CU-07 A3).",
                409);
        }

        if (actor.AccountId != AuthorAccountId)
        {
            return Result.Failure(
                "FORBIDDEN_RX_AUTHOR",
                "Solo el especialista autor puede modificar este borrador.",
                403);
        }

        var normalizedItemsResult = NormalizeItems(items, requireReadyForIssue: false);
        if (!normalizedItemsResult.IsSuccess)
        {
            return Result.Failure(normalizedItemsResult.Error);
        }

        var instructions = NormalizeInstructions(generalInstructions);
        if (instructions is null)
        {
            return Result.Failure(
                "INVALID_RX_INSTRUCTIONS",
                "Las indicaciones generales no pueden exceder 2000 caracteres.",
                400);
        }

        ReplaceItems(normalizedItemsResult.Value);
        GeneralInstructions = instructions;
        UpdatedAtUtc = utcNow;

        _auditEvents.Add(new PrescriptionAuditEvent(
            Guid.NewGuid(),
            Id,
            TenantId,
            "UPDATED_DRAFT",
            actor.AccountId,
            NormalizeAuthorName(actor.FullName),
            actor.Role,
            utcNow,
            $"Borrador actualizado ({_items.Count} medicamentos)."));

        return Result.Success();
    }

    public Result Issue(
        PrescriptionActorContext actor,
        PrescriberAuthority authority,
        ClinicalPrescriptionAccessDecision clinicalContext,
        DateTimeOffset utcNow,
        IReadOnlyCollection<PrescriptionItemDraft>? itemsOverride = null,
        string? generalInstructionsOverride = null)
    {
        if (Status != PrescriptionStatus.BORRADOR)
        {
            return Result.Failure(
                Status == PrescriptionStatus.EMITIDA ? "RX_ALREADY_ISSUED" : "RX_NOT_DRAFT",
                "Solo las recetas en estado BORRADOR pueden emitirse (CU-07).",
                409);
        }

        if (actor.AccountId != AuthorAccountId)
        {
            return Result.Failure(
                "FORBIDDEN_RX_AUTHOR",
                "Solo el especialista autor puede emitir este borrador.",
                403);
        }

        if (!authority.IsFound || !authority.AccountActive)
        {
            return Result.Failure(
                "PRESCRIBER_INACTIVE",
                "La cuenta del especialista no esta habilitada para emitir recetas.",
                403);
        }

        if (!authority.CanPrescribe || string.IsNullOrWhiteSpace(authority.LicenseCode))
        {
            return Result.Failure(
                "PRESCRIPTION_PERMISSION_REQUIRED",
                "No puedes emitir recetas: requieres permiso habilitado por AdminClinica y atribucion profesional registrada (CU-07 A1 / CU-14).",
                403);
        }

        IReadOnlyCollection<PrescriptionItemDraft> candidateItems = itemsOverride is not null
            ? itemsOverride
            : _items
                .OrderBy(i => i.SortOrder)
                .Select(i => new PrescriptionItemDraft(i.Medication, i.Dose, i.Frequency, i.Duration, i.Notes, i.MedicationCatalogId))
                .ToList();

        var validatedItemsResult = NormalizeItems(candidateItems, requireReadyForIssue: true);
        if (!validatedItemsResult.IsSuccess)
        {
            return Result.Failure(validatedItemsResult.Error);
        }

        if (generalInstructionsOverride is not null)
        {
            var instructions = NormalizeInstructions(generalInstructionsOverride);
            if (instructions is null)
            {
                return Result.Failure(
                    "INVALID_RX_INSTRUCTIONS",
                    "Las indicaciones generales no pueden exceder 2000 caracteres.",
                    400);
            }

            GeneralInstructions = instructions;
        }

        ReplaceItems(validatedItemsResult.Value);

        // Congela snapshot historico inmutable al emitir para preservar fidelidad documental ante cambios futuros.
        AuthorName = NormalizeAuthorName(actor.FullName);
        AuthorSpecialty = NormalizeText(authority.Specialty, AuthorSpecialty);
        AuthorLicenseCode = authority.LicenseCode.Trim();
        AuthorTitle = TrimOrNull(authority.Title) ?? AuthorTitle;
        PatientDisplayName = NormalizeText(clinicalContext.PatientDisplayName, PatientDisplayName);
        PatientCode = TrimOrNull(clinicalContext.PatientCode) ?? PatientCode;
        ClinicDisplayName = NormalizeText(clinicalContext.ClinicDisplayName, ClinicDisplayName);

        Status = PrescriptionStatus.EMITIDA;
        IssuedAtUtc = utcNow;
        UpdatedAtUtc = utcNow;

        _auditEvents.Add(new PrescriptionAuditEvent(
            Guid.NewGuid(),
            Id,
            TenantId,
            "ISSUED",
            actor.AccountId,
            AuthorName,
            actor.Role,
            utcNow,
            $"Receta emitida ({AuthorLicenseCode})."));

        return Result.Success();
    }

    public Result Cancel(
        PrescriptionActorContext actor,
        string? reason,
        DateTimeOffset utcNow,
        string auditEventType = "CANCELLED")
    {
        if (Status != PrescriptionStatus.EMITIDA)
        {
            return Result.Failure(
                "RX_NOT_ISSUED",
                "Solo pueden anularse recetas en estado EMITIDA (CU-07 A4).",
                409);
        }

        if (actor.AccountId != AuthorAccountId)
        {
            return Result.Failure(
                "FORBIDDEN_RX_AUTHOR",
                "Solo el especialista autor puede anular esta receta emitida.",
                403);
        }

        var trimmedReason = reason?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedReason))
        {
            return Result.Failure(
                "CANCELLATION_REASON_REQUIRED",
                "El motivo de anulacion es obligatorio (CU-07 A4).",
                400);
        }

        if (trimmedReason.Length > 500)
        {
            return Result.Failure(
                "CANCELLATION_REASON_TOO_LONG",
                "El motivo de anulacion no puede exceder 500 caracteres.",
                400);
        }

        Status = PrescriptionStatus.ANULADA;
        CancelledAtUtc = utcNow;
        CancelledByAccountId = actor.AccountId;
        CancelledByName = NormalizeAuthorName(actor.FullName);
        CancellationReason = trimmedReason;
        UpdatedAtUtc = utcNow;

        _auditEvents.Add(new PrescriptionAuditEvent(
            Guid.NewGuid(),
            Id,
            TenantId,
            auditEventType,
            actor.AccountId,
            CancelledByName,
            actor.Role,
            utcNow,
            $"Motivo: {trimmedReason}"));

        return Result.Success();
    }

    public static Prescription CreateDuplicatedDraftFrom(
        Prescription cancelledOriginal,
        Guid newDraftId,
        string newFolio,
        PrescriptionActorContext actor,
        PrescriberAuthority authority,
        ClinicalPrescriptionAccessDecision clinicalContext,
        string? idempotencyKey,
        DateTimeOffset utcNow)
    {
        var draft = new Prescription
        {
            Id = newDraftId,
            Folio = newFolio.Trim(),
            TenantId = cancelledOriginal.TenantId,
            RecordId = cancelledOriginal.RecordId,
            PatientId = cancelledOriginal.PatientId,
            EncounterId = cancelledOriginal.EncounterId,
            AuthorAccountId = actor.AccountId,
            AuthorName = NormalizeAuthorName(actor.FullName),
            AuthorSpecialty = NormalizeText(authority.Specialty, cancelledOriginal.AuthorSpecialty),
            AuthorLicenseCode = TrimOrNull(authority.LicenseCode),
            AuthorTitle = TrimOrNull(authority.Title),
            PatientDisplayName = NormalizeText(clinicalContext.PatientDisplayName, cancelledOriginal.PatientDisplayName),
            PatientCode = TrimOrNull(clinicalContext.PatientCode) ?? cancelledOriginal.PatientCode,
            ClinicDisplayName = NormalizeText(clinicalContext.ClinicDisplayName, cancelledOriginal.ClinicDisplayName),
            Status = PrescriptionStatus.BORRADOR,
            GeneralInstructions = cancelledOriginal.GeneralInstructions,
            CreatedAtUtc = utcNow,
            UpdatedAtUtc = utcNow,
            DuplicatedFromPrescriptionId = cancelledOriginal.Id,
            CancelDuplicateIdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim(),
        };

        var copiedItems = cancelledOriginal.Items
            .OrderBy(i => i.SortOrder)
            .Select(i => new PrescriptionItemDraft(i.Medication, i.Dose, i.Frequency, i.Duration, i.Notes, i.MedicationCatalogId))
            .ToList();

        var normalized = NormalizeItems(copiedItems, requireReadyForIssue: false).Value;
        draft.ReplaceItems(normalized);
        draft._auditEvents.Add(new PrescriptionAuditEvent(
            Guid.NewGuid(),
            draft.Id,
            draft.TenantId,
            "DUPLICATED_DRAFT",
            actor.AccountId,
            draft.AuthorName,
            actor.Role,
            utcNow,
            $"Nuevo borrador duplicado desde receta anulada {cancelledOriginal.Folio}."));

        return draft;
    }

    public static Prescription ReconstituteSeed(
        Guid id,
        string folio,
        Guid tenantId,
        Guid recordId,
        Guid patientId,
        Guid encounterId,
        Guid authorAccountId,
        string authorName,
        string authorSpecialty,
        string authorLicenseCode,
        string authorTitle,
        string patientDisplayName,
        string patientCode,
        string clinicDisplayName,
        IReadOnlyCollection<PrescriptionItemDraft> items,
        string generalInstructions,
        DateTimeOffset createdAtUtc,
        DateTimeOffset issuedAtUtc)
    {
        var rx = new Prescription
        {
            Id = id,
            Folio = folio,
            TenantId = tenantId,
            RecordId = recordId,
            PatientId = patientId,
            EncounterId = encounterId,
            AuthorAccountId = authorAccountId,
            AuthorName = authorName,
            AuthorSpecialty = authorSpecialty,
            AuthorLicenseCode = authorLicenseCode,
            AuthorTitle = authorTitle,
            PatientDisplayName = patientDisplayName,
            PatientCode = patientCode,
            ClinicDisplayName = clinicDisplayName,
            Status = PrescriptionStatus.EMITIDA,
            GeneralInstructions = generalInstructions,
            CreatedAtUtc = createdAtUtc,
            UpdatedAtUtc = issuedAtUtc,
            IssuedAtUtc = issuedAtUtc,
        };

        var normalized = NormalizeItems(items, requireReadyForIssue: true).Value;
        rx.ReplaceItems(normalized);
        rx._auditEvents.Add(new PrescriptionAuditEvent(
            Guid.NewGuid(),
            rx.Id,
            rx.TenantId,
            "ISSUED",
            authorAccountId,
            authorName,
            OrgRole.ESPECIALISTA,
            issuedAtUtc,
            $"Receta emitida ({authorLicenseCode})."));

        return rx;
    }

    private void ReplaceItems(IReadOnlyList<PrescriptionItemDraft> normalized)
    {
        _items.Clear();
        for (var i = 0; i < normalized.Count; i++)
        {
            var item = normalized[i];
            _items.Add(new PrescriptionItem(
                Guid.NewGuid(),
                Id,
                i + 1,
                item.Medication,
                item.Dose,
                item.Frequency,
                item.Duration,
                item.Notes,
                item.MedicationCatalogId));
        }
    }

    private static Result<IReadOnlyList<PrescriptionItemDraft>> NormalizeItems(
        IReadOnlyCollection<PrescriptionItemDraft>? items,
        bool requireReadyForIssue)
    {
        var list = items?.ToList() ?? [];
        if (list.Count > 50)
        {
            return Result<IReadOnlyList<PrescriptionItemDraft>>.Failure(
                "INVALID_RX_ITEMS",
                "Una prescripcion no puede incluir mas de 50 medicamentos.",
                400);
        }

        if (requireReadyForIssue && list.Count == 0)
        {
            return Result<IReadOnlyList<PrescriptionItemDraft>>.Failure(
                "INVALID_RX_ITEMS",
                "Incluye al menos un medicamento con dosis, frecuencia y duracion completos antes de emitir (CU-07 A2).",
                400);
        }

        var normalized = new List<PrescriptionItemDraft>(list.Count);
        foreach (var raw in list)
        {
            var medication = raw.Medication?.Trim() ?? string.Empty;
            var dose = raw.Dose?.Trim() ?? string.Empty;
            var frequency = raw.Frequency?.Trim() ?? string.Empty;
            var duration = raw.Duration?.Trim() ?? string.Empty;
            var notes = string.IsNullOrWhiteSpace(raw.Notes) ? null : raw.Notes.Trim();

            if (requireReadyForIssue &&
                (string.IsNullOrEmpty(medication) ||
                 string.IsNullOrEmpty(dose) ||
                 string.IsNullOrEmpty(frequency) ||
                 string.IsNullOrEmpty(duration)))
            {
                return Result<IReadOnlyList<PrescriptionItemDraft>>.Failure(
                    "INVALID_RX_ITEMS",
                    "Cada medicamento debe incluir nombre, dosis, frecuencia y duracion obligatorios antes de emitir (CU-07 A2).",
                    400);
            }

            if (medication.Length > 200 || dose.Length > 120 || frequency.Length > 120 || duration.Length > 120 || (notes?.Length ?? 0) > 500)
            {
                return Result<IReadOnlyList<PrescriptionItemDraft>>.Failure(
                    "INVALID_RX_ITEMS",
                    "Alguno de los campos del medicamento excede la longitud maxima permitida.",
                    400);
            }

            var catalogId = raw.MedicationCatalogId == Guid.Empty ? null : raw.MedicationCatalogId;
            normalized.Add(new PrescriptionItemDraft(medication, dose, frequency, duration, notes, catalogId));
        }

        return Result<IReadOnlyList<PrescriptionItemDraft>>.Success(normalized);
    }

    private static string? NormalizeInstructions(string? instructions)
    {
        var trimmed = instructions?.Trim() ?? string.Empty;
        return trimmed.Length > 2000 ? null : trimmed;
    }

    private static string NormalizeAuthorName(string? fullName) =>
        string.IsNullOrWhiteSpace(fullName) ? "Especialista" : fullName.Trim();

    private static string NormalizeText(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();

    private static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
