using Microsoft.AspNetCore.Mvc;
using Prescription.Application.Features.Medications;

namespace Prescription.Api.Endpoints;

public sealed record CreateMedicationHttpRequest(
    string? Code,
    string? GenericName,
    string? CommercialName,
    string? Presentation,
    string? DisplayName,
    string? AdministrationRoute,
    string? SuggestedDose,
    string? SuggestedFrequency,
    string? SuggestedDuration);

public sealed record UpdateMedicationStatusHttpRequest(bool Active);

internal static class MedicationCatalogEndpoints
{
    public static void MapMedicationCatalogEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/v1/medications")
            .WithTags("Medications")
            .RequireAuthorization();

        group.MapGet("/", async (
                HttpContext httpContext,
                SearchMedicationsHandler handler,
                string? q,
                int limit = 15,
                bool includeInactive = false,
                CancellationToken cancellationToken = default) =>
            {
                if (!httpContext.User.TryGetActorContext(out var actor))
                {
                    return Results.Unauthorized();
                }

                var result = await handler.ExecuteAsync(actor, q, limit, includeInactive, cancellationToken);
                return result.IsSuccess
                    ? Results.Ok(result.Value)
                    : ProblemDetailsMapper.ToProblem(result.Error, httpContext);
            })
            .WithName("SearchGlobalMedications")
            .WithSummary("Buscar y autocompletar medicamentos en el catalogo global")
            .Produces<MedicationCatalogSearchResponse>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status401Unauthorized);

        group.MapPost("/", async (
                HttpContext httpContext,
                CreateMedicationHttpRequest request,
                CreateMedicationHandler handler,
                CancellationToken cancellationToken) =>
            {
                if (!httpContext.User.TryGetActorContext(out var actor))
                {
                    return Results.Unauthorized();
                }

                var result = await handler.ExecuteAsync(
                    actor,
                    new CreateMedicationCommand(
                        request.Code,
                        request.GenericName,
                        request.CommercialName,
                        request.Presentation,
                        request.DisplayName,
                        request.AdministrationRoute,
                        request.SuggestedDose,
                        request.SuggestedFrequency,
                        request.SuggestedDuration),
                    cancellationToken);

                return result.IsSuccess
                    ? Results.Created($"/v1/medications/{result.Value.Id}", result.Value)
                    : ProblemDetailsMapper.ToProblem(result.Error, httpContext);
            })
            .WithName("CreateGlobalMedication")
            .WithSummary("Registrar un medicamento en el catalogo global (SUPER_ADMIN)")
            .Produces<MedicationCatalogItemDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        group.MapPatch("/{medicationId:guid}/status", async (
                HttpContext httpContext,
                Guid medicationId,
                UpdateMedicationStatusHttpRequest request,
                UpdateMedicationStatusHandler handler,
                CancellationToken cancellationToken) =>
            {
                if (!httpContext.User.TryGetActorContext(out var actor))
                {
                    return Results.Unauthorized();
                }

                var result = await handler.ExecuteAsync(actor, medicationId, request.Active, cancellationToken);
                return result.IsSuccess
                    ? Results.Ok(result.Value)
                    : ProblemDetailsMapper.ToProblem(result.Error, httpContext);
            })
            .WithName("UpdateGlobalMedicationStatus")
            .WithSummary("Activar o desactivar un medicamento del catalogo global (SUPER_ADMIN)")
            .Produces<MedicationCatalogItemDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);
    }
}
