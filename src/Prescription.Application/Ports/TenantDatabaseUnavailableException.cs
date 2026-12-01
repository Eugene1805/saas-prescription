namespace Prescription.Application.Ports;

public sealed class TenantDatabaseUnavailableException(
    Guid tenantId,
    string errorCode,
    string message,
    Exception? innerException = null)
    : Exception(message, innerException)
{
    public Guid TenantId { get; } = tenantId;
    public string ErrorCode { get; } = errorCode;
}
