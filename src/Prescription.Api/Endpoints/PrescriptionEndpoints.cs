using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Prescription.Application.Features.Cancel;
using Prescription.Application.Features.CancelAndDuplicate;
using Prescription.Application.Features.CreateDraft;
using Prescription.Application.Features.GetById;
using Prescription.Application.Features.Issue;
using Prescription.Application.Features.List;
using Prescription.Application.Features.RenderHtml;
using Prescription.Application.Features.Shared;
using Prescription.Application.Features.UpdateDraft;
using Prescription.Domain.Common;
using Prescription.Domain.ValueObjects;

namespace Prescription.Api.Endpoints;

public sealed record CreatePrescriptionDraftHttpRequest(
    Guid PatientId,
    Guid RecordId,
    Guid EncounterId,
    IReadOnlyCollection<PrescriptionItemInputDto>? Items,
    string? GeneralInstructions);

public sealed record UpdatePrescriptionDraftHttpRequest(
    IReadOnlyCollection<PrescriptionItemInputDto>? Items,
    string? GeneralInstructions);

public sealed record IssuePrescriptionHttpRequest(
    IReadOnlyCollection<PrescriptionItemInputDto>? Items = null,
    string? GeneralInstructions = null);

public sealed record CancelPrescriptionHttpRequest(
    string? Reason);

public sealed record CancelAndDuplicateHttpRequest(
    string? Reason,
    string? IdempotencyKey = null);

internal static class PrescriptionEndpoints
{
    private static readonly JsonSerializerOptions WebJsonOptions = new(JsonSerializerDefaults.Web);

    public static void MapPrescriptionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/v1/prescriptions")
            .WithTags("Prescriptions")
            .RequireAuthorization();

        group.MapGet("/", async (
                HttpContext httpContext,
                ListPrescriptionsHandler handler,
                Guid? recordId,
                Guid? patientId,
                Guid? encounterId,
                string? status,
                CancellationToken cancellationToken) =>
            {
                if (!httpContext.User.TryGetActorContext(out var actor))
                {
                    return Results.Unauthorized();
                }

                PrescriptionStatus? statusFilter = null;
                if (!string.IsNullOrWhiteSpace(status))
                {
                    if (int.TryParse(status.Trim(), out _) ||
                        !Enum.TryParse<PrescriptionStatus>(status.Trim(), ignoreCase: true, out var parsedStatus) ||
                        !Enum.IsDefined(parsedStatus))
                    {
                        return ProblemDetailsMapper.ToProblem(
                            new DomainError("INVALID_PRESCRIPTION_STATUS", "Estado de filtro invalido. Usa BORRADOR, EMITIDA o ANULADA.", 400),
                            httpContext);
                    }

                    statusFilter = parsedStatus;
                }

                var result = await handler.ExecuteAsync(
                    actor,
                    recordId,
                    patientId,
                    encounterId,
                    statusFilter,
                    cancellationToken);

                return result.IsSuccess
                    ? Results.Ok(result.Value)
                    : ProblemDetailsMapper.ToProblem(result.Error, httpContext);
            })
            .WithName("ListPrescriptions")
            .WithSummary("Listar prescripciones autorizadas por clinica, expediente o atencion (CU-07 / CU-08)")
            .Produces<PrescriptionListResponse>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden);

        group.MapGet("/{prescriptionId:guid}", async (
                HttpContext httpContext,
                GetPrescriptionByIdHandler handler,
                Guid prescriptionId,
                CancellationToken cancellationToken) =>
            {
                if (!httpContext.User.TryGetActorContext(out var actor))
                {
                    return Results.Unauthorized();
                }

                var result = await handler.ExecuteAsync(actor, prescriptionId, cancellationToken);
                return result.IsSuccess
                    ? Results.Ok(result.Value)
                    : ProblemDetailsMapper.ToProblem(result.Error, httpContext);
            })
            .WithName("GetPrescriptionById")
            .WithSummary("Consultar detalle y trazabilidad de una receta farmacologica (CU-07)")
            .Produces<PrescriptionDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/{prescriptionId:guid}/html", async (
                HttpContext httpContext,
                RenderPrescriptionHtmlHandler handler,
                Guid prescriptionId,
                CancellationToken cancellationToken) =>
            {
                if (!httpContext.User.TryGetActorContext(out var actor))
                {
                    return Results.Unauthorized();
                }

                var result = await handler.ExecuteAsync(actor, prescriptionId, cancellationToken);
                if (!result.IsSuccess)
                {
                    return ProblemDetailsMapper.ToProblem(result.Error, httpContext);
                }

                httpContext.Response.Headers.CacheControl = "no-store";
                httpContext.Response.Headers.XContentTypeOptions = "nosniff";
                return Results.Content(result.Value, "text/html; charset=utf-8");
            })
            .WithName("RenderPrescriptionHtml")
            .WithSummary("Renderizar plantilla HTML formal de la receta farmacologica (CU-07)")
            .Produces<string>(StatusCodes.Status200OK, "text/html")
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapPost("/", async (
                HttpContext httpContext,
                CreatePrescriptionDraftHttpRequest request,
                CreatePrescriptionDraftHandler handler,
                CancellationToken cancellationToken) =>
            {
                if (!httpContext.User.TryGetActorContext(out var actor))
                {
                    return Results.Unauthorized();
                }

                var result = await handler.ExecuteAsync(
                    actor,
                    new CreatePrescriptionDraftCommand(
                        request.PatientId,
                        request.RecordId,
                        request.EncounterId,
                        request.Items,
                        request.GeneralInstructions),
                    cancellationToken);

                return result.IsSuccess
                    ? Results.Created($"/v1/prescriptions/{result.Value.Id}", result.Value)
                    : ProblemDetailsMapper.ToProblem(result.Error, httpContext);
            })
            .WithName("CreatePrescriptionDraft")
            .WithSummary("Crear un nuevo borrador de prescripcion farmacologica (CU-07)")
            .Produces<PrescriptionDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden);

        group.MapPut("/{prescriptionId:guid}", async (
                HttpContext httpContext,
                Guid prescriptionId,
                UpdatePrescriptionDraftHttpRequest request,
                UpdatePrescriptionDraftHandler handler,
                CancellationToken cancellationToken) =>
            {
                if (!httpContext.User.TryGetActorContext(out var actor))
                {
                    return Results.Unauthorized();
                }

                var result = await handler.ExecuteAsync(
                    actor,
                    new UpdatePrescriptionDraftCommand(
                        prescriptionId,
                        request.Items,
                        request.GeneralInstructions),
                    cancellationToken);

                return result.IsSuccess
                    ? Results.Ok(result.Value)
                    : ProblemDetailsMapper.ToProblem(result.Error, httpContext);
            })
            .WithName("UpdatePrescriptionDraft")
            .WithSummary("Editar contenido de un borrador propio de receta (CU-07)")
            .Produces<PrescriptionDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        group.MapPost("/{prescriptionId:guid}/issue", async (
                HttpContext httpContext,
                Guid prescriptionId,
                IssuePrescriptionHandler handler,
                CancellationToken cancellationToken) =>
            {
                if (!httpContext.User.TryGetActorContext(out var actor))
                {
                    return Results.Unauthorized();
                }

                var (bodyValid, optionalBody, bodyError) =
                    await TryReadOptionalJsonAsync<IssuePrescriptionHttpRequest>(httpContext, cancellationToken);
                if (!bodyValid)
                {
                    return ProblemDetailsMapper.ToProblem(bodyError!, httpContext);
                }

                var result = await handler.ExecuteAsync(
                    actor,
                    new IssuePrescriptionCommand(
                        prescriptionId,
                        optionalBody?.Items,
                        optionalBody?.GeneralInstructions),
                    cancellationToken);

                return result.IsSuccess
                    ? Results.Ok(result.Value)
                    : ProblemDetailsMapper.ToProblem(result.Error, httpContext);
            })
            .WithName("IssuePrescription")
            .WithSummary("Emitir formalmente un borrador de receta validando permiso y atribucion (CU-07 / CU-14)")
            .Produces<PrescriptionDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        group.MapPost("/{prescriptionId:guid}/cancel", async (
                HttpContext httpContext,
                Guid prescriptionId,
                CancelPrescriptionHttpRequest request,
                CancelPrescriptionHandler handler,
                CancellationToken cancellationToken) =>
            {
                if (!httpContext.User.TryGetActorContext(out var actor))
                {
                    return Results.Unauthorized();
                }

                var result = await handler.ExecuteAsync(
                    actor,
                    new CancelPrescriptionCommand(prescriptionId, request.Reason),
                    cancellationToken);

                return result.IsSuccess
                    ? Results.Ok(result.Value)
                    : ProblemDetailsMapper.ToProblem(result.Error, httpContext);
            })
            .WithName("CancelPrescription")
            .WithSummary("Anular una receta EMITIDA conservando historial y motivo obligatorio (CU-07)")
            .Produces<PrescriptionDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        group.MapPost("/{prescriptionId:guid}/cancel-and-duplicate", async (
                HttpContext httpContext,
                Guid prescriptionId,
                CancelAndDuplicateHttpRequest request,
                CancelAndDuplicatePrescriptionHandler handler,
                CancellationToken cancellationToken) =>
            {
                if (!httpContext.User.TryGetActorContext(out var actor))
                {
                    return Results.Unauthorized();
                }

                var headerKey = httpContext.Request.Headers["Idempotency-Key"].FirstOrDefault();
                var effectiveKey = !string.IsNullOrWhiteSpace(headerKey) ? headerKey : request.IdempotencyKey;

                var result = await handler.ExecuteAsync(
                    actor,
                    new CancelAndDuplicatePrescriptionCommand(
                        prescriptionId,
                        request.Reason,
                        effectiveKey),
                    cancellationToken);

                return result.IsSuccess
                    ? Results.Ok(result.Value)
                    : ProblemDetailsMapper.ToProblem(result.Error, httpContext);
            })
            .WithName("CancelAndDuplicatePrescription")
            .WithSummary("Anular una receta EMITIDA y crear un nuevo borrador duplicado en transaccion atomica idempotente (CU-07)")
            .Produces<CancelAndDuplicatePrescriptionResponse>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);
    }

    private static async Task<(bool IsValid, T? Value, DomainError? Error)> TryReadOptionalJsonAsync<T>(
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (httpContext.Request.ContentLength is 0 ||
            string.IsNullOrWhiteSpace(httpContext.Request.ContentType))
        {
            return (true, default, null);
        }

        try
        {
            var value = await JsonSerializer.DeserializeAsync<T>(
                httpContext.Request.Body,
                WebJsonOptions,
                cancellationToken);
            return (true, value, null);
        }
        catch (JsonException)
        {
            return (
                false,
                default,
                new DomainError("INVALID_REQUEST_BODY", "El cuerpo JSON de la solicitud no es valido.", 400));
        }
    }
}
