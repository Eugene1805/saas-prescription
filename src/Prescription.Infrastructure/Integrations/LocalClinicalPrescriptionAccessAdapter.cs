using Microsoft.Extensions.Options;
using Prescription.Application.Ports;
using Prescription.Domain.ValueObjects;
using Prescription.Infrastructure.Persistence;

namespace Prescription.Infrastructure.Integrations;

public sealed class ClinicalAccessOptions
{
    public const string SectionName = "ClinicalAccess";

    public string Mode { get; set; } = "Local";
    public List<LocalClinicalPatientConfig> Patients { get; set; } = [];
    public List<LocalClinicalEncounterConfig> Encounters { get; set; } = [];
}

public sealed class LocalClinicalPatientConfig
{
    public Guid PatientId { get; set; }
    public Guid TenantId { get; set; }
    public Guid RecordId { get; set; }
    public Guid? PrimarySpecialistId { get; set; }
    public List<Guid> TreatingSpecialistIds { get; set; } = [];
    public string FullName { get; set; } = "Paciente clinico";
    public string? PatientCode { get; set; }
    public string ClinicDisplayName { get; set; } = "Clinica SaaS Vital";
}

public sealed class LocalClinicalEncounterConfig
{
    public Guid EncounterId { get; set; }
    public Guid TenantId { get; set; }
    public Guid PatientId { get; set; }
    public Guid RecordId { get; set; }
}

internal sealed class LocalClinicalPrescriptionAccessAdapter(IOptionsMonitor<ClinicalAccessOptions> optionsMonitor)
    : IClinicalPrescriptionAccessPort
{
    private static readonly List<LocalClinicalPatientConfig> DefaultPatients =
    [
        new()
        {
            PatientId = PrescriptionDbInitializer.Pat0101Id,
            TenantId = PrescriptionDbInitializer.NorteTenantId,
            RecordId = PrescriptionDbInitializer.Rec0101Id,
            PrimarySpecialistId = PrescriptionDbInitializer.MendozaNorteAccountId,
            TreatingSpecialistIds = [PrescriptionDbInitializer.SalazarNorteAccountId],
            FullName = "Lucia Navarro Campos",
            PatientCode = "PAT-0101",
            ClinicDisplayName = "Clinica Medica del Norte",
        },
        new()
        {
            PatientId = PrescriptionDbInitializer.Pat0102Id,
            TenantId = PrescriptionDbInitializer.NorteTenantId,
            RecordId = PrescriptionDbInitializer.Rec0102Id,
            PrimarySpecialistId = PrescriptionDbInitializer.SalazarNorteAccountId,
            TreatingSpecialistIds = [],
            FullName = "Carlos Aguilar Benitez",
            PatientCode = "PAT-0102",
            ClinicDisplayName = "Clinica Medica del Norte",
        },
        new()
        {
            PatientId = PrescriptionDbInitializer.Pat0103Id,
            TenantId = PrescriptionDbInitializer.NorteTenantId,
            RecordId = PrescriptionDbInitializer.Rec0103Id,
            PrimarySpecialistId = null,
            TreatingSpecialistIds = [],
            FullName = "Paciente sin asignar",
            PatientCode = "PAT-0103",
            ClinicDisplayName = "Clinica Medica del Norte",
        },
        new()
        {
            PatientId = PrescriptionDbInitializer.Pat0104Id,
            TenantId = PrescriptionDbInitializer.NorteTenantId,
            RecordId = PrescriptionDbInitializer.Rec0104Id,
            PrimarySpecialistId = PrescriptionDbInitializer.SalazarNorteAccountId,
            TreatingSpecialistIds = [],
            FullName = "Paciente cobertura excepcional",
            PatientCode = "PAT-0104",
            ClinicDisplayName = "Clinica Medica del Norte",
        },
        new()
        {
            PatientId = PrescriptionDbInitializer.Pat0201Id,
            TenantId = PrescriptionDbInitializer.ValleTenantId,
            RecordId = PrescriptionDbInitializer.Rec0201Id,
            PrimarySpecialistId = PrescriptionDbInitializer.MendozaValleAccountId,
            TreatingSpecialistIds = [],
            FullName = "Paciente Valle Demo",
            PatientCode = "PAT-0201",
            ClinicDisplayName = "Clinica Valle",
        },
    ];

    private static readonly List<LocalClinicalEncounterConfig> DefaultEncounters =
    [
        new()
        {
            EncounterId = PrescriptionDbInitializer.Enc0101_1Id,
            TenantId = PrescriptionDbInitializer.NorteTenantId,
            PatientId = PrescriptionDbInitializer.Pat0101Id,
            RecordId = PrescriptionDbInitializer.Rec0101Id,
        },
        new()
        {
            EncounterId = PrescriptionDbInitializer.Enc0101_2Id,
            TenantId = PrescriptionDbInitializer.NorteTenantId,
            PatientId = PrescriptionDbInitializer.Pat0101Id,
            RecordId = PrescriptionDbInitializer.Rec0101Id,
        },
        new()
        {
            EncounterId = PrescriptionDbInitializer.Enc0101_InProgressId,
            TenantId = PrescriptionDbInitializer.NorteTenantId,
            PatientId = PrescriptionDbInitializer.Pat0101Id,
            RecordId = PrescriptionDbInitializer.Rec0101Id,
        },
        new()
        {
            EncounterId = PrescriptionDbInitializer.Enc0102_1Id,
            TenantId = PrescriptionDbInitializer.NorteTenantId,
            PatientId = PrescriptionDbInitializer.Pat0102Id,
            RecordId = PrescriptionDbInitializer.Rec0102Id,
        },
        new()
        {
            EncounterId = PrescriptionDbInitializer.Enc0104_1Id,
            TenantId = PrescriptionDbInitializer.NorteTenantId,
            PatientId = PrescriptionDbInitializer.Pat0104Id,
            RecordId = PrescriptionDbInitializer.Rec0104Id,
        },
        new()
        {
            EncounterId = PrescriptionDbInitializer.Enc0201_1Id,
            TenantId = PrescriptionDbInitializer.ValleTenantId,
            PatientId = PrescriptionDbInitializer.Pat0201Id,
            RecordId = PrescriptionDbInitializer.Rec0201Id,
        },
    ];

    public Task<ClinicalPrescriptionAccessDecision> EvaluateEncounterAccessAsync(
        Guid tenantId,
        Guid specialistAccountId,
        Guid patientId,
        Guid recordId,
        Guid encounterId,
        CancellationToken cancellationToken)
    {
        var opts = optionsMonitor.CurrentValue;
        if (!string.Equals(opts.Mode, "Local", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new ClinicalPrescriptionAccessDecision(
                Allowed: false,
                patientId,
                recordId,
                encounterId,
                DenialCode: "CLINICAL_ACCESS_UNAVAILABLE",
                DenialMessage: "El servicio Clinical no respondio para verificar el acceso clinico (fail-closed).",
                IsServiceAvailable: false));
        }

        var patient = opts.Patients.FirstOrDefault(p =>
                p.TenantId == tenantId && p.PatientId == patientId && p.RecordId == recordId)
            ?? DefaultPatients.FirstOrDefault(p =>
                p.TenantId == tenantId && p.PatientId == patientId && p.RecordId == recordId);

        if (patient is null)
        {
            return Task.FromResult(new ClinicalPrescriptionAccessDecision(
                Allowed: false,
                patientId,
                recordId,
                encounterId,
                DenialCode: "CLINICAL_RECORD_NOT_FOUND",
                DenialMessage: "El paciente o expediente no pertenece a esta clinica."));
        }

        var encounter = opts.Encounters.FirstOrDefault(e => e.EncounterId == encounterId && e.TenantId == tenantId)
            ?? DefaultEncounters.FirstOrDefault(e => e.EncounterId == encounterId && e.TenantId == tenantId);

        if (encounter is null || encounter.PatientId != patientId || encounter.RecordId != recordId)
        {
            return Task.FromResult(new ClinicalPrescriptionAccessDecision(
                Allowed: false,
                patientId,
                recordId,
                encounterId,
                DenialCode: "ENCOUNTER_RECORD_MISMATCH",
                DenialMessage: "La atencion clinica indicada no existe o no pertenece al expediente y paciente solicitados."));
        }

        var hasClinicalLink = patient.PrimarySpecialistId == specialistAccountId ||
            patient.TreatingSpecialistIds.Contains(specialistAccountId);

        if (!hasClinicalLink)
        {
            return Task.FromResult(new ClinicalPrescriptionAccessDecision(
                Allowed: false,
                patientId,
                recordId,
                encounterId,
                DenialCode: "NO_CLINICAL_LINK",
                DenialMessage: "El especialista no mantiene vinculo clinico vigente como responsable o tratante sobre este expediente (CU-10)."));
        }

        return Task.FromResult(new ClinicalPrescriptionAccessDecision(
            Allowed: true,
            patientId,
            recordId,
            encounterId,
            patient.FullName,
            patient.PatientCode,
            patient.ClinicDisplayName));
    }
}
