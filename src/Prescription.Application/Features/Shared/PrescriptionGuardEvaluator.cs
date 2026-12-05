using Prescription.Application.Ports;
using Prescription.Domain.Common;
using Prescription.Domain.Policies;
using Prescription.Domain.ValueObjects;

namespace Prescription.Application.Features.Shared;

public sealed record ValidatedPrescriptionActor(
    Guid TenantId,
    PrescriberAuthority Authority,
    string? ClinicDisplayName);

public sealed class PrescriptionGuardEvaluator(
    ITenantAccessStatePort tenantAccessStatePort,
    IPrescriberAuthorityPort prescriberAuthorityPort,
    IClinicalPrescriptionAccessPort clinicalAccessPort)
{
    public async Task<Result<ValidatedPrescriptionActor>> ValidateActiveSpecialistAsync(
        PrescriptionActorContext actor,
        CancellationToken cancellationToken)
    {
        if (actor.Role != OrgRole.ESPECIALISTA || actor.TenantId is not Guid rawTenantId || rawTenantId == Guid.Empty)
        {
            var roleCheck = PrescriptionPolicy.ValidateClinicalPrescriptionActor(
                actor,
                new TenantAccessState(actor.TenantId ?? Guid.Empty, TenantOperationalState.SUSPENDIDA, IsFound: false));
            return Result<ValidatedPrescriptionActor>.Failure(roleCheck.Error);
        }

        var tenantState = await tenantAccessStatePort.GetTenantStateAsync(rawTenantId, cancellationToken);
        var tenantDecision = PrescriptionPolicy.ValidateClinicalPrescriptionActor(actor, tenantState);
        if (!tenantDecision.IsSuccess)
        {
            return Result<ValidatedPrescriptionActor>.Failure(tenantDecision.Error);
        }

        var authority = await prescriberAuthorityPort.GetPrescriberAuthorityAsync(
            tenantDecision.Value,
            actor.AccountId,
            cancellationToken);
        var authorityDecision = PrescriptionPolicy.EnsurePrescriberActiveAccount(authority);
        if (!authorityDecision.IsSuccess)
        {
            return Result<ValidatedPrescriptionActor>.Failure(authorityDecision.Error!);
        }

        return Result<ValidatedPrescriptionActor>.Success(
            new ValidatedPrescriptionActor(tenantDecision.Value, authority, tenantState.ClinicDisplayName));
    }

    public async Task<Result<ClinicalPrescriptionAccessDecision>> ValidateClinicalAccessAsync(
        ValidatedPrescriptionActor actor,
        Guid patientId,
        Guid recordId,
        Guid encounterId,
        CancellationToken cancellationToken)
    {
        var decision = await clinicalAccessPort.EvaluateEncounterAccessAsync(
            actor.TenantId,
            actor.Authority.AccountId,
            patientId,
            recordId,
            encounterId,
            cancellationToken);

        var accessResult = PrescriptionPolicy.EnsureClinicalAccess(decision);
        if (!accessResult.IsSuccess)
        {
            return Result<ClinicalPrescriptionAccessDecision>.Failure(accessResult.Error!);
        }

        return Result<ClinicalPrescriptionAccessDecision>.Success(decision with { ClinicDisplayName = actor.ClinicDisplayName ?? decision.ClinicDisplayName });
    }
}
