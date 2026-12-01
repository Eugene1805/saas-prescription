using Prescription.Application.Ports;
using Prescription.Domain.Common;
using Prescription.Domain.ValueObjects;
using DomainPrescription = Prescription.Domain.Entities.Prescription;

namespace Prescription.UnitTests;

internal sealed class StubClock(DateTimeOffset initialUtc) : IClockPort
{
    public DateTimeOffset UtcNow { get; set; } = initialUtc;
}

internal sealed class InMemoryTenantAccessStatePort : ITenantAccessStatePort
{
    private readonly Dictionary<Guid, TenantAccessState> _states = [];

    public bool ForceUnavailable { get; set; }

    public void SetState(TenantAccessState state) => _states[state.TenantId] = state;

    public Task<TenantAccessState> GetTenantStateAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        if (ForceUnavailable)
        {
            return Task.FromResult(
                new TenantAccessState(tenantId, TenantOperationalState.SUSPENDIDA, IsFound: false, IsAvailable: false));
        }

        if (_states.TryGetValue(tenantId, out var state))
        {
            return Task.FromResult(state);
        }

        return Task.FromResult(
            new TenantAccessState(tenantId, TenantOperationalState.SUSPENDIDA, IsFound: false, IsAvailable: true));
    }
}

internal sealed class InMemoryPrescriberAuthorityPort : IPrescriberAuthorityPort
{
    private readonly Dictionary<(Guid TenantId, Guid AccountId), PrescriberAuthority> _authorities = [];

    public bool ForceUnavailable { get; set; }

    public void SetAuthority(PrescriberAuthority authority) =>
        _authorities[(authority.TenantId, authority.AccountId)] = authority;

    public Task<PrescriberAuthority> GetPrescriberAuthorityAsync(
        Guid tenantId,
        Guid accountId,
        CancellationToken cancellationToken)
    {
        if (ForceUnavailable)
        {
            return Task.FromResult(new PrescriberAuthority(
                accountId,
                tenantId,
                IsFound: false,
                AccountActive: false,
                CanPrescribe: false,
                LicenseCode: null,
                Title: null,
                Specialty: null,
                IsServiceAvailable: false));
        }

        if (_authorities.TryGetValue((tenantId, accountId), out var found))
        {
            return Task.FromResult(found);
        }

        return Task.FromResult(new PrescriberAuthority(
            accountId,
            tenantId,
            IsFound: false,
            AccountActive: false,
            CanPrescribe: false,
            LicenseCode: null,
            Title: null,
            Specialty: null,
            IsServiceAvailable: true));
    }
}

internal sealed class InMemoryClinicalAccessPort : IClinicalPrescriptionAccessPort
{
    private readonly Dictionary<(Guid TenantId, Guid SpecialistId, Guid PatientId, Guid RecordId, Guid EncounterId), ClinicalPrescriptionAccessDecision> _decisions = [];

    public bool ForceUnavailable { get; set; }

    public void GrantAccess(
        Guid tenantId,
        Guid specialistId,
        Guid patientId,
        Guid recordId,
        Guid encounterId,
        string patientDisplayName = "Lucia Navarro Campos",
        string patientCode = "PAT-0101",
        string clinicDisplayName = "Clinica Medica del Norte")
    {
        _decisions[(tenantId, specialistId, patientId, recordId, encounterId)] =
            new ClinicalPrescriptionAccessDecision(
                Allowed: true,
                patientId,
                recordId,
                encounterId,
                patientDisplayName,
                patientCode,
                clinicDisplayName);
    }

    public void RevokeAccess(Guid tenantId, Guid specialistId, Guid patientId, Guid recordId, Guid encounterId) =>
        _decisions.Remove((tenantId, specialistId, patientId, recordId, encounterId));

    public Task<ClinicalPrescriptionAccessDecision> EvaluateEncounterAccessAsync(
        Guid tenantId,
        Guid specialistAccountId,
        Guid patientId,
        Guid recordId,
        Guid encounterId,
        CancellationToken cancellationToken)
    {
        if (ForceUnavailable)
        {
            return Task.FromResult(new ClinicalPrescriptionAccessDecision(
                Allowed: false,
                patientId,
                recordId,
                encounterId,
                DenialCode: "CLINICAL_ACCESS_UNAVAILABLE",
                DenialMessage: "Clinical no disponible.",
                IsServiceAvailable: false));
        }

        if (_decisions.TryGetValue((tenantId, specialistAccountId, patientId, recordId, encounterId), out var decision))
        {
            return Task.FromResult(decision);
        }

        return Task.FromResult(new ClinicalPrescriptionAccessDecision(
            Allowed: false,
            patientId,
            recordId,
            encounterId,
            DenialCode: "NO_CLINICAL_LINK",
            DenialMessage: "Sin vinculo clinico vigente."));
    }
}

internal sealed class InMemoryPrescriptionRepository : IPrescriptionRepository
{
    private readonly List<DomainPrescription> _store = [];
    private long _sequence;

    public Task<string> NextFolioAsync(Guid tenantId, int yearGmt6, CancellationToken cancellationToken)
    {
        var seq = Interlocked.Increment(ref _sequence);
        return Task.FromResult($"RX-{yearGmt6:D4}-{seq:D4}");
    }

    public Task<DomainPrescription?> GetByIdAsync(Guid tenantId, Guid prescriptionId, CancellationToken cancellationToken) =>
        Task.FromResult(_store.FirstOrDefault(p => p.TenantId == tenantId && p.Id == prescriptionId));

    public Task<DomainPrescription?> FindByCancelDuplicateIdempotencyKeyAsync(
        Guid tenantId,
        string idempotencyKey,
        CancellationToken cancellationToken) =>
        Task.FromResult(_store.FirstOrDefault(p =>
            p.TenantId == tenantId &&
            string.Equals(p.CancelDuplicateIdempotencyKey, idempotencyKey, StringComparison.Ordinal)));

    public Task<IReadOnlyList<DomainPrescription>> ListAsync(
        Guid tenantId,
        Guid? recordId,
        Guid? patientId,
        Guid? encounterId,
        PrescriptionStatus? status,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<DomainPrescription> items = _store
            .Where(p => p.TenantId == tenantId)
            .Where(p => recordId is null || p.RecordId == recordId)
            .Where(p => patientId is null || p.PatientId == patientId)
            .Where(p => encounterId is null || p.EncounterId == encounterId)
            .Where(p => status is null || p.Status == status)
            .OrderByDescending(p => p.CreatedAtUtc)
            .ToList();

        return Task.FromResult(items);
    }

    public Task AddAsync(DomainPrescription prescription, CancellationToken cancellationToken)
    {
        _store.Add(prescription);
        return Task.CompletedTask;
    }

    public Task<bool> UpdateAsync(DomainPrescription prescription, CancellationToken cancellationToken) =>
        Task.FromResult(true);

    public Task<CancelAndDuplicateCommitResult> SaveCancelAndDuplicateAsync(
        Guid tenantId,
        DomainPrescription cancelledOriginal,
        DomainPrescription duplicatedDraft,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(duplicatedDraft.CancelDuplicateIdempotencyKey))
        {
            var existing = _store.FirstOrDefault(p =>
                p.TenantId == tenantId &&
                p.CancelDuplicateIdempotencyKey == duplicatedDraft.CancelDuplicateIdempotencyKey);
            if (existing is not null)
            {
                return Task.FromResult(new CancelAndDuplicateCommitResult(cancelledOriginal, existing, IdempotentReplay: true));
            }
        }

        _store.Add(duplicatedDraft);
        return Task.FromResult(new CancelAndDuplicateCommitResult(cancelledOriginal, duplicatedDraft, IdempotentReplay: false));
    }
}
