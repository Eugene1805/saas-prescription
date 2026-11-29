using Prescription.Application.Ports;

namespace Prescription.Infrastructure.Security;

internal sealed class SystemClockAdapter : IClockPort
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
