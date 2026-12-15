using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MultiSport.Api.Features.Statistics.Models.Dtos;
using MultiSport.Api.Features.Statistics.Services;

namespace MultiSport.Api.Features.Statistics.Endpoints;

public static class StatisticsEndpoints
{
    public static void MapStatisticsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/statistics")
                       .WithTags("Statistics")
                       .RequireAuthorization();

        group.MapGet("/overview", GetOverview)
             .WithName("GetStatisticsOverview")
             .WithSummary("Resumen financiero por actividad, evolución temporal, distribución por actividad y medios de pago")
             .Produces<StatisticsOverviewResponse>(StatusCodes.Status200OK)
             .ProducesProblem(StatusCodes.Status400BadRequest)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/courts-sports", GetCourtsSports)
             .WithName("GetStatisticsCourtsSports")
             .WithSummary("Rendimiento por cancha con conciliación financiera, rendimiento por deporte y mapa de calor de demanda")
             .Produces<StatisticsCourtsSportsResponse>(StatusCodes.Status200OK)
             .ProducesProblem(StatusCodes.Status400BadRequest)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/tournaments-events", GetTournamentsEvents)
             .WithName("GetStatisticsTournamentsEvents")
             .WithSummary("Rendimiento detallado de torneos (inscripciones y partidos) y eventos especiales")
             .Produces<StatisticsTournamentsEventsResponse>(StatusCodes.Status200OK)
             .ProducesProblem(StatusCodes.Status400BadRequest)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/customers-coupons", GetCustomersCoupons)
             .WithName("GetStatisticsCustomersCoupons")
             .WithSummary("Top clientes (turnos y eventos), recurrencia y rendimiento de cupones y descuentos")
             .Produces<StatisticsCustomersCouponsResponse>(StatusCodes.Status200OK)
             .ProducesProblem(StatusCodes.Status400BadRequest)
             .Produces(StatusCodes.Status401Unauthorized);
    }

    private static bool TryExtractComplexId(ClaimsPrincipal principal, out Guid complexId)
    {
        var claim = principal.FindFirstValue("complex_id");
        return Guid.TryParse(claim, out complexId);
    }

    private static async Task<Results<Ok<StatisticsOverviewResponse>, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> GetOverview(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? courtId,
        [FromQuery] Guid? sportId,
        [FromQuery] string? activityType,
        IStatisticsService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        if (!TryExtractComplexId(claimsPrincipal, out var complexId))
        {
            return TypedResults.Unauthorized();
        }

        return await service.GetOverviewAsync(
            complexId,
            new StatisticsQueryRequest(fromDate, toDate, courtId, sportId, activityType),
            ct);
    }

    private static async Task<Results<Ok<StatisticsCourtsSportsResponse>, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> GetCourtsSports(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? courtId,
        [FromQuery] Guid? sportId,
        [FromQuery] string? activityType,
        IStatisticsService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        if (!TryExtractComplexId(claimsPrincipal, out var complexId))
        {
            return TypedResults.Unauthorized();
        }

        return await service.GetCourtsSportsAsync(
            complexId,
            new StatisticsQueryRequest(fromDate, toDate, courtId, sportId, activityType),
            ct);
    }

    private static async Task<Results<Ok<StatisticsTournamentsEventsResponse>, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> GetTournamentsEvents(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? courtId,
        [FromQuery] Guid? sportId,
        [FromQuery] string? activityType,
        IStatisticsService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        if (!TryExtractComplexId(claimsPrincipal, out var complexId))
        {
            return TypedResults.Unauthorized();
        }

        return await service.GetTournamentsEventsAsync(
            complexId,
            new StatisticsQueryRequest(fromDate, toDate, courtId, sportId, activityType),
            ct);
    }

    private static async Task<Results<Ok<StatisticsCustomersCouponsResponse>, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> GetCustomersCoupons(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? courtId,
        [FromQuery] Guid? sportId,
        [FromQuery] string? activityType,
        IStatisticsService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        if (!TryExtractComplexId(claimsPrincipal, out var complexId))
        {
            return TypedResults.Unauthorized();
        }

        return await service.GetCustomersCouponsAsync(
            complexId,
            new StatisticsQueryRequest(fromDate, toDate, courtId, sportId, activityType),
            ct);
    }
}
