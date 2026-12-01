using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Prescription.Application.Ports;
using Prescription.Domain.ValueObjects;
using Prescription.Infrastructure.Persistence.Tenancy;
using DomainPrescription = Prescription.Domain.Entities.Prescription;

namespace Prescription.Infrastructure.Persistence.Repositories;

internal sealed class EfPrescriptionRepository(TenantPrescriptionDbContextAccessor dbContextAccessor)
    : IPrescriptionRepository
{
    public Task<string> NextFolioAsync(Guid tenantId, int yearGmt6, CancellationToken cancellationToken) =>
        TenantPersistenceHelper.ExecuteAsync(
            dbContextAccessor,
            tenantId,
            async dbContext =>
            {
                var conn = dbContext.Database.GetDbConnection();
                if (conn.State != ConnectionState.Open)
                {
                    await conn.OpenAsync(cancellationToken);
                }

                await using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT nextval('prescription.prescription_folio_seq');";
                var raw = await cmd.ExecuteScalarAsync(cancellationToken);
                var seq = Convert.ToInt64(raw, System.Globalization.CultureInfo.InvariantCulture);
                return $"RX-{yearGmt6:D4}-{seq:D4}";
            },
            cancellationToken);

    public Task<DomainPrescription?> GetByIdAsync(
        Guid tenantId,
        Guid prescriptionId,
        CancellationToken cancellationToken) =>
        TenantPersistenceHelper.ExecuteAsync(
            dbContextAccessor,
            tenantId,
            dbContext => dbContext.Prescriptions
                .Include(p => p.Items)
                .Include(p => p.AuditEvents)
                .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Id == prescriptionId, cancellationToken),
            cancellationToken);

    public Task<DomainPrescription?> FindByCancelDuplicateIdempotencyKeyAsync(
        Guid tenantId,
        string idempotencyKey,
        CancellationToken cancellationToken) =>
        TenantPersistenceHelper.ExecuteAsync(
            dbContextAccessor,
            tenantId,
            dbContext => dbContext.Prescriptions
                .Include(p => p.Items)
                .Include(p => p.AuditEvents)
                .FirstOrDefaultAsync(
                    p => p.TenantId == tenantId && p.CancelDuplicateIdempotencyKey == idempotencyKey,
                    cancellationToken),
            cancellationToken);

    public Task<IReadOnlyList<DomainPrescription>> ListAsync(
        Guid tenantId,
        Guid? recordId,
        Guid? patientId,
        Guid? encounterId,
        PrescriptionStatus? status,
        CancellationToken cancellationToken) =>
        TenantPersistenceHelper.ExecuteAsync(
            dbContextAccessor,
            tenantId,
            async dbContext =>
            {
                var query = dbContext.Prescriptions
                    .AsNoTracking()
                    .Include(p => p.Items)
                    .Where(p => p.TenantId == tenantId);

                if (recordId is Guid rId)
                {
                    query = query.Where(p => p.RecordId == rId);
                }

                if (patientId is Guid pId)
                {
                    query = query.Where(p => p.PatientId == pId);
                }

                if (encounterId is Guid eId)
                {
                    query = query.Where(p => p.EncounterId == eId);
                }

                if (status is PrescriptionStatus s)
                {
                    query = query.Where(p => p.Status == s);
                }

                IReadOnlyList<DomainPrescription> list = await query
                    .OrderByDescending(p => p.CreatedAtUtc)
                    .ToListAsync(cancellationToken);

                return list;
            },
            cancellationToken);

    public Task AddAsync(DomainPrescription prescription, CancellationToken cancellationToken) =>
        TenantPersistenceHelper.ExecuteAsync(
            dbContextAccessor,
            prescription.TenantId,
            async dbContext =>
            {
                await dbContext.Prescriptions.AddAsync(prescription, cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
            },
            cancellationToken);

    public Task<bool> UpdateAsync(DomainPrescription prescription, CancellationToken cancellationToken) =>
        TenantPersistenceHelper.ExecuteAsync(
            dbContextAccessor,
            prescription.TenantId,
            async dbContext =>
            {
                try
                {
                    await dbContext.SaveChangesAsync(cancellationToken);
                    return true;
                }
                catch (DbUpdateConcurrencyException)
                {
                    return false;
                }
            },
            cancellationToken);

    public Task<CancelAndDuplicateCommitResult> SaveCancelAndDuplicateAsync(
        Guid tenantId,
        DomainPrescription cancelledOriginal,
        DomainPrescription duplicatedDraft,
        CancellationToken cancellationToken) =>
        TenantPersistenceHelper.ExecuteAsync(
            dbContextAccessor,
            tenantId,
            async dbContext =>
            {
                await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);
                try
                {
                    await dbContext.Prescriptions.AddAsync(duplicatedDraft, cancellationToken);
                    await dbContext.SaveChangesAsync(cancellationToken);
                    await tx.CommitAsync(cancellationToken);

                    return new CancelAndDuplicateCommitResult(
                        cancelledOriginal,
                        duplicatedDraft,
                        IdempotentReplay: false);
                }
                catch (DbUpdateException ex) when (
                    !string.IsNullOrWhiteSpace(duplicatedDraft.CancelDuplicateIdempotencyKey) &&
                    ex.InnerException is PostgresException pg &&
                    pg.SqlState == PostgresErrorCodes.UniqueViolation)
                {
                    await tx.RollbackAsync(CancellationToken.None);
                    dbContext.ChangeTracker.Clear();

                    var persistedOriginal = await dbContext.Prescriptions
                        .Include(p => p.Items)
                        .Include(p => p.AuditEvents)
                        .FirstAsync(p => p.TenantId == tenantId && p.Id == cancelledOriginal.Id, cancellationToken);

                    var persistedDuplicate = await dbContext.Prescriptions
                        .Include(p => p.Items)
                        .Include(p => p.AuditEvents)
                        .FirstAsync(
                            p => p.TenantId == tenantId &&
                                 p.CancelDuplicateIdempotencyKey == duplicatedDraft.CancelDuplicateIdempotencyKey,
                            cancellationToken);

                    return new CancelAndDuplicateCommitResult(
                        persistedOriginal,
                        persistedDuplicate,
                        IdempotentReplay: true);
                }
            },
            cancellationToken);
}
