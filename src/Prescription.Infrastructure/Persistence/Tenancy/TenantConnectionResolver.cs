using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using SysDirectory = System.IO.Directory;

namespace Prescription.Infrastructure.Persistence.Tenancy;

public sealed class TenantConnectionResolver(
    IOptionsMonitor<TenantDatabasesOptions> optionsMonitor,
    PostgreSqlTlsTrustResolver? tlsTrustResolver = null,
    ILogger<TenantConnectionResolver>? logger = null)
    : ITenantConnectionResolver
{
    private readonly PostgreSqlTlsTrustResolver _tlsTrustResolver = tlsTrustResolver ?? new PostgreSqlTlsTrustResolver(optionsMonitor);
    private readonly ILogger _logger = logger ?? NullLogger<TenantConnectionResolver>.Instance;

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
            if (TryResolveFromSecretsDirectory(opts.SecretsDirectory, tenantId, out var rawFromDir))
            {
                return TryApplyTrustAndDestinationPolicies(tenantId, rawFromDir, opts, out connectionString);
            }
        }

        foreach (var entry in opts.Connections)
        {
            if (Guid.TryParse(entry.Key, out var configuredTenantId) &&
                configuredTenantId == tenantId &&
                !string.IsNullOrWhiteSpace(entry.Value))
            {
                var normalized = NormalizeConnectionString(entry.Value);
                return !string.IsNullOrWhiteSpace(normalized) &&
                       TryApplyTrustAndDestinationPolicies(tenantId, normalized, opts, out connectionString);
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

    private bool TryApplyTrustAndDestinationPolicies(
        Guid tenantId,
        string normalizedConnectionString,
        TenantDatabasesOptions opts,
        out string finalConnectionString)
    {
        finalConnectionString = string.Empty;
        NpgsqlConnectionStringBuilder builder;
        try
        {
            builder = new NpgsqlConnectionStringBuilder(normalizedConnectionString);
        }
        catch (ArgumentException)
        {
            _logger.LogError("Cadena de conexion de tenant invalida para TenantId={TenantId}.", tenantId);
            return false;
        }

        if (opts.EnforceDestinationPolicy && !ValidateDestination(tenantId, builder, opts))
        {
            return false;
        }

        if (opts.RequireVerifyFull && !ApplyVerifyFullTrust(tenantId, builder))
        {
            return false;
        }

        finalConnectionString = builder.ConnectionString;
        return true;
    }

    private bool ValidateDestination(Guid tenantId, NpgsqlConnectionStringBuilder builder, TenantDatabasesOptions opts)
    {
        var host = builder.Host?.Trim() ?? string.Empty;
        var expectedStandardHost = $"pg-{tenantId:N}-rw.{opts.ExpectedNamespace.Trim()}.{opts.ServiceDnsSuffix.Trim()}";
        var matchesStandardHost = string.Equals(host, expectedStandardHost, StringComparison.OrdinalIgnoreCase);
        var matchesLegacyHost = opts.LegacyLabException is not null && opts.LegacyLabException.MatchesConnection(tenantId, host);

        if (!matchesStandardHost && !matchesLegacyHost)
        {
            _logger.LogError(
                "Destino PostgreSQL rechazado por host no autorizado para TenantId={TenantId}.",
                tenantId);
            return false;
        }

        if (opts.AllowedPort > 0 && builder.Port != opts.AllowedPort)
        {
            _logger.LogError(
                "Destino PostgreSQL rechazado por puerto no autorizado ({Port}) para TenantId={TenantId}.",
                builder.Port,
                tenantId);
            return false;
        }

        if (!string.IsNullOrWhiteSpace(opts.ExpectedDatabaseName) &&
            !string.Equals(builder.Database?.Trim(), opts.ExpectedDatabaseName.Trim(), StringComparison.Ordinal))
        {
            _logger.LogError(
                "Destino PostgreSQL rechazado por base de datos distinta a '{ExpectedDb}' para TenantId={TenantId}.",
                opts.ExpectedDatabaseName,
                tenantId);
            return false;
        }

        if (!string.IsNullOrWhiteSpace(opts.ExpectedUsername) &&
            !string.Equals(builder.Username?.Trim(), opts.ExpectedUsername.Trim(), StringComparison.Ordinal))
        {
            _logger.LogError(
                "Destino PostgreSQL rechazado por propietario distinto a '{ExpectedUser}' para TenantId={TenantId}.",
                opts.ExpectedUsername,
                tenantId);
            return false;
        }

        return true;
    }

    private bool ApplyVerifyFullTrust(Guid tenantId, NpgsqlConnectionStringBuilder builder)
    {
        if (!string.IsNullOrWhiteSpace(builder.RootCertificate))
        {
            _logger.LogError(
                "Se rechazo RootCertificate arbitrario embebido en DSN para TenantId={TenantId}.",
                tenantId);
            return false;
        }

        if (builder.TryGetValue("Trust Server Certificate", out var tscValue) &&
            bool.TryParse(tscValue?.ToString(), out var tscEnabled) &&
            tscEnabled)
        {
            _logger.LogError(
                "Se rechazo TrustServerCertificate=true en modo VerifyFull obligatorio para TenantId={TenantId}.",
                tenantId);
            return false;
        }

        if (builder.SslMode is not (SslMode.Require or SslMode.VerifyCA or SslMode.VerifyFull))
        {
            _logger.LogError(
                "Se rechazo SslMode inseguro ({SslMode}) en modo VerifyFull obligatorio para TenantId={TenantId}.",
                builder.SslMode,
                tenantId);
            return false;
        }

        var host = builder.Host?.Trim() ?? string.Empty;
        if (!_tlsTrustResolver.TryResolveTrust(tenantId, host, out var resolvedTrust) || resolvedTrust is null)
        {
            return false;
        }

        builder.SslMode = SslMode.VerifyFull;
        builder.RootCertificate = resolvedTrust.CaCertificatePath;
        return true;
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
                    var key = Uri.UnescapeDataString(kv[0]).Trim();
                    var val = kv.Length > 1 ? Uri.UnescapeDataString(kv[1]).Trim() : string.Empty;
                    if (key.Equals("sslmode", StringComparison.OrdinalIgnoreCase) &&
                        Enum.TryParse<SslMode>(val, ignoreCase: true, out var sslMode))
                    {
                        builder.SslMode = sslMode;
                    }
                    else if (key.Equals("sslrootcert", StringComparison.OrdinalIgnoreCase) &&
                             !string.IsNullOrWhiteSpace(val))
                    {
                        builder.RootCertificate = val;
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

                var sslText = ReadSecretPart(tenantDir, "sslmode");
                if (!string.IsNullOrWhiteSpace(sslText) &&
                    Enum.TryParse<SslMode>(sslText, ignoreCase: true, out var sslMode))
                {
                    builder.SslMode = sslMode;
                }

                connectionString = NormalizeHostBuilder(builder).ConnectionString;
                return true;
            }
        }

        return false;
    }

    private static string? ReadSecretPart(string dir, string name)
    {
        var path = Path.Combine(dir, name);
        if (!File.Exists(path))
        {
            return null;
        }

        var text = File.ReadAllText(path).Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }
}
