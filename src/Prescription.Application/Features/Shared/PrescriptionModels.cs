using Prescription.Domain.Common;
using Prescription.Domain.ValueObjects;
using DomainPrescription = Prescription.Domain.Entities.Prescription;
using PrescriptionItemDraft = Prescription.Domain.Entities.PrescriptionItemDraft;

namespace Prescription.Application.Features.Shared;

public sealed record PrescriptionItemInputDto(
    string? Medication,
    string? Dose,
    string? Frequency,
    string? Duration,
    string? Notes,
    Guid? MedicationCatalogId = null);

public sealed record PrescriptionItemDto(
    Guid Id,
    int SortOrder,
    string Medication,
    string Dose,
    string Frequency,
    string Duration,
    string? Notes,
    Guid? MedicationCatalogId = null);

public sealed record PrescriptionAuditEventDto(
    Guid Id,
    string EventType,
    Guid ActorAccountId,
    string ActorName,
    string ActorRole,
    string OccurredAtGmt6,
    string? Detail);

public sealed record PrescriptionDto(
    Guid Id,
    string Folio,
    Guid TenantId,
    Guid RecordId,
    Guid PatientId,
    Guid EncounterId,
    Guid AuthorAccountId,
    string AuthorName,
    string AuthorSpecialty,
    string? AuthorLicenseCode,
    string? AuthorTitle,
    string PatientDisplayName,
    string? PatientCode,
    string ClinicDisplayName,
    string Status,
    IReadOnlyList<PrescriptionItemDto> Items,
    string GeneralInstructions,
    string CreatedAtGmt6,
    string UpdatedAtGmt6,
    string? IssuedAtGmt6,
    string? CancelledAtGmt6,
    string? CancelledByName,
    string? CancellationReason,
    Guid? DuplicatedFromPrescriptionId,
    IReadOnlyList<PrescriptionAuditEventDto>? AuditLog = null)
{
    public static PrescriptionDto FromDomain(DomainPrescription rx, bool includeAuditLog = false) =>
        new(
            rx.Id,
            rx.Folio,
            rx.TenantId,
            rx.RecordId,
            rx.PatientId,
            rx.EncounterId,
            rx.AuthorAccountId,
            rx.AuthorName,
            rx.AuthorSpecialty,
            rx.AuthorLicenseCode,
            rx.AuthorTitle,
            rx.PatientDisplayName,
            rx.PatientCode,
            rx.ClinicDisplayName,
            rx.Status.ToString(),
            rx.Items
                .OrderBy(i => i.SortOrder)
                .Select(i => new PrescriptionItemDto(
                    i.Id,
                    i.SortOrder,
                    i.Medication,
                    i.Dose,
                    i.Frequency,
                    i.Duration,
                    i.Notes,
                    i.MedicationCatalogId))
                .ToList(),
            rx.GeneralInstructions,
            Gmt6Clock.FormatIsoGmt6(rx.CreatedAtUtc),
            Gmt6Clock.FormatIsoGmt6(rx.UpdatedAtUtc),
            rx.IssuedAtUtc is DateTimeOffset issued ? Gmt6Clock.FormatIsoGmt6(issued) : null,
            rx.CancelledAtUtc is DateTimeOffset cancelled ? Gmt6Clock.FormatIsoGmt6(cancelled) : null,
            rx.CancelledByName,
            rx.CancellationReason,
            rx.DuplicatedFromPrescriptionId,
            includeAuditLog
                ? rx.AuditEvents
                    .OrderByDescending(e => e.OccurredAtUtc)
                    .Select(e => new PrescriptionAuditEventDto(
                        e.Id,
                        e.EventType,
                        e.ActorAccountId,
                        e.ActorName,
                        e.ActorRole.ToString(),
                        Gmt6Clock.FormatIsoGmt6(e.OccurredAtUtc),
                        e.Detail))
                    .ToList()
                : null);

    internal static IReadOnlyList<PrescriptionItemDraft> ToDraftItems(
        IReadOnlyCollection<PrescriptionItemInputDto>? items)
    {
        if (items is null || items.Count == 0)
        {
            return [];
        }

        return items
            .Select(i => new PrescriptionItemDraft(
                i.Medication ?? string.Empty,
                i.Dose ?? string.Empty,
                i.Frequency ?? string.Empty,
                i.Duration ?? string.Empty,
                i.Notes,
                i.MedicationCatalogId))
            .ToList();
    }
}

public sealed record PrescriptionListResponse(
    int Total,
    IReadOnlyList<PrescriptionDto> Items);

public sealed record CancelAndDuplicatePrescriptionResponse(
    PrescriptionDto CancelledPrescription,
    PrescriptionDto DuplicatedDraft,
    bool IdempotentReplay);
