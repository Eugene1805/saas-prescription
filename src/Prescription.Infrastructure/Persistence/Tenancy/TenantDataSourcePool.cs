using System.Collections.Concurrent;
using Npgsql;
using Prescription.Application.Ports;

namespace Prescription.Infrastructure.Persistence.Tenancy;

internal sealed class TenantDataSourcePool(ITenantConnectionResolver connectionResolver) : IAsyncDisposable, IDisposable
{
    private readonly ConcurrentDictionary<string, NpgsqlDataSource> _dataSources = new(StringComparer.Ordinal);

    public (string ConnectionString, NpgsqlDataSource DataSource) GetConnection(Guid tenantId)
    {
        if (!connectionResolver.TryResolveConnectionString(tenantId, out var connectionString))
        {
            throw new TenantDatabaseUnavailableException(
                tenantId,
                "TENANT_DATABASE_NOT_CONFIGURED",
                $"No existe configuracion de base de datos PostgreSQL para el tenant {tenantId}.");
        }

        var dataSource = _dataSources.GetOrAdd(connectionString, static cs => new NpgsqlDataSourceBuilder(cs).Build());
        return (connectionString, dataSource);
    }

    public void Dispose()
    {
        foreach (var ds in _dataSources.Values)
        {
            ds.Dispose();
        }

        _dataSources.Clear();
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var ds in _dataSources.Values)
        {
            await ds.DisposeAsync();
        }

        _dataSources.Clear();
    }
}
