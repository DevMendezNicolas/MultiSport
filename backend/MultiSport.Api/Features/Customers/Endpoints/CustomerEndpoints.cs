using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using MultiSport.Api.Features.Customers.Models.Dtos;
using MultiSport.Api.Features.Customers.Services;

namespace MultiSport.Api.Features.Customers.Endpoints;

public static class CustomerEndpoints
{
    public static IEndpointRouteBuilder MapCustomerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/customers")
                       .WithTags("Customers")
                       .RequireAuthorization();

        group.MapGet("/", GetPagedCustomers)
             .WithName("GetPagedCustomers")
             .WithSummary("Lista clientes comerciales del complejo con búsqueda, filtros, ordenamiento y paginación")
             .Produces<PagedCustomersResponse>(StatusCodes.Status200OK)
             .ProducesProblem(StatusCodes.Status400BadRequest)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/{id:guid}", GetCustomerById)
             .WithName("GetCustomerById")
             .WithSummary("Obtiene el detalle completo y resumen de actividad de un cliente")
             .Produces<CustomerDetailResponse>(StatusCodes.Status200OK)
             .Produces(StatusCodes.Status404NotFound)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/{id:guid}/history", GetCustomerHistory)
             .WithName("GetCustomerHistory")
             .WithSummary("Obtiene el historial cronológico unificado del cliente (reservas, turnos fijos y eventos)")
             .Produces<CustomerHistoryResponse>(StatusCodes.Status200OK)
             .Produces(StatusCodes.Status404NotFound)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/", CreateCustomer)
             .WithName("CreateCustomer")
             .WithSummary("Registra un nuevo cliente comercial (persona u organización)")
             .Produces<CustomerDetailResponse>(StatusCodes.Status201Created)
             .ProducesValidationProblem()
             .ProducesProblem(StatusCodes.Status409Conflict)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapPut("/{id:guid}", UpdateCustomer)
             .WithName("UpdateCustomer")
             .WithSummary("Actualiza los datos de un cliente existente")
             .Produces<CustomerDetailResponse>(StatusCodes.Status200OK)
             .ProducesValidationProblem()
             .Produces(StatusCodes.Status404NotFound)
             .ProducesProblem(StatusCodes.Status409Conflict)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapPatch("/{id:guid}/status", UpdateCustomerStatus)
             .WithName("UpdateCustomerStatus")
             .WithSummary("Activa o desactiva un cliente comercial sin perder su historial")
             .Produces<CustomerDetailResponse>(StatusCodes.Status200OK)
             .Produces(StatusCodes.Status404NotFound)
             .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }

    private static bool TryGetComplexAndUser(ClaimsPrincipal claims, out Guid complexId, out Guid userId)
    {
        var complexClaim = claims.FindFirst("complex_id")?.Value;
        var subClaim = claims.FindFirst(ClaimTypes.NameIdentifier)?.Value
                       ?? claims.FindFirst("sub")?.Value;

        var okComplex = Guid.TryParse(complexClaim, out complexId);
        var okUser = Guid.TryParse(subClaim, out userId);
        return okComplex && okUser;
    }

    private static async Task<Results<Ok<PagedCustomersResponse>, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> GetPagedCustomers(
        [FromQuery] string? query,
        [FromQuery] string? customerType,
        [FromQuery] bool? isActive,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        ICustomerService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        var complexClaim = claimsPrincipal.FindFirst("complex_id")?.Value;
        if (!Guid.TryParse(complexClaim, out var complexId))
        {
            return TypedResults.Unauthorized();
        }

        var result = await service.GetPagedAsync(
            complexId,
            query,
            customerType,
            isActive,
            page ?? 1,
            pageSize ?? 20,
            sortBy,
            sortDir,
            ct);

        return result.Result switch
        {
            Ok<PagedCustomersResponse> ok => ok,
            BadRequest<ProblemDetails> badRequest => badRequest,
            _ => throw new InvalidOperationException("Respuesta inesperada al listar clientes.")
        };
    }

    private static async Task<Results<Ok<CustomerDetailResponse>, NotFound, UnauthorizedHttpResult>> GetCustomerById(
        Guid id,
        ICustomerService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        var complexClaim = claimsPrincipal.FindFirst("complex_id")?.Value;
        if (!Guid.TryParse(complexClaim, out var complexId))
        {
            return TypedResults.Unauthorized();
        }

        var result = await service.GetDetailByIdAsync(complexId, id, ct);
        return result.Result switch
        {
            Ok<CustomerDetailResponse> ok => ok,
            NotFound notFound => notFound,
            _ => throw new InvalidOperationException("Respuesta inesperada al consultar cliente.")
        };
    }

    private static async Task<Results<Ok<CustomerHistoryResponse>, NotFound, UnauthorizedHttpResult>> GetCustomerHistory(
        Guid id,
        [FromQuery] string? activityType,
        ICustomerService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        var complexClaim = claimsPrincipal.FindFirst("complex_id")?.Value;
        if (!Guid.TryParse(complexClaim, out var complexId))
        {
            return TypedResults.Unauthorized();
        }

        var result = await service.GetHistoryAsync(complexId, id, activityType, ct);
        return result.Result switch
        {
            Ok<CustomerHistoryResponse> ok => ok,
            NotFound notFound => notFound,
            _ => throw new InvalidOperationException("Respuesta inesperada al consultar historial del cliente.")
        };
    }

    private static async Task<Results<Created<CustomerDetailResponse>, ValidationProblem, Conflict<ProblemDetails>, UnauthorizedHttpResult>> CreateCustomer(
        [FromBody] CreateCustomerRequest request,
        IValidator<CreateCustomerRequest> validator,
        ICustomerService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return TypedResults.ValidationProblem(validation.ToDictionary());
        }

        if (!TryGetComplexAndUser(claimsPrincipal, out var complexId, out var userId))
        {
            return TypedResults.Unauthorized();
        }

        var result = await service.CreateAsync(complexId, userId, request, ct);
        return result.Result switch
        {
            Created<CustomerDetailResponse> created => created,
            Conflict<ProblemDetails> conflict => conflict,
            _ => throw new InvalidOperationException("Respuesta inesperada al crear cliente.")
        };
    }

    private static async Task<Results<Ok<CustomerDetailResponse>, ValidationProblem, NotFound, Conflict<ProblemDetails>, UnauthorizedHttpResult>> UpdateCustomer(
        Guid id,
        [FromBody] UpdateCustomerRequest request,
        IValidator<UpdateCustomerRequest> validator,
        ICustomerService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return TypedResults.ValidationProblem(validation.ToDictionary());
        }

        if (!TryGetComplexAndUser(claimsPrincipal, out var complexId, out var userId))
        {
            return TypedResults.Unauthorized();
        }

        var result = await service.UpdateAsync(complexId, userId, id, request, ct);
        return result.Result switch
        {
            Ok<CustomerDetailResponse> ok => ok,
            NotFound notFound => notFound,
            Conflict<ProblemDetails> conflict => conflict,
            _ => throw new InvalidOperationException("Respuesta inesperada al actualizar cliente.")
        };
    }

    private static async Task<Results<Ok<CustomerDetailResponse>, NotFound, UnauthorizedHttpResult>> UpdateCustomerStatus(
        Guid id,
        [FromBody] UpdateCustomerStatusRequest request,
        ICustomerService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        if (!TryGetComplexAndUser(claimsPrincipal, out var complexId, out var userId))
        {
            return TypedResults.Unauthorized();
        }

        var result = await service.UpdateStatusAsync(complexId, userId, id, request, ct);
        return result.Result switch
        {
            Ok<CustomerDetailResponse> ok => ok,
            NotFound notFound => notFound,
            _ => throw new InvalidOperationException("Respuesta inesperada al actualizar estado del cliente.")
        };
    }
}
