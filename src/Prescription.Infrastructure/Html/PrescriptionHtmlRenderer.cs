using System.Net;
using System.Text;
using Prescription.Application.Ports;
using Prescription.Domain.Common;
using Prescription.Domain.ValueObjects;
using DomainPrescription = Prescription.Domain.Entities.Prescription;

namespace Prescription.Infrastructure.Html;

public sealed class PrescriptionHtmlRenderer : IPrescriptionHtmlRenderer
{
    public string Render(DomainPrescription rx)
    {
        var sb = new StringBuilder(2048);
        Func<string?, string> enc = static v => WebUtility.HtmlEncode(v) ?? string.Empty;

        var folio = enc(rx.Folio);
        var clinic = enc(rx.ClinicDisplayName);
        var patientName = enc(rx.PatientDisplayName);
        var patientCode = enc(rx.PatientCode ?? rx.PatientId.ToString());
        var authorName = enc(rx.AuthorName);
        var authorTitle = enc(rx.AuthorTitle ?? "Medico Especialista");
        var specialty = enc(rx.AuthorSpecialty);
        var license = enc(rx.AuthorLicenseCode ?? "Pendiente de atribucion");
        var createdGmt6 = enc(Gmt6Clock.FormatIsoGmt6(rx.CreatedAtUtc));
        var issuedGmt6 = rx.IssuedAtUtc is DateTimeOffset issued
            ? enc(Gmt6Clock.FormatIsoGmt6(issued))
            : "Pendiente de emision";
        var instructions = string.IsNullOrWhiteSpace(rx.GeneralInstructions)
            ? "Sin indicaciones adicionales registradas."
            : enc(rx.GeneralInstructions);

        var statusBadge = rx.Status switch
        {
            PrescriptionStatus.EMITIDA => "<span class=\"badge badge-issued\">EMITIDA</span>",
            PrescriptionStatus.ANULADA => "<span class=\"badge badge-cancelled\">ANULADA</span>",
            _ => "<span class=\"badge badge-draft\">BORRADOR (SIN VALIDEZ DE EMISION)</span>",
        };

        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"es\">");
        sb.AppendLine("<head>");
        sb.AppendLine("  <meta charset=\"utf-8\" />");
        sb.AppendLine("  <meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\" />");
        sb.AppendLine($"  <title>Receta {folio} - SaaS Vital</title>");
        sb.AppendLine("  <style>");
        sb.AppendLine("    body { font-family: system-ui, -apple-system, Segoe UI, Roboto, sans-serif; color: #0f172a; background: #f8fafc; margin: 0; padding: 24px; }");
        sb.AppendLine("    .sheet { max-width: 780px; margin: 0 auto; background: #ffffff; border: 1px solid #cbd5e1; border-radius: 8px; padding: 28px; }");
        sb.AppendLine("    .header { display: flex; justify-content: space-between; align-items: flex-start; border-bottom: 2px solid #0f766e; padding-bottom: 16px; gap: 16px; }");
        sb.AppendLine("    .clinic { font-size: 20px; font-weight: 700; margin: 0; }");
        sb.AppendLine("    .meta { font-size: 13px; color: #475569; margin: 4px 0 0 0; }");
        sb.AppendLine("    .badge { display: inline-block; padding: 4px 10px; border-radius: 4px; font-size: 12px; font-weight: 700; letter-spacing: 0.04em; }");
        sb.AppendLine("    .badge-issued { background: #dcfce7; color: #166534; }");
        sb.AppendLine("    .badge-cancelled { background: #fee2e2; color: #991b1b; }");
        sb.AppendLine("    .badge-draft { background: #fef3c7; color: #92400e; }");
        sb.AppendLine("    .alert-cancelled { margin-top: 16px; padding: 12px 16px; background: #fef2f2; border: 2px solid #dc2626; border-radius: 6px; color: #991b1b; font-size: 14px; }");
        sb.AppendLine("    .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 12px; margin-top: 16px; padding: 12px; background: #f8fafc; border: 1px solid #e2e8f0; border-radius: 6px; font-size: 13px; }");
        sb.AppendLine("    h2 { font-size: 15px; margin: 22px 0 10px 0; color: #0f766e; text-transform: uppercase; letter-spacing: 0.04em; }");
        sb.AppendLine("    .item { padding: 10px 12px; border: 1px solid #e2e8f0; border-radius: 6px; margin-bottom: 8px; }");
        sb.AppendLine("    .item-title { font-weight: 700; font-size: 14px; margin: 0 0 4px 0; }");
        sb.AppendLine("    .item-detail { font-size: 13px; color: #334155; margin: 0; }");
        sb.AppendLine("    .footer { margin-top: 24px; padding-top: 14px; border-top: 1px solid #cbd5e1; font-size: 12px; color: #64748b; }");
        sb.AppendLine("  </style>");
        sb.AppendLine("</head>");
        sb.AppendLine("<body>");
        sb.AppendLine("  <main class=\"sheet\">");
        sb.AppendLine("    <header class=\"header\">");
        sb.AppendLine("      <div>");
        sb.AppendLine($"        <h1 class=\"clinic\">{clinic}</h1>");
        sb.AppendLine($"        <p class=\"meta\">Receta farmacologica formal - Folio: <strong>{folio}</strong></p>");
        sb.AppendLine($"        <p class=\"meta\">Emision (GMT-6): {issuedGmt6} | Creacion: {createdGmt6}</p>");
        sb.AppendLine("      </div>");
        sb.AppendLine($"      <div>{statusBadge}</div>");
        sb.AppendLine("    </header>");

        if (rx.Status == PrescriptionStatus.ANULADA)
        {
            var reason = enc(rx.CancellationReason ?? "No especificado");
            var cancelledBy = enc(rx.CancelledByName ?? rx.AuthorName);
            var cancelledAt = rx.CancelledAtUtc is DateTimeOffset cancelledUtc
                ? enc(Gmt6Clock.FormatIsoGmt6(cancelledUtc))
                : "GMT-6";
            sb.AppendLine("    <section class=\"alert-cancelled\" role=\"alert\">");
            sb.AppendLine($"      <strong>RECETA ANULADA:</strong> {reason}<br />");
            sb.AppendLine($"      Anulada por {cancelledBy} el {cancelledAt} (GMT-6). Este registro se conserva unicamente con fines historicos.");
            sb.AppendLine("    </section>");
        }

        sb.AppendLine("    <section class=\"grid\">");
        sb.AppendLine($"      <div><strong>Paciente:</strong><br />{patientName} ({patientCode})</div>");
        sb.AppendLine($"      <div><strong>Especialista:</strong><br />{authorName} - {authorTitle} ({specialty})</div>");
        sb.AppendLine($"      <div><strong>Atribucion profesional ficticia:</strong><br />{license}</div>");
        sb.AppendLine("    </section>");

        sb.AppendLine("    <h2>Medicamentos prescritos</h2>");
        if (rx.Items.Count == 0)
        {
            sb.AppendLine("    <p class=\"item-detail\">Sin medicamentos capturados en este borrador.</p>");
        }
        else
        {
            foreach (var item in rx.Items.OrderBy(i => i.SortOrder))
            {
                sb.AppendLine("    <div class=\"item\">");
                sb.AppendLine($"      <p class=\"item-title\">{item.SortOrder}. {enc(item.Medication)} ({enc(item.Dose)})</p>");
                sb.AppendLine($"      <p class=\"item-detail\">Frecuencia: {enc(item.Frequency)} | Duracion: {enc(item.Duration)}</p>");
                if (!string.IsNullOrWhiteSpace(item.Notes))
                {
                    sb.AppendLine($"      <p class=\"item-detail\">Notas: {enc(item.Notes)}</p>");
                }

                sb.AppendLine("    </div>");
            }
        }

        sb.AppendLine("    <h2>Indicaciones generales</h2>");
        sb.AppendLine($"    <p>{instructions}</p>");
        sb.AppendLine("    <footer class=\"footer\">");
        sb.AppendLine("      Documento academico generado por SaaS Vital (datos exclusivamente sinteticos; zona horaria fija GMT-6 Mexico).");
        sb.AppendLine("    </footer>");
        sb.AppendLine("  </main>");
        sb.AppendLine("</body>");
        sb.AppendLine("</html>");

        return sb.ToString();
    }
}
