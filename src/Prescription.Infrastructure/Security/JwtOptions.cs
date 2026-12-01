namespace Prescription.Infrastructure.Security;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "saas-identity";
    public string Audience { get; set; } = "vital-saas";
    public string? KeyId { get; set; }
    public string PublicKeyPem { get; set; } = string.Empty;
    public string? PublicKeyPemPath { get; set; }
}
