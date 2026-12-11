using Prescription.Application.Features.CreateDraft;
using Prescription.Application.Features.Medications;
using Prescription.Application.Features.Shared;
using Prescription.Domain.ValueObjects;
using Prescription.Infrastructure.Persistence.Global;
using Xunit;

namespace Prescription.UnitTests;

public sealed class GlobalMedicationCatalogTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-10T18:00:00Z");

    [Fact]
    public async Task SearchMedications_AccentAndCaseInsensitivePrefixFirst()
    {
        var ct = TestContext.Current.CancellationToken;
        var repo = new InMemoryGlobalMedicationCatalogRepository();
        var handler = new SearchMedicationsHandler(repo);
        var specialist = new PrescriptionActorContext(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OrgRole.ESPECIALISTA,
            "Dra. Sofia Mendoza");

        var result = await handler.ExecuteAsync(specialist, "losartán", 10, cancellationToken: ct);

        Assert.True(result.IsSuccess);
        Assert.NotEmpty(result.Value.Items);
        Assert.StartsWith("Losartan", result.Value.Items[0].DisplayName, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SearchMedications_MatchesCommercialNameAndExcludesInactiveForClinicUsers()
    {
        var ct = TestContext.Current.CancellationToken;
        var repo = new InMemoryGlobalMedicationCatalogRepository();
        var clock = new StubClock(Now);
        var superAdmin = new PrescriptionActorContext(Guid.NewGuid(), null, OrgRole.SUPER_ADMIN, "SuperAdmin");
        var specialist = new PrescriptionActorContext(Guid.NewGuid(), Guid.NewGuid(), OrgRole.ESPECIALISTA, "Dr. Salazar");

        var searchTempra = await new SearchMedicationsHandler(repo).ExecuteAsync(specialist, "Tempra", 10, cancellationToken: ct);
        Assert.True(searchTempra.IsSuccess);
        Assert.Contains(searchTempra.Value.Items, m => m.GenericName == "Paracetamol");

        var target = searchTempra.Value.Items[0];
        var toggle = await new UpdateMedicationStatusHandler(repo, clock).ExecuteAsync(superAdmin, target.Id, false, ct);
        Assert.True(toggle.IsSuccess);
        Assert.False(toggle.Value.Active);

        var clinicSearch = await new SearchMedicationsHandler(repo).ExecuteAsync(specialist, target.Code, 10, includeInactive: true, cancellationToken: ct);
        Assert.True(clinicSearch.IsSuccess);
        Assert.DoesNotContain(clinicSearch.Value.Items, m => m.Id == target.Id);

        var adminSearch = await new SearchMedicationsHandler(repo).ExecuteAsync(superAdmin, target.Code, 10, includeInactive: true, cancellationToken: ct);
        Assert.True(adminSearch.IsSuccess);
        Assert.Contains(adminSearch.Value.Items, m => m.Id == target.Id && !m.Active);
    }

    [Fact]
    public async Task CreateMedication_OnlySuperAdminAndRejectsDuplicateCode()
    {
        var ct = TestContext.Current.CancellationToken;
        var repo = new InMemoryGlobalMedicationCatalogRepository();
        var clock = new StubClock(Now);
        var handler = new CreateMedicationHandler(repo, clock);
        var specialist = new PrescriptionActorContext(Guid.NewGuid(), Guid.NewGuid(), OrgRole.ESPECIALISTA, "Dr. Salazar");
        var superAdmin = new PrescriptionActorContext(Guid.NewGuid(), null, OrgRole.SUPER_ADMIN, "SuperAdmin");

        var cmd = new CreateMedicationCommand(
            "MED-NEW-001",
            "Ketoprofeno",
            "Profenid",
            "100 mg capsula",
            null,
            "Oral",
            "1 capsula",
            "Cada 12 horas",
            "5 dias");

        var denied = await handler.ExecuteAsync(specialist, cmd, ct);
        Assert.False(denied.IsSuccess);
        Assert.Equal(403, denied.Error.HttpStatus);

        var created = await handler.ExecuteAsync(superAdmin, cmd, ct);
        Assert.True(created.IsSuccess);
        Assert.Equal("Ketoprofeno 100 mg capsula", created.Value.DisplayName);

        var dup = await handler.ExecuteAsync(superAdmin, cmd, ct);
        Assert.False(dup.IsSuccess);
        Assert.Equal(409, dup.Error.HttpStatus);
    }

    [Fact]
    public async Task CreatePrescriptionDraft_PreservesOptionalMedicationCatalogId()
    {
        var ct = TestContext.Current.CancellationToken;
        var tenantId = Guid.NewGuid();
        var recordId = Guid.NewGuid();
        var patientId = Guid.NewGuid();
        var encounterId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var catalogId = Guid.Parse("95000000-0000-0000-0000-000000000016");

        var actor = new PrescriptionActorContext(accountId, tenantId, OrgRole.ESPECIALISTA, "Dra. Mendoza");
        var tenantAccess = new InMemoryTenantAccessStatePort();
        tenantAccess.SetState(new TenantAccessState(tenantId, TenantOperationalState.ACTIVA, true, true));

        var authority = new InMemoryPrescriberAuthorityPort();
        authority.SetAuthority(new PrescriberAuthority(accountId, tenantId, true, true, true, "CED-123", "Cardiologia", "Cardiologia", true));

        var clinicalAccess = new InMemoryClinicalAccessPort();
        clinicalAccess.GrantAccess(tenantId, accountId, patientId, recordId, encounterId, "Valeria Mendoza", "PAT-0105", "Clinica Norte");

        var repo = new InMemoryPrescriptionRepository();
        var guard = new PrescriptionGuardEvaluator(tenantAccess, authority, clinicalAccess);
        var createHandler = new CreatePrescriptionDraftHandler(guard, repo, new StubClock(Now));

        var res = await createHandler.ExecuteAsync(
            actor,
            new CreatePrescriptionDraftCommand(
                patientId,
                recordId,
                encounterId,
                [new PrescriptionItemInputDto("Losartan 50 mg tableta", "1 tableta", "Cada 24 horas", "30 dias", null, catalogId)],
                "Control matutino."),
            ct);

        Assert.True(res.IsSuccess);
        Assert.Equal(catalogId, res.Value.Items[0].MedicationCatalogId);
    }
}
