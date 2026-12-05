using System.Globalization;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Prescription.Application.Ports;
using Prescription.Domain.ValueObjects;
using Prescription.Infrastructure.Security;
using Saas.Contracts.PlatformIdentity.V1;
using DomainState = Prescription.Domain.ValueObjects.TenantOperationalState;
using ProtoState = Saas.Contracts.PlatformIdentity.V1.TenantOperationalState;

namespace Prescription.Infrastructure.Integrations;

internal sealed class GrpcTenantAccessStateAdapter(
    InternalGrpcClient<TenantAccessService.TenantAccessServiceClient> transport,
    ILogger<GrpcTenantAccessStateAdapter> logger) : ITenantAccessStatePort
{
    public async Task<TenantAccessState> GetTenantStateAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        try
        {
            var reply = await ReadAsync(transport, tenantId, cancellationToken);
            if (reply is null)
            {
                return new TenantAccessState(tenantId, DomainState.SUSPENDIDA, IsFound: false, IsAvailable: false);
            }

            var state = reply.State switch
            {
                ProtoState.Activa => DomainState.ACTIVA,
                ProtoState.Suspendida => DomainState.SUSPENDIDA,
                _ => DomainState.PENDIENTE_ADMIN
            };
            return new TenantAccessState(tenantId, state, IsFound: true, MayAuthenticate: reply.MayAuthenticate, ClinicDisplayName: reply.Name);
        }
        catch (RpcException ex) when (!cancellationToken.IsCancellationRequested && ex.StatusCode == StatusCode.NotFound)
        {
            return new TenantAccessState(tenantId, DomainState.SUSPENDIDA, IsFound: false);
        }
        catch (RpcException ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("TenantAccessService failed with {StatusCode}.", ex.StatusCode);
            return new TenantAccessState(tenantId, DomainState.SUSPENDIDA, IsFound: false, IsAvailable: false);
        }
    }

    internal static async Task<GetTenantAccessStateResponse?> ReadAsync(
        InternalGrpcClient<TenantAccessService.TenantAccessServiceClient> transport, Guid tenantId, CancellationToken ct)
    {
        var client = new TenantAccessService.TenantAccessServiceClient(transport.Channel);
        using var call = client.GetTenantAccessStateAsync(new GetTenantAccessStateRequest { TenantId = tenantId.ToString("D") }, transport.Call(ct));
        var reply = await call.ResponseAsync;
        return IsValid(reply, tenantId) ? reply : null;
    }

    private static bool IsValid(GetTenantAccessStateResponse reply, Guid tenantId) =>
        tenantId != Guid.Empty && Guid.TryParseExact(reply.TenantId, "D", out var returned) && returned == tenantId &&
        (reply.State is ProtoState.Activa or ProtoState.PendienteAdmin or ProtoState.Suspendida) &&
        (!reply.MayAuthenticate || reply.State == ProtoState.Activa) &&
        !string.IsNullOrWhiteSpace(reply.Slug) && !string.IsNullOrWhiteSpace(reply.Name) &&
        DateTimeOffset.TryParse(reply.EvaluatedAtGmt6, CultureInfo.InvariantCulture, DateTimeStyles.None, out var evaluatedAt) &&
        evaluatedAt.Offset == TimeSpan.FromHours(-6);
}
