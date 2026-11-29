namespace Prescription.Application.Ports;

public interface IClockPort
{
    DateTimeOffset UtcNow { get; }
}
