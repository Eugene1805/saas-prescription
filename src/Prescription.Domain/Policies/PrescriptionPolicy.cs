using Prescription.Domain.Common;
using Prescription.Domain.ValueObjects;

namespace Prescription.Domain.Policies;

public static class PrescriptionPolicy
{
    public static Result<Guid> ValidateClinicalPrescriptionActor(
        PrescriptionActorContext actor,
        TenantAccessState tenantState)
    {
        if (actor.Role != OrgRole.ESPECIALISTA)
        {
            return Result<Guid>.Failure(
                "FORBIDDEN_PRESCRIPTION_ROLE",
                "Solo especialistas autorizados pueden gestionar o consultar prescripciones farmacologicas (CU-07 / CU-10).",
                403);
        }

        if (actor.TenantId is not Guid tenantId || tenantId == Guid.Empty)
        {
            return Result<Guid>.Failure(
                "TENANT_CONTEXT_INVALID",
                "El actor no pertenece a un contexto de clinica valido.",
                403);
        }

        if (!tenantState.IsAvailable)
        {
            return Result<Guid>.Failure(
                "PLATFORM_SERVICE_UNAVAILABLE",
                "No fue posible verificar el estado de la clinica en Platform. Operacion denegada (fail-closed).",
                503);
        }

        if (!tenantState.IsFound || !tenantState.MayOperateClinical)
        {
            var code = tenantState.IsFound && tenantState.State == TenantOperationalState.SUSPENDIDA
                ? "TENANT_SUSPENDED"
                : "TENANT_NOT_ACTIVE";
            return Result<Guid>.Failure(
                code,
                "La clinica no se encuentra ACTIVA para operaciones de prescripcion (CU-15).",
                403);
        }

        return Result<Guid>.Success(tenantId);
    }

    public static Result EnsurePrescriberActiveAccount(PrescriberAuthority authority)
    {
        if (!authority.IsServiceAvailable)
        {
            return Result.Failure(
                "IDENTITY_AUTHORITY_UNAVAILABLE",
                "No fue posible verificar las facultades del profesional en Identity. Operacion denegada (fail-closed).",
                503);
        }

        if (!authority.IsFound || !authority.AccountActive)
        {
            return Result.Failure(
                "ACCOUNT_INACTIVE",
                "La cuenta del especialista esta desactivada o no existe en esta clinica.",
                403);
        }

        return Result.Success();
    }

    public static Result EnsureClinicalAccess(ClinicalPrescriptionAccessDecision accessDecision)
    {
        if (!accessDecision.IsServiceAvailable)
        {
            return Result.Failure(
                "CLINICAL_ACCESS_UNAVAILABLE",
                "No fue posible verificar el vinculo clinico con el paciente y su atencion. Operacion denegada (fail-closed).",
                503);
        }

        if (!accessDecision.Allowed)
        {
            return Result.Failure(
                accessDecision.DenialCode ?? "NO_CLINICAL_LINK",
                accessDecision.DenialMessage ?? "No cuentas con acceso clinico vigente al expediente o atencion.",
                403);
        }

        return Result.Success();
    }

    public static bool CanViewPrescription(
        PrescriptionActorContext actor,
        Entities.Prescription prescription,
        ClinicalPrescriptionAccessDecision clinicalAccess)
    {
        if (actor.Role != OrgRole.ESPECIALISTA || actor.TenantId != prescription.TenantId)
        {
            return false;
        }

        if (!clinicalAccess.IsServiceAvailable || !clinicalAccess.Allowed)
        {
            return false;
        }

        if (prescription.Status == PrescriptionStatus.BORRADOR)
        {
            return prescription.AuthorAccountId == actor.AccountId;
        }

        return true;
    }
}
