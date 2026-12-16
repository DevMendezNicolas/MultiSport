using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MultiSport.Api.Features.Tournaments.Models.Dtos;

namespace MultiSport.Api.Features.Tournaments.Services;

public interface ITournamentService
{
    Task<Ok<IReadOnlyList<TournamentSummaryResponse>>> GetAllAsync(
        Guid complexId,
        string? status,
        Guid? sportId,
        CancellationToken ct);

    Task<Results<Ok<TournamentDetailResponse>, NotFound>> GetByIdAsync(
        Guid tournamentId,
        Guid complexId,
        CancellationToken ct);

    Task<Results<Created<TournamentDetailResponse>, BadRequest<ProblemDetails>>> CreateAsync(
        Guid complexId,
        Guid userId,
        CreateTournamentRequest request,
        CancellationToken ct);

    Task<Results<Ok<TournamentDetailResponse>, NotFound, BadRequest<ProblemDetails>>> UpdateAsync(
        Guid tournamentId,
        Guid complexId,
        Guid userId,
        UpdateTournamentRequest request,
        CancellationToken ct);

    Task<Results<NoContent, NotFound, Conflict<ProblemDetails>>> CancelAsync(
        Guid tournamentId,
        Guid complexId,
        Guid userId,
        CancelTournamentRequest request,
        CancellationToken ct);

    Task<Results<Ok<IReadOnlyList<TournamentTeamResponse>>, NotFound>> GetTeamsAsync(
        Guid tournamentId,
        Guid complexId,
        CancellationToken ct);

    Task<Results<Ok<IReadOnlyList<CatalogTeamSummaryResponse>>, NotFound>> GetReusableTeamsAsync(
        Guid tournamentId,
        Guid complexId,
        string? search,
        CancellationToken ct);

    Task<Results<Ok<CatalogTeamDetailResponse>, NotFound>> GetCatalogTeamDetailAsync(
        Guid masterTeamId,
        Guid complexId,
        CancellationToken ct);

    Task<Results<Ok<PlayerLookupResponse>, BadRequest<ProblemDetails>>> LookupPlayerByDniAsync(
        Guid complexId,
        string documentNumber,
        Guid? tournamentId,
        CancellationToken ct);

    Task<Results<Created<TournamentTeamResponse>, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> CreateTeamAsync(
        Guid tournamentId,
        Guid complexId,
        Guid userId,
        CreateTournamentTeamRequest request,
        CancellationToken ct);

    Task<Results<Ok<TournamentTeamResponse>, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> UpdateTeamAsync(
        Guid tournamentId,
        Guid teamId,
        Guid complexId,
        Guid userId,
        UpdateTournamentTeamRequest request,
        CancellationToken ct);

    Task<Results<Ok<TournamentTeamResponse>, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> ReplaceTeamAsync(
        Guid tournamentId,
        Guid teamId,
        Guid complexId,
        Guid userId,
        ReplaceTournamentTeamRequest request,
        CancellationToken ct);

    Task<Results<NoContent, NotFound, BadRequest<ProblemDetails>>> WithdrawTeamAsync(
        Guid tournamentId,
        Guid teamId,
        Guid complexId,
        Guid userId,
        CancellationToken ct);

    Task<Results<Ok<TournamentFixtureResponse>, NotFound>> GetFixtureAsync(
        Guid tournamentId,
        Guid complexId,
        CancellationToken ct);

    Task<Results<Ok<TournamentFixtureResponse>, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> GenerateFixtureAsync(
        Guid tournamentId,
        Guid complexId,
        Guid userId,
        GenerateFixtureRequest request,
        CancellationToken ct);

    Task<Results<Ok<ManualMatchWriteResponse>, NotFound, BadRequest<ProblemDetails>>> UpsertManualMatchAsync(
        Guid tournamentId,
        Guid complexId,
        Guid userId,
        UpsertManualMatchRequest request,
        CancellationToken ct);

    Task<Results<NoContent, NotFound, BadRequest<ProblemDetails>>> DeleteManualMatchAsync(
        Guid tournamentId,
        Guid matchId,
        Guid complexId,
        Guid userId,
        CancellationToken ct);

    Task<Results<Ok<IReadOnlyList<PlayoffPreviewSeedResponse>>, NotFound, BadRequest<ProblemDetails>>> PreviewPlayoffSeedsAsync(
        Guid tournamentId,
        Guid stageId,
        Guid complexId,
        CancellationToken ct);

    Task<Results<Ok<TournamentFixtureResponse>, NotFound, BadRequest<ProblemDetails>>> GeneratePlayoffsAsync(
        Guid tournamentId,
        Guid stageId,
        Guid complexId,
        Guid userId,
        GeneratePlayoffsRequest request,
        CancellationToken ct);

    Task<Results<Ok<IReadOnlyList<CompatibleCourtResponse>>, NotFound>> GetCompatibleCourtsAsync(
        Guid tournamentId,
        Guid complexId,
        CancellationToken ct);

    Task<Results<Ok<TournamentMatchResponse>, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> ScheduleMatchAsync(
        Guid tournamentId,
        Guid matchId,
        Guid complexId,
        Guid userId,
        ScheduleTournamentMatchRequest request,
        CancellationToken ct);

    Task<Results<Ok<BatchScheduleResponse>, NotFound, BadRequest<ProblemDetails>>> BatchScheduleRoundAsync(
        Guid tournamentId,
        Guid stageId,
        int roundNumber,
        Guid complexId,
        Guid userId,
        BatchScheduleRoundRequest request,
        CancellationToken ct);

    Task<Results<NoContent, NotFound, BadRequest<ProblemDetails>>> UnscheduleMatchAsync(
        Guid tournamentId,
        Guid matchId,
        Guid complexId,
        Guid userId,
        CancellationToken ct);

    Task<Results<Ok<TournamentMatchResponse>, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> RecordMatchResultAsync(
        Guid tournamentId,
        Guid matchId,
        Guid complexId,
        Guid userId,
        RecordMatchResultRequest request,
        CancellationToken ct);

    Task<Results<Ok<TournamentStandingsResponse>, NotFound>> GetStandingsAsync(
        Guid tournamentId,
        Guid complexId,
        CancellationToken ct);

    Task<Results<Ok<TournamentStatsResponse>, NotFound>> GetStatsAsync(
        Guid tournamentId,
        Guid complexId,
        CancellationToken ct);

    Task<Results<Ok<TournamentSuspensionResponse>, NotFound>> UpdateSuspensionAsync(
        Guid tournamentId,
        Guid suspensionId,
        Guid complexId,
        Guid userId,
        UpdateSuspensionRequest request,
        CancellationToken ct);

    Task<Results<Ok<TournamentLedgerResponse>, NotFound>> GetLedgerAsync(
        Guid tournamentId,
        Guid complexId,
        CancellationToken ct);

    Task<Results<Created<TournamentPaymentResponse>, NotFound, BadRequest<ProblemDetails>>> RecordPaymentAsync(
        Guid tournamentId,
        Guid teamId,
        Guid complexId,
        Guid userId,
        RecordTournamentPaymentRequest request,
        CancellationToken ct);
}
