using Grpc.Core;
using Microsoft.Extensions.Logging;
using Prescription.Application.Ports;
using Prescription.Domain.ValueObjects;
using Prescription.Infrastructure.Security;
using Saas.Contracts.ClinicalAccess.V1;

namespace Prescription.Infrastructure.Integrations;

internal sealed class GrpcClinicalPrescriptionAccessAdapter(
    InternalGrpcClient<ClinicalAccessService.ClinicalAccessServiceClient> clinical,
    ILogger<GrpcClinicalPrescriptionAccessAdapter> logger) : IClinicalPrescriptionAccessPort
{
    public async Task<ClinicalPrescriptionAccessDecision> EvaluateEncounterAccessAsync(
        Guid tenantId, Guid specialistAccountId, Guid patientId, Guid recordId, Guid encounterId, CancellationToken cancellationToken)
    {
        var client = new ClinicalAccessService.ClinicalAccessServiceClient(clinical.Channel);
        try
        {
            using var call = client.EvaluatePrescriptionAccessAsync(new EvaluatePrescriptionAccessRequest
            {
                TenantId = tenantId.ToString("D"),
                SpecialistAccountId = specialistAccountId.ToString("D"),
                PatientId = patientId.ToString("D"),
                RecordId = recordId.ToString("D"),
                EncounterId = encounterId.ToString("D")
            }, clinical.Call(cancellationToken));
            var reply = await call.ResponseAsync;
            if (reply.Outcome == AccessEvaluationOutcome.Denied)
            {
                return Denied();
            }

            if (reply.Outcome != AccessEvaluationOutcome.Allowed ||
                !Matches(reply.TenantId, tenantId) || !Matches(reply.PatientId, patientId) ||
                !Matches(reply.RecordId, recordId) || !Matches(reply.EncounterId, encounterId) ||
                string.IsNullOrWhiteSpace(reply.PatientDisplayName) || string.IsNullOrWhiteSpace(reply.PatientCode))
            {
                return Unavailable();
            }

            return new ClinicalPrescriptionAccessDecision(
                true, patientId, recordId, encounterId, reply.PatientDisplayName, reply.PatientCode);
        }
        catch (RpcException ex) when (!cancellationToken.IsCancellationRequested && ex.StatusCode == StatusCode.PermissionDenied &&
            !ex.Status.Detail.StartsWith("[CLINICAL_CONSUMER_FORBIDDEN]", StringComparison.Ordinal))
        {
            return Denied();
        }
        catch (RpcException ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Prescription access validation failed with {StatusCode}.", ex.StatusCode);
            return Unavailable();
        }
    }

    private static bool Matches(string value, Guid expected) =>
        expected != Guid.Empty && Guid.TryParseExact(value, "D", out var id) && id == expected;

    private static ClinicalPrescriptionAccessDecision Denied() =>
        new(false, Guid.Empty, Guid.Empty, Guid.Empty, DenialCode: "NO_CLINICAL_LINK");

    private static ClinicalPrescriptionAccessDecision Unavailable() =>
        new(false, Guid.Empty, Guid.Empty, Guid.Empty, IsServiceAvailable: false);
}
