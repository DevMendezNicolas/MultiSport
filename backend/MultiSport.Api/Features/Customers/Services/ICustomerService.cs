using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MultiSport.Api.Features.Customers.Models.Dtos;

namespace MultiSport.Api.Features.Customers.Services;

public interface ICustomerService
{
    Task<Results<Ok<PagedCustomersResponse>, BadRequest<ProblemDetails>>> GetPagedAsync(
        Guid complexId,
        string? query,
        string? customerType,
        bool? isActive,
        int page,
        int pageSize,
        string? sortBy,
        string? sortDir,
        CancellationToken ct);

    Task<Results<Ok<CustomerDetailResponse>, NotFound>> GetDetailByIdAsync(
        Guid complexId,
        Guid customerId,
        CancellationToken ct);

    Task<Results<Ok<CustomerHistoryResponse>, NotFound>> GetHistoryAsync(
        Guid complexId,
        Guid customerId,
        string? activityType,
        CancellationToken ct);

    Task<Results<Created<CustomerDetailResponse>, Conflict<ProblemDetails>>> CreateAsync(
        Guid complexId,
        Guid userId,
        CreateCustomerRequest request,
        CancellationToken ct);

    Task<Results<Ok<CustomerDetailResponse>, NotFound, Conflict<ProblemDetails>>> UpdateAsync(
        Guid complexId,
        Guid userId,
        Guid customerId,
        UpdateCustomerRequest request,
        CancellationToken ct);

    Task<Results<Ok<CustomerDetailResponse>, NotFound>> UpdateStatusAsync(
        Guid complexId,
        Guid userId,
        Guid customerId,
        UpdateCustomerStatusRequest request,
        CancellationToken ct);
}
