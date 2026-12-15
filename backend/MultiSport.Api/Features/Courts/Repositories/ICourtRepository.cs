using MultiSport.Api.Features.Courts.Models.Dtos;
using MultiSport.Api.Features.Courts.Models.Entities;

namespace MultiSport.Api.Features.Courts.Repositories;

public sealed record CourtAtomicUpdateResult(
    bool Succeeded,
    bool NotFound,
    Court? UpdatedCourt,
    IReadOnlyList<CourtUpdateConflictItem> Conflicts
);

public interface ICourtRepository
{
    Task<bool> CourtNameExistsInComplexAsync(Guid complexId, string name, CancellationToken ct);
    Task<bool> CourtNameExistsInComplexExcludingCourtAsync(Guid complexId, string name, Guid courtId, CancellationToken ct);
    Task<IReadOnlyList<Sport>> GetActiveSportsAsync(Guid complexId, CancellationToken ct);
    Task<IReadOnlyList<Sport>> GetSportsByIdsAsync(IEnumerable<Guid> sportIds, CancellationToken ct);
    Task<IReadOnlyList<Guid>> GetExistingActiveSportIdsAsync(Guid complexId, IEnumerable<Guid> sportIds, CancellationToken ct);
    Task<Court> CreateCourtWithSportsAndPricingRulesAsync(
        Court court,
        IEnumerable<CourtSport> courtSports,
        IEnumerable<CourtPricingRule> pricingRules,
        CancellationToken ct);
    Task<Court?> GetCourtByIdAsync(Guid courtId, Guid complexId, CancellationToken ct);
    Task<IReadOnlyList<CourtSport>> GetCourtSportsByCourtIdAsync(Guid courtId, CancellationToken ct);
    Task<IReadOnlyList<CourtPricingRule>> GetPricingRulesByCourtSportIdsAsync(IEnumerable<Guid> courtSportIds, CancellationToken ct);
    Task<IReadOnlyList<Court>> GetCourtsByComplexIdAsync(Guid complexId, CancellationToken ct);

    Task<int> GetActiveFutureBookingsCountAsync(Guid courtId, CancellationToken ct);
    Task<int> GetActiveFutureBookingsCountForSportAsync(Guid courtId, Guid sportId, CancellationToken ct);
    Task<IReadOnlyList<CourtFutureBooking>> GetActiveFutureBookingsAsync(Guid courtId, CancellationToken ct);
    Task<CourtAtomicUpdateResult> UpdateCourtAtomicallyAsync(
        Court court,
        IReadOnlyList<CourtSport> courtSports,
        IReadOnlyList<CourtPricingRule> pricingRules,
        Func<
            IReadOnlyList<CourtSport>,
            IReadOnlyList<CourtPricingRule>,
            IReadOnlyList<CourtFutureBooking>,
            IReadOnlyList<CourtLegacyRecurringRule>,
            IReadOnlyList<CourtUpdateConflictItem>> evaluateConflicts,
        CancellationToken ct);
    Task<bool> SoftDeleteCourtAsync(Guid courtId, Guid complexId, Guid userId, DateTimeOffset now, CancellationToken ct);
}
