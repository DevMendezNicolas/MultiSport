using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using MultiSport.Api.Features.Events.Models.Dtos;
using MultiSport.Api.Features.Events.Services;

namespace MultiSport.Api.Features.Events.Endpoints;

public static class EventEndpoints
{
    public static IEndpointRouteBuilder MapEventEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/events")
                       .WithTags("Events")
                       .RequireAuthorization();

        group.MapGet("/", GetEvents)
             .WithName("GetEvents")
             .WithSummary("Lista eventos especiales del complejo con filtros por estado, fecha, cliente o búsqueda")
             .Produces<IReadOnlyList<EventSummaryDto>>(StatusCodes.Status200OK)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/{id:guid}", GetEventById)
             .WithName("GetEventById")
             .WithSummary("Obtiene el detalle completo del evento, canchas, desglose de precios y pagos")
             .Produces<EventDetailResponse>(StatusCodes.Status200OK)
             .Produces(StatusCodes.Status404NotFound)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/availability", CheckAvailability)
             .WithName("CheckEventAvailability")
             .WithSummary("Verifica disponibilidad y conflictos de las canchas seleccionadas sin calcular precios")
             .Produces<EventAvailabilityResponse>(StatusCodes.Status200OK)
             .ProducesValidationProblem()
             .ProducesProblem(StatusCodes.Status400BadRequest)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/reference-price", GetReferencePrice)
             .WithName("GetEventReferencePrice")
             .WithSummary("Calcula opcionalmente el precio de referencia de turnos regulares redondeado hacia arriba a miles")
             .Produces<EventReferencePriceResponse>(StatusCodes.Status200OK)
             .ProducesValidationProblem()
             .ProducesProblem(StatusCodes.Status400BadRequest)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/quote", QuoteEvent)
             .WithName("QuoteEvent")
             .WithSummary("Cotiza el costo base por cancha, tramos fuera de horario, recargo/descuento y detecta conflictos")
             .Produces<EventQuoteResponse>(StatusCodes.Status200OK)
             .ProducesValidationProblem()
             .ProducesProblem(StatusCodes.Status400BadRequest)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/", CreateEvent)
             .WithName("CreateEvent")
             .WithSummary("Crea un evento reservando atómicamente todas las canchas seleccionadas con validación GiST")
             .Produces<EventDetailResponse>(StatusCodes.Status201Created)
             .ProducesValidationProblem()
             .ProducesProblem(StatusCodes.Status400BadRequest)
             .ProducesProblem(StatusCodes.Status409Conflict)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapPut("/{id:guid}", UpdateEvent)
             .WithName("UpdateEvent")
             .WithSummary("Actualiza un evento, sus canchas y horario atómicamente recalculando el presupuesto")
             .Produces<EventDetailResponse>(StatusCodes.Status200OK)
             .ProducesValidationProblem()
             .Produces(StatusCodes.Status404NotFound)
             .ProducesProblem(StatusCodes.Status400BadRequest)
             .ProducesProblem(StatusCodes.Status409Conflict)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/{id:guid}/payments", RecordEventPayment)
             .WithName("RecordEventPayment")
             .WithSummary("Registra un pago parcial, seña o cancelación de saldo para el evento (append-only)")
             .Produces<EventPaymentResponse>(StatusCodes.Status200OK)
             .ProducesValidationProblem()
             .Produces(StatusCodes.Status404NotFound)
             .ProducesProblem(StatusCodes.Status400BadRequest)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/{id:guid}/cancel", CancelEvent)
             .WithName("CancelEvent")
             .WithSummary("Cancela un evento, libera todas sus canchas y registra reembolso negativo opcional")
             .Produces(StatusCodes.Status204NoContent)
             .ProducesValidationProblem()
             .Produces(StatusCodes.Status404NotFound)
             .ProducesProblem(StatusCodes.Status400BadRequest)
             .ProducesProblem(StatusCodes.Status409Conflict)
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

    private static async Task<Results<Ok<IReadOnlyList<EventSummaryDto>>, UnauthorizedHttpResult>> GetEvents(
        [FromQuery] string? status,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? customerId,
        [FromQuery] string? search,
        IEventService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        var complexClaim = claimsPrincipal.FindFirst("complex_id")?.Value;
        if (!Guid.TryParse(complexClaim, out var complexId))
        {
            return TypedResults.Unauthorized();
        }

        return await service.GetListAsync(complexId, status, fromDate, toDate, customerId, search, ct);
    }

    private static async Task<Results<Ok<EventDetailResponse>, NotFound, UnauthorizedHttpResult>> GetEventById(
        Guid id,
        IEventService service,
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
            Ok<EventDetailResponse> ok => ok,
            NotFound notFound => notFound,
            _ => throw new InvalidOperationException("Respuesta inesperada al obtener detalle del evento.")
        };
    }

    private static async Task<Results<Ok<EventAvailabilityResponse>, ValidationProblem, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> CheckAvailability(
        [FromBody] EventAvailabilityRequest request,
        IValidator<EventAvailabilityRequest> validator,
        IEventService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return TypedResults.ValidationProblem(validation.ToDictionary());
        }

        var complexClaim = claimsPrincipal.FindFirst("complex_id")?.Value;
        if (!Guid.TryParse(complexClaim, out var complexId))
        {
            return TypedResults.Unauthorized();
        }

        var result = await service.CheckAvailabilityAsync(complexId, request, ct);
        return result.Result switch
        {
            Ok<EventAvailabilityResponse> ok => ok,
            BadRequest<ProblemDetails> badRequest => badRequest,
            _ => throw new InvalidOperationException("Respuesta inesperada al verificar disponibilidad del evento.")
        };
    }

    private static async Task<Results<Ok<EventReferencePriceResponse>, ValidationProblem, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> GetReferencePrice(
        [FromBody] EventReferencePriceRequest request,
        IValidator<EventReferencePriceRequest> validator,
        IEventService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return TypedResults.ValidationProblem(validation.ToDictionary());
        }

        var complexClaim = claimsPrincipal.FindFirst("complex_id")?.Value;
        if (!Guid.TryParse(complexClaim, out var complexId))
        {
            return TypedResults.Unauthorized();
        }

        var result = await service.GetReferencePriceAsync(complexId, request, ct);
        return result.Result switch
        {
            Ok<EventReferencePriceResponse> ok => ok,
            BadRequest<ProblemDetails> badRequest => badRequest,
            _ => throw new InvalidOperationException("Respuesta inesperada al calcular precio de referencia del evento.")
        };
    }

    private static async Task<Results<Ok<EventQuoteResponse>, ValidationProblem, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> QuoteEvent(
        [FromBody] EventQuoteRequest request,
        IValidator<EventQuoteRequest> validator,
        IEventService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return TypedResults.ValidationProblem(validation.ToDictionary());
        }

        var complexClaim = claimsPrincipal.FindFirst("complex_id")?.Value;
        if (!Guid.TryParse(complexClaim, out var complexId))
        {
            return TypedResults.Unauthorized();
        }

        var result = await service.GetQuoteAsync(complexId, request, ct);
        return result.Result switch
        {
            Ok<EventQuoteResponse> ok => ok,
            BadRequest<ProblemDetails> badRequest => badRequest,
            _ => throw new InvalidOperationException("Respuesta inesperada al cotizar evento.")
        };
    }

    private static async Task<Results<Created<EventDetailResponse>, ValidationProblem, BadRequest<ProblemDetails>, Conflict<ProblemDetails>, UnauthorizedHttpResult>> CreateEvent(
        [FromBody] CreateEventRequest request,
        IValidator<CreateEventRequest> validator,
        IEventService service,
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
            Created<EventDetailResponse> created => created,
            BadRequest<ProblemDetails> badRequest => badRequest,
            Conflict<ProblemDetails> conflict => conflict,
            _ => throw new InvalidOperationException("Respuesta inesperada al crear evento.")
        };
    }

    private static async Task<Results<Ok<EventDetailResponse>, ValidationProblem, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>, UnauthorizedHttpResult>> UpdateEvent(
        Guid id,
        [FromBody] UpdateEventRequest request,
        IValidator<UpdateEventRequest> validator,
        IEventService service,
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
            Ok<EventDetailResponse> ok => ok,
            NotFound notFound => notFound,
            BadRequest<ProblemDetails> badRequest => badRequest,
            Conflict<ProblemDetails> conflict => conflict,
            _ => throw new InvalidOperationException("Respuesta inesperada al actualizar evento.")
        };
    }

    private static async Task<Results<Ok<EventPaymentResponse>, ValidationProblem, NotFound, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> RecordEventPayment(
        Guid id,
        [FromBody] RecordEventPaymentRequest request,
        IValidator<RecordEventPaymentRequest> validator,
        IEventService service,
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

        var result = await service.RecordPaymentAsync(complexId, userId, id, request, ct);
        return result.Result switch
        {
            Ok<EventPaymentResponse> ok => ok,
            NotFound notFound => notFound,
            BadRequest<ProblemDetails> badRequest => badRequest,
            _ => throw new InvalidOperationException("Respuesta inesperada al registrar pago del evento.")
        };
    }

    private static async Task<Results<NoContent, ValidationProblem, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>, UnauthorizedHttpResult>> CancelEvent(
        Guid id,
        [FromBody] CancelEventRequest request,
        IValidator<CancelEventRequest> validator,
        IEventService service,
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

        var result = await service.CancelAsync(complexId, userId, id, request, ct);
        return result.Result switch
        {
            NoContent noContent => noContent,
            NotFound notFound => notFound,
            BadRequest<ProblemDetails> badRequest => badRequest,
            Conflict<ProblemDetails> conflict => conflict,
            _ => throw new InvalidOperationException("Respuesta inesperada al cancelar evento.")
        };
    }
}
