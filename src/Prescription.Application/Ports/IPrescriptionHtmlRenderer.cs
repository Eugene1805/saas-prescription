using DomainPrescription = Prescription.Domain.Entities.Prescription;

namespace Prescription.Application.Ports;

public interface IPrescriptionHtmlRenderer
{
    string Render(DomainPrescription prescription);
}
