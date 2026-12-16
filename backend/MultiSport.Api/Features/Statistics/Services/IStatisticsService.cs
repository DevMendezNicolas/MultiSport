using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MultiSport.Api.Features.Statistics.Models.Dtos;

namespace MultiSport.Api.Features.Statistics.Services;

public interface IStatisticsService
{
    Task<Results<Ok<StatisticsOverviewResponse>, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> GetOverviewAsync(
        Guid complexId,
        StatisticsQueryRequest request,
        CancellationToken ct);

    Task<Results<Ok<StatisticsCourtsSportsResponse>, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> GetCourtsSportsAsync(
        Guid complexId,
        StatisticsQueryRequest request,
        CancellationToken ct);

    Task<Results<Ok<StatisticsTournamentsEventsResponse>, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> GetTournamentsEventsAsync(
        Guid complexId,
        StatisticsQueryRequest request,
        CancellationToken ct);

    Task<Results<Ok<StatisticsCustomersCouponsResponse>, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> GetCustomersCouponsAsync(
        Guid complexId,
        StatisticsQueryRequest request,
        CancellationToken ct);
}
