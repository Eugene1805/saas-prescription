using Prescription.Application.Features.Cancel;
using Prescription.Application.Features.CancelAndDuplicate;
using Prescription.Application.Features.CreateDraft;
using Prescription.Application.Features.GetById;
using Prescription.Application.Features.Issue;
using Prescription.Application.Features.List;
using Prescription.Application.Features.RenderHtml;
using Prescription.Application.Features.Shared;
using Prescription.Application.Features.UpdateDraft;
using Prescription.Domain.ValueObjects;
using Prescription.Infrastructure.Html;
using Xunit;

namespace Prescription.UnitTests;

public sealed class PrescriptionDomainAndSlicesTests
{
    private static readonly Guid NorteId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid ValleId = Guid.Parse("10000000-0000-0000-0000-000000000002");

    private static readonly Guid MendozaId = Guid.Parse("20000000-0000-0000-0000-000000000003");
    private static readonly Guid SalazarId = Guid.Parse("20000000-0000-0000-0000-000000000004");
    private static readonly Guid AdminId = Guid.Parse("20000000-0000-0000-0000-000000000002");
    private static readonly Guid AuxId = Guid.Parse("20000000-0000-0000-0000-000000000005");
    private static readonly Guid SuperAdminId = Guid.Parse("20000000-0000-0000-0000-000000000001");

    private static readonly Guid Pat1Id = Guid.Parse("30000000-0000-0000-0000-000000000101");
    private static readonly Guid Rec1Id = Guid.Parse("35000000-0000-0000-0000-000000000101");
    private static readonly Guid Enc1Id = Guid.Parse("40000000-0000-0000-0000-000000000101");

    private static readonly PrescriptionActorContext Mendoza = new(MendozaId, NorteId, OrgRole.ESPECIALISTA, "Dra. Sofia Mendoza");
    private static readonly PrescriptionActorContext Salazar = new(SalazarId, NorteId, OrgRole.ESPECIALISTA, "Dr. Mateo Salazar");
    private static readonly PrescriptionActorContext Admin = new(AdminId, NorteId, OrgRole.ADMIN_CLINICA, "Lic. Mariana Paredes");
    private static readonly PrescriptionActorContext Aux = new(AuxId, NorteId, OrgRole.AUXILIAR, "Enf. Clara Ramirez");
    private static readonly PrescriptionActorContext SuperAdmin = new(SuperAdminId, null, OrgRole.SUPER_ADMIN, "Operador SaaS");

    private static (
        StubClock Clock,
        InMemoryTenantAccessStatePort Platform,
        InMemoryPrescriberAuthorityPort Authority,
        InMemoryClinicalAccessPort Clinical,
        InMemoryPrescriptionRepository Repo,
        PrescriptionGuardEvaluator Guards) BuildHarness()
    {
        var clock = new StubClock(DateTimeOffset.Parse("2026-11-28T18:00:00Z"));
        var platform = new InMemoryTenantAccessStatePort();
        platform.SetState(new TenantAccessState(NorteId, TenantOperationalState.ACTIVA, IsFound: true));
        platform.SetState(new TenantAccessState(ValleId, TenantOperationalState.SUSPENDIDA, IsFound: true));

        var authority = new InMemoryPrescriberAuthorityPort();
        authority.SetAuthority(new PrescriberAuthority(
            MendozaId,
            NorteId,
            IsFound: true,
            AccountActive: true,
            CanPrescribe: true,
            LicenseCode: "CED-FICT-4012",
            Title: "Medico Especialista en Cardiologia",
            Specialty: "Cardiologia"));
        authority.SetAuthority(new PrescriberAuthority(
            SalazarId,
            NorteId,
            IsFound: true,
            AccountActive: true,
            CanPrescribe: false,
            LicenseCode: null,
            Title: null,
            Specialty: "Medicina General"));

        var clinical = new InMemoryClinicalAccessPort();
        clinical.GrantAccess(NorteId, MendozaId, Pat1Id, Rec1Id, Enc1Id);
        clinical.GrantAccess(NorteId, SalazarId, Pat1Id, Rec1Id, Enc1Id);

        var repo = new InMemoryPrescriptionRepository();
        var guards = new PrescriptionGuardEvaluator(platform, authority, clinical);
        return (clock, platform, authority, clinical, repo, guards);
    }

    [Fact]
    public async Task CreateEditIssue_EnforcesAuthorAuthorityAttributionSnapshot_AndImmutability()
    {
        var ct = TestContext.Current.CancellationToken;
        var (clock, _, authority, clinical, repo, guards) = BuildHarness();

        var create = new CreatePrescriptionDraftHandler(guards, repo, clock);
        var update = new UpdatePrescriptionDraftHandler(guards, repo, clock);
        var issue = new IssuePrescriptionHandler(guards, repo, clock);
        var getById = new GetPrescriptionByIdHandler(guards, repo);
        var renderHtml = new RenderPrescriptionHtmlHandler(guards, repo, new PrescriptionHtmlRenderer());

        // 1. Dr. Salazar sin atribucion crea borrador pero no puede emitirlo (CU-07 A1)
        var salazarDraft = await create.ExecuteAsync(
            Salazar,
            new CreatePrescriptionDraftCommand(
                Pat1Id,
                Rec1Id,
                Enc1Id,
                [new PrescriptionItemInputDto("Paracetamol 500 mg", "1 tab", "Cada 8 h", "5 dias", null)],
                "Con alimentos."),
            ct);
        Assert.True(salazarDraft.IsSuccess);
        Assert.Equal("BORRADOR", salazarDraft.Value.Status);

        var blockedIssue = await issue.ExecuteAsync(Salazar, new IssuePrescriptionCommand(salazarDraft.Value.Id), ct);
        Assert.False(blockedIssue.IsSuccess);
        Assert.Equal("PRESCRIPTION_PERMISSION_REQUIRED", blockedIssue.Error.Code);
        Assert.Equal(403, blockedIssue.Error.HttpStatus);

        // 2. Otro especialista no puede abrir ni editar borrador ajeno (CU-08 A2)
        var mendozaReadSalazarDraft = await getById.ExecuteAsync(Mendoza, salazarDraft.Value.Id, ct);
        Assert.False(mendozaReadSalazarDraft.IsSuccess);
        Assert.Equal("FORBIDDEN_PRIVATE_DRAFT", mendozaReadSalazarDraft.Error.Code);

        // 3. Dra. Mendoza crea borrador vacio, falla emision (A2), completa contenido y emite
        var emptyDraft = await create.ExecuteAsync(
            Mendoza,
            new CreatePrescriptionDraftCommand(Pat1Id, Rec1Id, Enc1Id, [], ""),
            ct);
        Assert.True(emptyDraft.IsSuccess);

        var invalidIssue = await issue.ExecuteAsync(Mendoza, new IssuePrescriptionCommand(emptyDraft.Value.Id), ct);
        Assert.False(invalidIssue.IsSuccess);
        Assert.Equal("INVALID_RX_ITEMS", invalidIssue.Error.Code);
        Assert.Equal(400, invalidIssue.Error.HttpStatus);

        var updated = await update.ExecuteAsync(
            Mendoza,
            new UpdatePrescriptionDraftCommand(
                emptyDraft.Value.Id,
                [new PrescriptionItemInputDto("Losartan 50 mg", "1 tableta", "Cada 24 h", "30 dias", "En ayunas")],
                "Control de presion."),
            ct);
        Assert.True(updated.IsSuccess);

        clock.UtcNow = clock.UtcNow.AddMinutes(5);
        var issued = await issue.ExecuteAsync(Mendoza, new IssuePrescriptionCommand(emptyDraft.Value.Id), ct);
        Assert.True(issued.IsSuccess);
        Assert.Equal("EMITIDA", issued.Value.Status);
        Assert.Equal("CED-FICT-4012", issued.Value.AuthorLicenseCode);

        // 4. Snapshot historico permanece intacto aun si luego cambian datos del profesional/paciente
        authority.SetAuthority(new PrescriberAuthority(
            MendozaId,
            NorteId,
            IsFound: true,
            AccountActive: true,
            CanPrescribe: true,
            LicenseCode: "CED-NUEVA-9999",
            Title: "Otro Titulo",
            Specialty: "Otra Especialidad"));
        clinical.GrantAccess(NorteId, SalazarId, Pat1Id, Rec1Id, Enc1Id, patientDisplayName: "Nombre Cambiado");

        var salazarReadsIssued = await getById.ExecuteAsync(Salazar, issued.Value.Id, ct);
        Assert.True(salazarReadsIssued.IsSuccess);
        Assert.Equal("CED-FICT-4012", salazarReadsIssued.Value.AuthorLicenseCode);
        Assert.Equal("Lucia Navarro Campos", salazarReadsIssued.Value.PatientDisplayName);

        var html = await renderHtml.ExecuteAsync(Salazar, issued.Value.Id, ct);
        Assert.True(html.IsSuccess);
        Assert.Contains("CED-FICT-4012", html.Value, StringComparison.Ordinal);

        // 5. Receta emitida es inmutable ante edicion ordinaria (CU-07 A3)
        var editIssued = await update.ExecuteAsync(
            Mendoza,
            new UpdatePrescriptionDraftCommand(
                issued.Value.Id,
                [new PrescriptionItemInputDto("Alterado", "1", "1", "1", null)],
                "Alterado"),
            ct);
        Assert.False(editIssued.IsSuccess);
        Assert.Equal("RX_IMMUTABLE", editIssued.Error.Code);
        Assert.Equal(409, editIssued.Error.HttpStatus);
    }

    [Fact]
    public async Task CancelAndDuplicate_IsAtomicIdempotent_AndRequiresAuthorAndReason()
    {
        var ct = TestContext.Current.CancellationToken;
        var (clock, _, _, _, repo, guards) = BuildHarness();

        var create = new CreatePrescriptionDraftHandler(guards, repo, clock);
        var issue = new IssuePrescriptionHandler(guards, repo, clock);
        var cancel = new CancelPrescriptionHandler(guards, repo, clock);
        var cancelDup = new CancelAndDuplicatePrescriptionHandler(guards, repo, clock);
        var renderHtml = new RenderPrescriptionHtmlHandler(guards, repo, new PrescriptionHtmlRenderer());

        var draft = await create.ExecuteAsync(
            Mendoza,
            new CreatePrescriptionDraftCommand(
                Pat1Id,
                Rec1Id,
                Enc1Id,
                [new PrescriptionItemInputDto("Atorvastatina 20 mg", "1 tableta", "Cada noche", "30 dias", null)],
                "Dieta saludable."),
            ct);
        Assert.True(draft.IsSuccess);

        // Cancelar borrador rechazado (CU-07 A4)
        var cancelDraft = await cancel.ExecuteAsync(Mendoza, new CancelPrescriptionCommand(draft.Value.Id, "Motivo"), ct);
        Assert.False(cancelDraft.IsSuccess);
        Assert.Equal("RX_NOT_ISSUED", cancelDraft.Error.Code);

        var issued = await issue.ExecuteAsync(Mendoza, new IssuePrescriptionCommand(draft.Value.Id), ct);
        Assert.True(issued.IsSuccess);

        // Salazar tratante no puede anular receta emitida por otro autor
        var nonAuthorCancel = await cancel.ExecuteAsync(Salazar, new CancelPrescriptionCommand(issued.Value.Id, "No soy autor"), ct);
        Assert.False(nonAuthorCancel.IsSuccess);
        Assert.Equal("FORBIDDEN_RX_AUTHOR", nonAuthorCancel.Error.Code);

        // Sin motivo obligatorio falla con 400
        var missingReason = await cancel.ExecuteAsync(Mendoza, new CancelPrescriptionCommand(issued.Value.Id, "  "), ct);
        Assert.False(missingReason.IsSuccess);
        Assert.Equal("CANCELLATION_REASON_REQUIRED", missingReason.Error.Code);

        // Anular y duplicar con clave idempotente
        var firstDup = await cancelDup.ExecuteAsync(
            Mendoza,
            new CancelAndDuplicatePrescriptionCommand(issued.Value.Id, "Correccion de dosis", "idem-1"),
            ct);
        Assert.True(firstDup.IsSuccess);
        Assert.False(firstDup.Value.IdempotentReplay);
        Assert.Equal("ANULADA", firstDup.Value.CancelledPrescription.Status);
        Assert.Equal("BORRADOR", firstDup.Value.DuplicatedDraft.Status);
        Assert.Equal(issued.Value.Id, firstDup.Value.DuplicatedDraft.DuplicatedFromPrescriptionId);
        Assert.Single(firstDup.Value.DuplicatedDraft.Items);

        // Reintento con misma Idempotency-Key devuelve el mismo borrador sin crear otro nuevo
        var retryDup = await cancelDup.ExecuteAsync(
            Mendoza,
            new CancelAndDuplicatePrescriptionCommand(issued.Value.Id, "Correccion de dosis", "idem-1"),
            ct);
        Assert.True(retryDup.IsSuccess);
        Assert.True(retryDup.Value.IdempotentReplay);
        Assert.Equal(firstDup.Value.DuplicatedDraft.Id, retryDup.Value.DuplicatedDraft.Id);

        // HTML exhibe banner RECETA ANULADA con motivo
        var html = await renderHtml.ExecuteAsync(Mendoza, issued.Value.Id, ct);
        Assert.True(html.IsSuccess);
        Assert.Contains("RECETA ANULADA", html.Value, StringComparison.Ordinal);
        Assert.Contains("Correccion de dosis", html.Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AuthorizationAndDependencies_FailClosedOnRolesSuspensionRevocationAndOutages()
    {
        var ct = TestContext.Current.CancellationToken;
        var (clock, platform, authority, clinical, repo, guards) = BuildHarness();

        var list = new ListPrescriptionsHandler(guards, repo, clinical);
        var create = new CreatePrescriptionDraftHandler(guards, repo, clock);
        var getById = new GetPrescriptionByIdHandler(guards, repo);

        foreach (var forbiddenActor in new[] { Admin, Aux, SuperAdmin })
        {
            var denied = await list.ExecuteAsync(forbiddenActor, null, null, null, null, ct);
            Assert.False(denied.IsSuccess);
            Assert.Equal("FORBIDDEN_PRESCRIPTION_ROLE", denied.Error.Code);
            Assert.Equal(403, denied.Error.HttpStatus);
        }

        // Tenant suspendido
        var mendozaValle = new PrescriptionActorContext(MendozaId, ValleId, OrgRole.ESPECIALISTA, "Dra. Mendoza");
        var suspended = await list.ExecuteAsync(mendozaValle, null, null, null, null, ct);
        Assert.False(suspended.IsSuccess);
        Assert.Equal("TENANT_SUSPENDED", suspended.Error.Code);

        // Crear borrador y luego revocar vinculo clinico
        var draft = await create.ExecuteAsync(
            Mendoza,
            new CreatePrescriptionDraftCommand(Pat1Id, Rec1Id, Enc1Id, [], ""),
            ct);
        Assert.True(draft.IsSuccess);

        clinical.RevokeAccess(NorteId, MendozaId, Pat1Id, Rec1Id, Enc1Id);
        var afterRevoke = await getById.ExecuteAsync(Mendoza, draft.Value.Id, ct);
        Assert.False(afterRevoke.IsSuccess);
        Assert.Equal("NO_CLINICAL_LINK", afterRevoke.Error.Code);

        // Dependencia no disponible -> fail-closed 503
        clinical.ForceUnavailable = true;
        var clinicalOutage = await list.ExecuteAsync(Mendoza, null, null, null, null, ct);
        Assert.False(clinicalOutage.IsSuccess);
        Assert.Equal(503, clinicalOutage.Error.HttpStatus);
        clinical.ForceUnavailable = false;

        authority.ForceUnavailable = true;
        var authorityOutage = await list.ExecuteAsync(Mendoza, null, null, null, null, ct);
        Assert.False(authorityOutage.IsSuccess);
        Assert.Equal(503, authorityOutage.Error.HttpStatus);
        authority.ForceUnavailable = false;

        platform.ForceUnavailable = true;
        var platformOutage = await list.ExecuteAsync(Mendoza, null, null, null, null, ct);
        Assert.False(platformOutage.IsSuccess);
        Assert.Equal(503, platformOutage.Error.HttpStatus);
    }
}
