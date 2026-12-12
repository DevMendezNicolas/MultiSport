using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MultiSport.Api.Features.Sports.Models.Dtos;

namespace MultiSport.Api.Features.Sports.Services;

public interface ISportService
{
    Task<Ok<ComplexSportsCatalogResponse>> GetCatalogAsync(Guid complexId, CancellationToken ct);

    Task<Results<Created<ComplexSportItemResponse>, Conflict<ProblemDetails>>> CreateCustomSportAsync(
        Guid complexId,
        Guid userId,
        CreateCustomSportRequest request,
        CancellationToken ct);

    Task<Results<Ok<ComplexSportItemResponse>, NotFound, Conflict<ProblemDetails>>> UpdateCustomSportAsync(
        Guid complexId,
        Guid sportId,
        UpdateCustomSportRequest request,
        CancellationToken ct);

    Task<Results<NoContent, NotFound, Conflict<ProblemDetails>>> DeleteCustomSportAsync(
        Guid complexId,
        Guid sportId,
        Guid userId,
        CancellationToken ct);

    Task<Results<Ok<ComplexSportItemResponse>, NotFound>> EnableBaseSportAsync(
        Guid complexId,
        Guid sportId,
        Guid userId,
        CancellationToken ct);

    Task<Results<Ok<ComplexSportItemResponse>, NotFound, Conflict<ProblemDetails>>> DisableBaseSportAsync(
        Guid complexId,
        Guid sportId,
        Guid userId,
        CancellationToken ct);
}
