using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using MultiSport.Api.Features.Coupons.Models.Dtos;
using MultiSport.Api.Features.Coupons.Services;

namespace MultiSport.Api.Features.Coupons.Endpoints;

public static class CouponEndpoints
{
    public static IEndpointRouteBuilder MapCouponEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/coupons")
                       .WithTags("Coupons")
                       .RequireAuthorization();

        group.MapGet("/", GetPagedCoupons)
             .WithName("GetPagedCoupons")
             .WithSummary("Lista cupones paginados de a 10 ordenando vigentes y programados primero, y caducados/cancelados del más reciente al más antiguo")
             .Produces<PagedCouponsResponse>(StatusCodes.Status200OK)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/eligible", GetEligibleCoupons)
             .WithName("GetEligibleCoupons")
             .WithSummary("Lista los cupones vigentes elegibles para un deporte y cliente determinados")
             .Produces<IReadOnlyList<EligibleCouponDto>>(StatusCodes.Status200OK)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/validate", ValidateCoupon)
             .WithName("ValidateCoupon")
             .WithSummary("Valida un código de cupón y calcula el descuento resultante sobre el precio del turno")
             .Produces<ValidateCouponResponse>(StatusCodes.Status200OK)
             .ProducesValidationProblem()
             .ProducesProblem(StatusCodes.Status400BadRequest)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/{id:guid}", GetCouponById)
             .WithName("GetCouponById")
             .WithSummary("Obtiene el detalle completo de un cupón y su historial de canjes")
             .Produces<CouponDetailResponse>(StatusCodes.Status200OK)
             .Produces(StatusCodes.Status404NotFound)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/", CreateCoupon)
             .WithName("CreateCoupon")
             .WithSummary("Crea un nuevo cupón de descuento para el complejo")
             .Produces<CouponDetailResponse>(StatusCodes.Status201Created)
             .ProducesValidationProblem()
             .ProducesProblem(StatusCodes.Status400BadRequest)
             .ProducesProblem(StatusCodes.Status409Conflict)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapPut("/{id:guid}", UpdateCoupon)
             .WithName("UpdateCoupon")
             .WithSummary("Actualiza un cupón existente respetando bloqueos de trazabilidad si ya posee canjes")
             .Produces<CouponDetailResponse>(StatusCodes.Status200OK)
             .ProducesValidationProblem()
             .Produces(StatusCodes.Status404NotFound)
             .ProducesProblem(StatusCodes.Status400BadRequest)
             .ProducesProblem(StatusCodes.Status409Conflict)
             .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/{id:guid}/cancel", CancelCoupon)
             .WithName("CancelCoupon")
             .WithSummary("Da de baja definitivamente un cupón preservándolo en el historial paginado")
             .Produces(StatusCodes.Status204NoContent)
             .ProducesValidationProblem()
             .Produces(StatusCodes.Status404NotFound)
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

    private static async Task<Results<Ok<PagedCouponsResponse>, UnauthorizedHttpResult>> GetPagedCoupons(
        [FromQuery] string? query,
        [FromQuery] string? statusFilter,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        ICouponService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        if (!TryGetComplexAndUser(claimsPrincipal, out var complexId, out _))
        {
            return TypedResults.Unauthorized();
        }

        return await service.GetPagedAsync(
            complexId,
            query,
            statusFilter,
            page ?? 1,
            pageSize ?? 10,
            ct);
    }

    private static async Task<Results<Ok<IReadOnlyList<EligibleCouponDto>>, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> GetEligibleCoupons(
        [FromQuery] Guid sportId,
        [FromQuery] Guid? customerId,
        [FromQuery] string? customerPhone,
        ICouponService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        if (!TryGetComplexAndUser(claimsPrincipal, out var complexId, out _))
        {
            return TypedResults.Unauthorized();
        }

        if (sportId == Guid.Empty)
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Deporte requerido",
                Detail = "Indicá un deporte válido para consultar cupones elegibles."
            });
        }

        return await service.GetEligibleAsync(complexId, sportId, customerId, customerPhone, ct);
    }

    private static async Task<Results<Ok<ValidateCouponResponse>, ValidationProblem, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> ValidateCoupon(
        [FromBody] ValidateCouponRequest request,
        IValidator<ValidateCouponRequest> validator,
        ICouponService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        if (!TryGetComplexAndUser(claimsPrincipal, out var complexId, out _))
        {
            return TypedResults.Unauthorized();
        }

        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return TypedResults.ValidationProblem(validation.ToDictionary());
        }

        var result = await service.ValidateAsync(complexId, request, ct);
        return result.Result switch
        {
            Ok<ValidateCouponResponse> ok => ok,
            BadRequest<ProblemDetails> badRequest => badRequest,
            _ => throw new InvalidOperationException("Respuesta inesperada al validar el cupón.")
        };
    }

    private static async Task<Results<Ok<CouponDetailResponse>, NotFound, UnauthorizedHttpResult>> GetCouponById(
        Guid id,
        ICouponService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        if (!TryGetComplexAndUser(claimsPrincipal, out var complexId, out _))
        {
            return TypedResults.Unauthorized();
        }

        var result = await service.GetByIdAsync(id, complexId, ct);
        return result.Result switch
        {
            Ok<CouponDetailResponse> ok => ok,
            NotFound notFound => notFound,
            _ => throw new InvalidOperationException("Respuesta inesperada al consultar el cupón.")
        };
    }

    private static async Task<Results<Created<CouponDetailResponse>, ValidationProblem, BadRequest<ProblemDetails>, Conflict<ProblemDetails>, UnauthorizedHttpResult>> CreateCoupon(
        [FromBody] CreateCouponRequest request,
        IValidator<CreateCouponRequest> validator,
        ICouponService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        if (!TryGetComplexAndUser(claimsPrincipal, out var complexId, out var userId))
        {
            return TypedResults.Unauthorized();
        }

        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return TypedResults.ValidationProblem(validation.ToDictionary());
        }

        var result = await service.CreateAsync(complexId, userId, request, ct);
        return result.Result switch
        {
            Created<CouponDetailResponse> created => created,
            BadRequest<ProblemDetails> badRequest => badRequest,
            Conflict<ProblemDetails> conflict => conflict,
            _ => throw new InvalidOperationException("Respuesta inesperada al crear el cupón.")
        };
    }

    private static async Task<Results<Ok<CouponDetailResponse>, ValidationProblem, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>, UnauthorizedHttpResult>> UpdateCoupon(
        Guid id,
        [FromBody] UpdateCouponRequest request,
        IValidator<UpdateCouponRequest> validator,
        ICouponService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        if (!TryGetComplexAndUser(claimsPrincipal, out var complexId, out var userId))
        {
            return TypedResults.Unauthorized();
        }

        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return TypedResults.ValidationProblem(validation.ToDictionary());
        }

        var result = await service.UpdateAsync(id, complexId, userId, request, ct);
        return result.Result switch
        {
            Ok<CouponDetailResponse> ok => ok,
            NotFound notFound => notFound,
            BadRequest<ProblemDetails> badRequest => badRequest,
            Conflict<ProblemDetails> conflict => conflict,
            _ => throw new InvalidOperationException("Respuesta inesperada al actualizar el cupón.")
        };
    }

    private static async Task<Results<NoContent, ValidationProblem, NotFound, Conflict<ProblemDetails>, UnauthorizedHttpResult>> CancelCoupon(
        Guid id,
        [FromBody] CancelCouponRequest? request,
        IValidator<CancelCouponRequest> validator,
        ICouponService service,
        ClaimsPrincipal claimsPrincipal,
        CancellationToken ct)
    {
        if (!TryGetComplexAndUser(claimsPrincipal, out var complexId, out var userId))
        {
            return TypedResults.Unauthorized();
        }

        var safeRequest = request ?? new CancelCouponRequest();
        var validation = await validator.ValidateAsync(safeRequest, ct);
        if (!validation.IsValid)
        {
            return TypedResults.ValidationProblem(validation.ToDictionary());
        }

        var result = await service.CancelAsync(id, complexId, userId, safeRequest, ct);
        return result.Result switch
        {
            NoContent noContent => noContent,
            NotFound notFound => notFound,
            Conflict<ProblemDetails> conflict => conflict,
            _ => throw new InvalidOperationException("Respuesta inesperada al dar de baja el cupón.")
        };
    }
}
