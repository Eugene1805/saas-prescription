using System.Text;

namespace Prescription.Infrastructure.Integrations;

public sealed class PrescriptionAuthorityOptions
{
    public const string SectionName = "PrescriptionAuthority";

    public string Mode { get; set; } = "Local";
    public string GrpcAddress { get; set; } = "https://identity-api:8090";
    public string ServerCaCertificatePath { get; set; } = string.Empty;
    public string InternalServiceKey { get; set; } = string.Empty;
    public string InternalServiceKeyFilePath { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 3;
    public bool SimulateUnavailable { get; set; }
    public List<LocalPrescriberConfig> Specialists { get; set; } = [];

    public string ResolveInternalServiceKey()
    {
        if (!string.IsNullOrWhiteSpace(InternalServiceKeyFilePath))
        {
            var rawPath = InternalServiceKeyFilePath.Trim();
            if (rawPath.Contains("..", StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "PrescriptionAuthority:InternalServiceKeyFilePath no debe contener segmentos '..'.");
            }

            var fullPath = Path.GetFullPath(rawPath);
            if (!File.Exists(fullPath))
            {
                throw new InvalidOperationException(
                    "El archivo configurado en PrescriptionAuthority:InternalServiceKeyFilePath no existe.");
            }

            return File.ReadAllText(fullPath, Encoding.UTF8).Trim();
        }

        return InternalServiceKey.Trim();
    }
}

public sealed class LocalPrescriberConfig
{
    public Guid TenantId { get; set; }
    public Guid AccountId { get; set; }
    public bool Active { get; set; } = true;
    public bool CanPrescribe { get; set; }
    public string? LicenseCode { get; set; }
    public string? Title { get; set; }
    public string? Specialty { get; set; }
}
