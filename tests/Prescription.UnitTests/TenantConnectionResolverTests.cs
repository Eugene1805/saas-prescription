using Microsoft.Extensions.Options;
using Prescription.Infrastructure.Persistence.Tenancy;
using Xunit;

namespace Prescription.UnitTests;

public sealed class TenantConnectionResolverTests
{
    private sealed class StaticOptionsMonitor(TenantDatabasesOptions value) : IOptionsMonitor<TenantDatabasesOptions>
    {
        public TenantDatabasesOptions CurrentValue { get; } = value;
        public TenantDatabasesOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<TenantDatabasesOptions, string?> listener) => null;
    }

    [Fact]
    public void TryResolveConnectionString_SupportsConnectionsMap_AndCnpgSecretsDirectoryFormats()
    {
        var t1 = Guid.NewGuid();
        var t2 = Guid.NewGuid();
        var t3 = Guid.NewGuid();
        var secretsDir = Path.Combine(Path.GetTempPath(), $"rx-cnpg-{Guid.NewGuid():N}");
        Directory.CreateDirectory(secretsDir);
        try
        {
            File.WriteAllText(
                Path.Combine(secretsDir, $"{t2:D}.connection"),
                "postgresql://rx_user:rx_pass@pg-t2-rw.vital:5432/prescription?sslmode=Require");

            var t3Dir = Path.Combine(secretsDir, t3.ToString("D"));
            Directory.CreateDirectory(t3Dir);
            File.WriteAllText(Path.Combine(t3Dir, "host"), "pg-t3-rw.vital");
            File.WriteAllText(Path.Combine(t3Dir, "dbname"), "prescription");
            File.WriteAllText(Path.Combine(t3Dir, "username"), "prescription_owner");
            File.WriteAllText(Path.Combine(t3Dir, "password"), "secret");

            var resolver = new TenantConnectionResolver(new StaticOptionsMonitor(new TenantDatabasesOptions
            {
                SecretsDirectory = secretsDir,
                Connections = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    [t1.ToString()] = "Host=pg-t1-rw.vital,pg-t1-ro.vital;Port=5432;Database=prescription;Username=u;Password=p",
                },
            }));

            Assert.True(resolver.TryResolveConnectionString(t1, out var cs1));
            Assert.Contains("Host=pg-t1-rw.vital", cs1, StringComparison.Ordinal);

            Assert.True(resolver.TryResolveConnectionString(t2, out var cs2));
            Assert.Contains("Host=pg-t2-rw.vital", cs2, StringComparison.Ordinal);
            Assert.Contains("SSL Mode=Require", cs2, StringComparison.OrdinalIgnoreCase);

            Assert.True(resolver.TryResolveConnectionString(t3, out var cs3));
            Assert.Contains("Database=prescription", cs3, StringComparison.Ordinal);

            Assert.False(resolver.TryResolveConnectionString(Guid.NewGuid(), out _));
            Assert.Equal(3, resolver.ListConfiguredTenantIds().Count);
        }
        finally
        {
            Directory.Delete(secretsDir, recursive: true);
        }
    }
}
