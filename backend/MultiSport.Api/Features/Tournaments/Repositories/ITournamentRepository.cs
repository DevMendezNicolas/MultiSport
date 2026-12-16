using MultiSport.Api.Features.Tournaments.Models.Dtos;
using MultiSport.Api.Features.Tournaments.Models.Entities;

namespace MultiSport.Api.Features.Tournaments.Repositories;

public interface ITournamentRepository
{
    Task<SportInfoRow?> GetActiveSportAsync(Guid sportId, Guid complexId, CancellationToken ct);

    Task<IReadOnlyList<TournamentSummaryResponse>> GetTournamentsByComplexAsync(
        Guid complexId,
        string? status,
        Guid? sportId,
        CancellationToken ct);

    Task<Tournament?> GetTournamentByIdAsync(Guid tournamentId, Guid complexId, CancellationToken ct);
    Task<IReadOnlyList<TournamentStage>> GetStagesAsync(Guid tournamentId, CancellationToken ct);
    Task<IReadOnlyList<TournamentGroup>> GetGroupsAsync(Guid tournamentId, CancellationToken ct);
    Task<IReadOnlyList<TournamentTeam>> GetTeamsAsync(Guid tournamentId, CancellationToken ct);
    Task<TournamentTeam?> GetTeamByIdAsync(Guid tournamentId, Guid teamId, CancellationToken ct);
    Task<IReadOnlyList<TournamentPlayer>> GetPlayersAsync(Guid tournamentId, CancellationToken ct);
    Task<IReadOnlyList<TournamentMatch>> GetMatchesAsync(Guid tournamentId, CancellationToken ct);
    Task<TournamentMatch?> GetMatchByIdAsync(Guid tournamentId, Guid matchId, CancellationToken ct);
    Task<IReadOnlyList<TournamentMatchSet>> GetMatchSetsByTournamentAsync(Guid tournamentId, CancellationToken ct);
    Task<IReadOnlyList<TournamentMatchEvent>> GetMatchEventsByTournamentAsync(Guid tournamentId, CancellationToken ct);
    Task<IReadOnlyList<TournamentSuspension>> GetSuspensionsByTournamentAsync(Guid tournamentId, CancellationToken ct);
    Task<TournamentSuspension?> GetSuspensionByIdAsync(Guid tournamentId, Guid suspensionId, CancellationToken ct);
    Task<IReadOnlyList<TournamentPayment>> GetPaymentsByTournamentAsync(Guid tournamentId, CancellationToken ct);
    Task<IReadOnlyList<CompatibleCourtRow>> GetCompatibleCourtsAsync(Guid complexId, Guid sportId, CancellationToken ct);
    Task<IReadOnlyList<CourtOperatingWindowRow>> GetCourtOperatingWindowsAsync(IReadOnlyList<Guid> courtIds, Guid sportId, CancellationToken ct);
    Task<IReadOnlyList<ActiveRecurringRuleRow>> GetActiveRecurringRulesForCourtsAsync(Guid complexId, IReadOnlyList<Guid> courtIds, CancellationToken ct);
    Task<IReadOnlyList<OccupiedBookingSlotRow>> GetOccupiedSlotsAsync(Guid complexId, IReadOnlyList<Guid> courtIds, DateTimeOffset startUtc, DateTimeOffset endUtc, CancellationToken ct);

    Task<IReadOnlyList<CatalogTeamSummaryResponse>> SearchCatalogTeamsAsync(
        Guid complexId,
        Guid sportId,
        string? search,
        Guid tournamentId,
        CancellationToken ct);

    Task<MasterTeam?> GetMasterTeamByIdAsync(Guid masterTeamId, Guid complexId, CancellationToken ct);
    Task<IReadOnlyList<TeamPlayerMembership>> GetHabitualRosterByMasterTeamIdAsync(Guid masterTeamId, Guid complexId, CancellationToken ct);
    Task<int> GetTournamentsPlayedCountByMasterTeamIdAsync(Guid masterTeamId, CancellationToken ct);
    Task<PlayerLookupResponse> LookupPlayerByDniAsync(Guid complexId, string normalizedDni, Guid? tournamentId, CancellationToken ct);
    Task<IReadOnlyList<MasterPlayer>> GetMasterPlayersByIdsAsync(Guid complexId, IReadOnlyList<Guid> playerIds, CancellationToken ct);

    Task CreateTournamentAsync(
        Tournament tournament,
        IReadOnlyList<TournamentStage> stages,
        IReadOnlyList<TournamentGroup> groups,
        CancellationToken ct);

    Task UpdateTournamentAsync(
        Tournament tournament,
        IReadOnlyList<TournamentStage>? rebuiltStages,
        IReadOnlyList<TournamentGroup>? rebuiltGroups,
        CancellationToken ct);

    Task CancelTournamentAsync(
        Guid tournamentId,
        Guid complexId,
        string reason,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);

    Task CreateTeamWithPlayersAsync(
        Guid complexId,
        MasterTeam? newMasterTeam,
        TournamentTeam team,
        IReadOnlyList<TournamentPlayer> players,
        CancellationToken ct);

    Task UpdateTeamWithPlayersAsync(
        Guid complexId,
        TournamentTeam team,
        IReadOnlyList<TournamentPlayer> toInsert,
        IReadOnlyList<TournamentPlayer> toUpdate,
        IReadOnlyList<Guid> toSoftDeleteIds,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);

    Task ReplaceTeamAsync(
        Guid complexId,
        Guid oldTeamId,
        MasterTeam? newMasterTeam,
        TournamentTeam newTeam,
        IReadOnlyList<TournamentPlayer> newPlayers,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);

    Task WithdrawTeamAsync(
        Guid tournamentId,
        Guid teamId,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);

    Task SaveGeneratedFixtureAsync(
        Guid tournamentId,
        string newTournamentStatus,
        IReadOnlyDictionary<Guid, Guid?> teamGroupAssignments,
        IReadOnlyList<Guid> stageIdsToClearMatches,
        IReadOnlyList<TournamentMatch> newMatches,
        Guid activeStageId,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);

    Task UpsertManualMatchAsync(
        TournamentMatch match,
        bool isInsert,
        Guid tournamentId,
        Guid stageId,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);

    Task DeleteManualMatchAsync(
        Guid tournamentId,
        Guid matchId,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);

    Task SavePlayoffBracketAsync(
        Guid tournamentId,
        Guid regularStageId,
        Guid playoffStageId,
        IReadOnlyList<TournamentMatch> bracketMatches,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);

    Task<MatchScheduleWriteResult> ScheduleMatchAsync(
        Guid complexId,
        Guid tournamentId,
        Guid matchId,
        Guid sportId,
        Guid? existingBookingId,
        Guid courtId,
        DateTimeOffset startTimeUtc,
        DateTimeOffset endTimeUtc,
        int? durationMinutesOverride,
        decimal? matchFeePerTeamOverride,
        decimal bookingTotalPrice,
        decimal bookingPaidAmount,
        string customerName,
        string customerPhone,
        string notes,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);

    Task<bool> UnscheduleMatchAsync(
        Guid complexId,
        Guid tournamentId,
        Guid matchId,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);

    Task SaveMatchResultAndSyncAsync(
        TournamentMatch updatedMatch,
        IReadOnlyList<TournamentMatchSet> sets,
        IReadOnlyList<TournamentMatchEvent> events,
        IReadOnlyList<TournamentMatch> propagatedMatches,
        IReadOnlyList<TournamentSuspension> autoSuspensionsToInsert,
        IReadOnlyList<TournamentSuspension> suspensionsToUpdate,
        IReadOnlyList<Guid> autoSuspensionIdsToSoftDelete,
        Guid? completedStageId,
        bool markTournamentCompleted,
        Guid? championTeamId,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);

    Task UpdateSuspensionAsync(
        TournamentSuspension suspension,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);

    Task RecordPaymentAndSyncBookingAsync(
        TournamentPayment payment,
        Guid? bookingIdToSync,
        decimal updatedBookingPaidAmount,
        decimal bookingTotalPrice,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);
}
