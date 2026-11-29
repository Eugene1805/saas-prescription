using Microsoft.Extensions.Options;
using Npgsql;
using SysDirectory = System.IO.Directory;

namespace Prescription.Infrastructure.Persistence.Tenancy;

public sealed class TenantConnectionResolver(IOptionsMonitor<TenantDatabasesOptions> optionsMonitor)
    : ITenantConnectionResolver
{
    public bool TryResolveConnectionString(Guid tenantId, out string connectionString)
    {
        connectionString = string.Empty;
        if (tenantId == Guid.Empty)
        {
            return false;
        }

        var opts = optionsMonitor.CurrentValue;

        if (!string.IsNullOrWhiteSpace(opts.SecretsDirectory) && SysDirectory.Exists(opts.SecretsDirectory))
        {
            if (TryResolveFromSecretsDirectory(opts.SecretsDirectory, tenantId, out connectionString))
            {
                return true;
            }
        }

        foreach (var entry in opts.Connections)
        {
            if (Guid.TryParse(entry.Key, out var configuredTenantId) &&
                configuredTenantId == tenantId &&
                !string.IsNullOrWhiteSpace(entry.Value))
            {
                connectionString = NormalizeConnectionString(entry.Value);
                return !string.IsNullOrWhiteSpace(connectionString);
            }
        }

        return false;
    }

    public IReadOnlyCollection<Guid> ListConfiguredTenantIds()
    {
        var opts = optionsMonitor.CurrentValue;
        var ids = new HashSet<Guid>();

        if (!string.IsNullOrWhiteSpace(opts.SecretsDirectory) && SysDirectory.Exists(opts.SecretsDirectory))
        {
            foreach (var dir in SysDirectory.GetDirectories(opts.SecretsDirectory))
            {
                if (Guid.TryParse(Path.GetFileName(dir), out var dirTenantId) && dirTenantId != Guid.Empty)
                {
                    ids.Add(dirTenantId);
                }
            }

            foreach (var file in SysDirectory.GetFiles(opts.SecretsDirectory))
            {
                var stem = Path.GetFileNameWithoutExtension(file);
                if (Guid.TryParse(stem, out var fileTenantId) && fileTenantId != Guid.Empty)
                {
                    ids.Add(fileTenantId);
                }
            }
        }

        foreach (var entry in opts.Connections)
        {
            if (Guid.TryParse(entry.Key, out var tenantId) &&
                tenantId != Guid.Empty &&
                !string.IsNullOrWhiteSpace(entry.Value))
            {
                ids.Add(tenantId);
            }
        }

        return ids;
    }

    internal static string NormalizeConnectionString(string raw)
    {
        var trimmed = raw.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return string.Empty;
        }

        if (trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            var uri = new Uri(trimmed);
            var builder = new NpgsqlConnectionStringBuilder
            {
                Host = uri.Host,
                Port = uri.Port > 0 ? uri.Port : 5432,
                Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            };

            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                var parts = uri.UserInfo.Split(':', 2);
                builder.Username = Uri.UnescapeDataString(parts[0]);
                if (parts.Length > 1)
                {
                    builder.Password = Uri.UnescapeDataString(parts[1]);
                }
            }

            var query = uri.Query.TrimStart('?');
            if (!string.IsNullOrWhiteSpace(query))
            {
                foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
                {
                    var kv = pair.Split('=', 2);
                    var key = Uri.UnescapeDataString(kv[0]).Trim().ToLowerInvariant();
                    var val = kv.Length > 1 ? Uri.UnescapeDataString(kv[1]).Trim() : string.Empty;
                    if (key == "sslmode" && Enum.TryParse<SslMode>(val, ignoreCase: true, out var sslMode))
                    {
                        builder.SslMode = sslMode;
                    }
                }
            }

            return NormalizeHostBuilder(builder).ConnectionString;
        }

        var csBuilder = new NpgsqlConnectionStringBuilder(trimmed);
        return NormalizeHostBuilder(csBuilder).ConnectionString;
    }

    private static NpgsqlConnectionStringBuilder NormalizeHostBuilder(NpgsqlConnectionStringBuilder builder)
    {
        if (!string.IsNullOrWhiteSpace(builder.Host))
        {
            builder.Host = builder.Host.Trim().Split(',')[0].Trim();
        }

        return builder;
    }

    private static bool TryResolveFromSecretsDirectory(
        string secretsDir,
        Guid tenantId,
        out string connectionString)
    {
        connectionString = string.Empty;
        var tenantKey = tenantId.ToString("D");

        string?[] candidateFiles =
        [
            Path.Combine(secretsDir, tenantKey, "connection"),
            Path.Combine(secretsDir, tenantKey, "uri"),
            Path.Combine(secretsDir, $"{tenantKey}.connection"),
            Path.Combine(secretsDir, $"{tenantKey}.uri"),
        ];

        foreach (var path in candidateFiles)
        {
            if (path is not null && File.Exists(path))
            {
                var content = File.ReadAllText(path);
                connectionString = NormalizeConnectionString(content);
                if (!string.IsNullOrWhiteSpace(connectionString))
                {
                    return true;
                }
            }
        }

        var tenantDir = Path.Combine(secretsDir, tenantKey);
        if (SysDirectory.Exists(tenantDir))
        {
            var host = ReadSecretPart(tenantDir, "host");
            var db = ReadSecretPart(tenantDir, "dbname") ?? ReadSecretPart(tenantDir, "database");
            var user = ReadSecretPart(tenantDir, "username") ?? ReadSecretPart(tenantDir, "user");
            var pass = ReadSecretPart(tenantDir, "password");
            var portStr = ReadSecretPart(tenantDir, "port");

            if (!string.IsNullOrWhiteSpace(host) &&
                !string.IsNullOrWhiteSpace(db) &&
                !string.IsNullOrWhiteSpace(user))
            {
                var builder = new NpgsqlConnectionStringBuilder
                {
                    Host = host,
                    Database = db,
                    Username = user,
                    Password = pass ?? string.Empty,
                    Port = int.TryParse(portStr, out var port) && port > 0 ? port : 5432,
                };
                connectionString = NormalizeHostBuilder(builder).ConnectionString;
                return true;
            }
        }

        return false;
    }

    private static string? ReadSecretPart(string dir, string name)
    {
        var path = Path.Combine(dir, name);
        return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
    }
}
