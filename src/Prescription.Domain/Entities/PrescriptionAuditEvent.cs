using Prescription.Domain.ValueObjects;

namespace Prescription.Domain.Entities;

public sealed class PrescriptionAuditEvent
{
    private PrescriptionAuditEvent()
    {
    }

    internal PrescriptionAuditEvent(
        Guid id,
        Guid prescriptionId,
        Guid tenantId,
        string eventType,
        Guid actorAccountId,
        string actorName,
        OrgRole actorRole,
        DateTimeOffset occurredAtUtc,
        string? detail)
    {
        Id = id;
        PrescriptionId = prescriptionId;
        TenantId = tenantId;
        EventType = eventType;
        ActorAccountId = actorAccountId;
        ActorName = actorName;
        ActorRole = actorRole;
        OccurredAtUtc = occurredAtUtc;
        Detail = detail;
    }

    public Guid Id { get; private set; }
    public Guid PrescriptionId { get; private set; }
    public Guid TenantId { get; private set; }
    public string EventType { get; private set; } = string.Empty;
    public Guid ActorAccountId { get; private set; }
    public string ActorName { get; private set; } = string.Empty;
    public OrgRole ActorRole { get; private set; }
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public string? Detail { get; private set; }
}
