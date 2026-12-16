using MultiSport.Api.Features.Sports.Models.Entities;

namespace MultiSport.Api.Features.Sports.Repositories;

public interface ISportRepository
{
    Task<IReadOnlyList<SportCatalogRow>> GetCatalogByComplexAsync(Guid complexId, CancellationToken ct);
    Task<SportCatalogRow?> GetBaseSportForComplexAsync(Guid complexId, Guid sportId, CancellationToken ct);
    Task<SportCatalogRow?> GetCustomSportForComplexAsync(Guid complexId, Guid sportId, CancellationToken ct);
    Task<SportConflictRow?> FindConflictingSportInComplexAsync(
        Guid complexId,
        string normalizedName,
        Guid? excludeSportId,
        CancellationToken ct);
    Task<SportActiveUsageCounts> GetActiveUsageCountsAsync(Guid complexId, Guid sportId, CancellationToken ct);
    Task SetBaseSportEnabledAsync(
        Guid complexId,
        Guid sportId,
        bool isEnabled,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);
    Task<Guid> CreateCustomSportAsync(
        Guid complexId,
        string name,
        int maxPlayers,
        string? iconUrl,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);
    Task<bool> UpdateCustomSportAsync(
        Guid complexId,
        Guid sportId,
        string name,
        int maxPlayers,
        string? iconUrl,
        DateTimeOffset now,
        CancellationToken ct);
    Task<bool> SoftDeleteCustomSportAsync(
        Guid complexId,
        Guid sportId,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);
}
