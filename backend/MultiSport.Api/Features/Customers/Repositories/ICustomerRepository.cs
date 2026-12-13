using MultiSport.Api.Features.Customers.Models.Dtos;
using MultiSport.Api.Features.Customers.Models.Entities;

namespace MultiSport.Api.Features.Customers.Repositories;

public interface ICustomerRepository
{
    Task<PagedCustomersResponse> GetPagedAsync(
        Guid complexId,
        string? query,
        string? customerType,
        bool? isActive,
        int page,
        int pageSize,
        string sortBy,
        string sortDir,
        CancellationToken ct);

    Task<CustomerDetailResponse?> GetDetailByIdAsync(Guid complexId, Guid customerId, CancellationToken ct);

    Task<CustomerEntity?> GetEntityByIdAsync(Guid complexId, Guid customerId, CancellationToken ct);

    Task<bool> ExistsDocumentInComplexAsync(
        Guid complexId,
        string normalizedDocument,
        Guid? excludeCustomerId,
        CancellationToken ct);

    Task<IReadOnlyList<CustomerHistoryItemDto>> GetHistoryAsync(
        Guid complexId,
        Guid customerId,
        string? activityType,
        CancellationToken ct);

    Task CreateAsync(CustomerEntity customer, CancellationToken ct);

    Task<bool> UpdateAsync(CustomerEntity customer, CancellationToken ct);

    Task<bool> UpdateStatusAsync(
        Guid complexId,
        Guid customerId,
        bool isActive,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);
}
