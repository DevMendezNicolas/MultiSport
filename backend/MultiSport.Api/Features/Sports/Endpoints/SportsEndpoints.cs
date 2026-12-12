using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MultiSport.Api.Features.Sports.Models.Dtos;
using MultiSport.Api.Features.Sports.Services;

namespace MultiSport.Api.Features.Sports.Endpoints;

public static class SportsEndpoints
{
    public static IEndpointRouteBuilder MapSportsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/sports")
            .WithTags("Sports")
            .RequireAuthorization();

        group.MapGet("/", GetCatalog)
            .WithName("GetComplexSportsCatalog")
            .WithSummary("Obtiene los deportes habilitados y el catálogo base disponible para el complejo autenticado")
            .Produces<ComplexSportsCatalogResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/custom", CreateCustomSport)
            .WithName("CreateCustomSport")
            .WithSummary("Crea un deporte propio aislado para el complejo autenticado")
            .Produces<ComplexSportItemResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapPut("/custom/{id:guid}", UpdateCustomSport)
            .WithName("UpdateCustomSport")
            .WithSummary("Actualiza un deporte propio del complejo autenticado")
            .Produces<ComplexSportItemResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapDelete("/custom/{id:guid}", DeleteCustomSport)
            .WithName("DeleteCustomSport")
            .WithSummary("Da de baja lógica un deporte propio si no tiene uso activo en el complejo")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/base/{id:guid}/enable", EnableBaseSport)
            .WithName("EnableBaseSport")
            .WithSummary("Habilita un deporte del catálogo base para el complejo autenticado")
            .Produces<ComplexSportItemResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/base/{id:guid}/disable", DisableBaseSport)
            .WithName("DisableBaseSport")
            .WithSummary("Deshabilita un deporte del catálogo base para el complejo si no tiene uso activo")
            .Produces<ComplexSportItemResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }

    private static bool TryGetContext(ClaimsPrincipal user, out Guid complexId, out Guid userId)
    {
        var complexClaim = user.FindFirst("complex_id")?.Value;
        var subClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user.FindFirst("sub")?.Value;
        var hasComplex = Guid.TryParse(complexClaim, out complexId);
        var hasUser = Guid.TryParse(subClaim, out userId);
        return hasComplex && hasUser;
    }

    private static async Task<Results<Ok<ComplexSportsCatalogResponse>, UnauthorizedHttpResult>> GetCatalog(
        ISportService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (!TryGetContext(user, out var complexId, out _))
        {
            return TypedResults.Unauthorized();
        }

        return await service.GetCatalogAsync(complexId, ct);
    }

    private static async Task<Results<Created<ComplexSportItemResponse>, ValidationProblem, Conflict<ProblemDetails>, UnauthorizedHttpResult>> CreateCustomSport(
        [FromBody] CreateCustomSportRequest request,
        IValidator<CreateCustomSportRequest> validator,
        ISportService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return TypedResults.ValidationProblem(validation.ToDictionary());
        }

        if (!TryGetContext(user, out var complexId, out var userId))
        {
            return TypedResults.Unauthorized();
        }

        var result = await service.CreateCustomSportAsync(complexId, userId, request, ct);
        return result.Result switch
        {
            Created<ComplexSportItemResponse> created => created,
            Conflict<ProblemDetails> conflict => conflict,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de deportes.")
        };
    }

    private static async Task<Results<Ok<ComplexSportItemResponse>, ValidationProblem, NotFound, Conflict<ProblemDetails>, UnauthorizedHttpResult>> UpdateCustomSport(
        Guid id,
        [FromBody] UpdateCustomSportRequest request,
        IValidator<UpdateCustomSportRequest> validator,
        ISportService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return TypedResults.ValidationProblem(validation.ToDictionary());
        }

        if (!TryGetContext(user, out var complexId, out _))
        {
            return TypedResults.Unauthorized();
        }

        var result = await service.UpdateCustomSportAsync(complexId, id, request, ct);
        return result.Result switch
        {
            Ok<ComplexSportItemResponse> ok => ok,
            NotFound nf => nf,
            Conflict<ProblemDetails> conflict => conflict,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de deportes.")
        };
    }

    private static async Task<Results<NoContent, NotFound, Conflict<ProblemDetails>, UnauthorizedHttpResult>> DeleteCustomSport(
        Guid id,
        ISportService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (!TryGetContext(user, out var complexId, out var userId))
        {
            return TypedResults.Unauthorized();
        }

        var result = await service.DeleteCustomSportAsync(complexId, id, userId, ct);
        return result.Result switch
        {
            NoContent nc => nc,
            NotFound nf => nf,
            Conflict<ProblemDetails> conflict => conflict,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de deportes.")
        };
    }

    private static async Task<Results<Ok<ComplexSportItemResponse>, NotFound, UnauthorizedHttpResult>> EnableBaseSport(
        Guid id,
        ISportService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (!TryGetContext(user, out var complexId, out var userId))
        {
            return TypedResults.Unauthorized();
        }

        var result = await service.EnableBaseSportAsync(complexId, id, userId, ct);
        return result.Result switch
        {
            Ok<ComplexSportItemResponse> ok => ok,
            NotFound nf => nf,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de deportes.")
        };
    }

    private static async Task<Results<Ok<ComplexSportItemResponse>, NotFound, Conflict<ProblemDetails>, UnauthorizedHttpResult>> DisableBaseSport(
        Guid id,
        ISportService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (!TryGetContext(user, out var complexId, out var userId))
        {
            return TypedResults.Unauthorized();
        }

        var result = await service.DisableBaseSportAsync(complexId, id, userId, ct);
        return result.Result switch
        {
            Ok<ComplexSportItemResponse> ok => ok,
            NotFound nf => nf,
            Conflict<ProblemDetails> conflict => conflict,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de deportes.")
        };
    }
}
