using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MultiSport.Api.Features.Tournaments.Models.Dtos;
using MultiSport.Api.Features.Tournaments.Services;

namespace MultiSport.Api.Features.Tournaments.Endpoints;

public static class TournamentsEndpoints
{
    public static IEndpointRouteBuilder MapTournamentsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/tournaments")
            .WithTags("Tournaments")
            .RequireAuthorization();

        group.MapGet("/", GetAll).WithName("GetTournaments");
        group.MapGet("/{id:guid}", GetById).WithName("GetTournamentById");
        group.MapPost("/", Create).WithName("CreateTournament");
        group.MapPut("/{id:guid}", Update).WithName("UpdateTournament");
        group.MapPost("/{id:guid}/cancel", Cancel).WithName("CancelTournament");

        group.MapGet("/{id:guid}/teams", GetTeams).WithName("GetTournamentTeams");
        group.MapGet("/{id:guid}/reusable-teams", GetReusableTeams).WithName("GetReusableTournamentTeams");
        group.MapGet("/catalog/teams/{masterTeamId:guid}", GetCatalogTeamDetail).WithName("GetCatalogTeamDetail");
        group.MapGet("/catalog/players/lookup", LookupPlayerByDni).WithName("LookupPlayerByDni");
        group.MapPost("/{id:guid}/teams", CreateTeam).WithName("CreateTournamentTeam");
        group.MapPut("/{id:guid}/teams/{teamId:guid}", UpdateTeam).WithName("UpdateTournamentTeam");
        group.MapPost("/{id:guid}/teams/{teamId:guid}/replace", ReplaceTeam).WithName("ReplaceTournamentTeam");
        group.MapPost("/{id:guid}/teams/{teamId:guid}/withdraw", WithdrawTeam).WithName("WithdrawTournamentTeam");

        group.MapGet("/{id:guid}/fixture", GetFixture).WithName("GetTournamentFixture");
        group.MapPost("/{id:guid}/fixture/generate", GenerateFixture).WithName("GenerateTournamentFixture");
        group.MapPost("/{id:guid}/fixture/manual-matches", UpsertManualMatch).WithName("UpsertManualTournamentMatch");
        group.MapDelete("/{id:guid}/fixture/manual-matches/{matchId:guid}", DeleteManualMatch).WithName("DeleteManualTournamentMatch");
        group.MapGet("/{id:guid}/stages/{stageId:guid}/playoffs-preview", PreviewPlayoffSeeds).WithName("PreviewPlayoffSeeds");
        group.MapPost("/{id:guid}/stages/{stageId:guid}/generate-playoffs", GeneratePlayoffs).WithName("GenerateTournamentPlayoffs");

        group.MapGet("/{id:guid}/compatible-courts", GetCompatibleCourts).WithName("GetTournamentCompatibleCourts");
        group.MapPost("/{id:guid}/matches/{matchId:guid}/schedule", ScheduleMatch).WithName("ScheduleTournamentMatch");
        group.MapPost("/{id:guid}/stages/{stageId:guid}/rounds/{roundNumber:int}/schedule-batch", BatchScheduleRound).WithName("BatchScheduleTournamentRound");
        group.MapPost("/{id:guid}/matches/{matchId:guid}/unschedule", UnscheduleMatch).WithName("UnscheduleTournamentMatch");
        group.MapPost("/{id:guid}/matches/{matchId:guid}/result", RecordMatchResult).WithName("RecordTournamentMatchResult");

        group.MapGet("/{id:guid}/standings", GetStandings).WithName("GetTournamentStandings");
        group.MapGet("/{id:guid}/stats", GetStats).WithName("GetTournamentStats");
        group.MapPut("/{id:guid}/suspensions/{suspensionId:guid}", UpdateSuspension).WithName("UpdateTournamentSuspension");

        group.MapGet("/{id:guid}/payments", GetLedger).WithName("GetTournamentLedger");
        group.MapPost("/{id:guid}/teams/{teamId:guid}/payments", RecordPayment).WithName("RecordTournamentPayment");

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

    private static async Task<Results<Ok<IReadOnlyList<TournamentSummaryResponse>>, UnauthorizedHttpResult>> GetAll(
        [FromQuery] string? status,
        [FromQuery] Guid? sportId,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (!TryGetContext(user, out var complexId, out _)) return TypedResults.Unauthorized();
        return await service.GetAllAsync(complexId, status, sportId, ct);
    }

    private static async Task<Results<Ok<TournamentDetailResponse>, NotFound, UnauthorizedHttpResult>> GetById(
        Guid id,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (!TryGetContext(user, out var complexId, out _)) return TypedResults.Unauthorized();
        var result = await service.GetByIdAsync(id, complexId, ct);
        return result.Result switch
        {
            Ok<TournamentDetailResponse> ok => ok,
            NotFound nf => nf,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Created<TournamentDetailResponse>, ValidationProblem, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> Create(
        [FromBody] CreateTournamentRequest request,
        IValidator<CreateTournamentRequest> validator,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());
        if (!TryGetContext(user, out var complexId, out var userId)) return TypedResults.Unauthorized();

        var result = await service.CreateAsync(complexId, userId, request, ct);
        return result.Result switch
        {
            Created<TournamentDetailResponse> created => created,
            BadRequest<ProblemDetails> bad => bad,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<TournamentDetailResponse>, ValidationProblem, NotFound, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> Update(
        Guid id,
        [FromBody] UpdateTournamentRequest request,
        IValidator<UpdateTournamentRequest> validator,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());
        if (!TryGetContext(user, out var complexId, out var userId)) return TypedResults.Unauthorized();

        var result = await service.UpdateAsync(id, complexId, userId, request, ct);
        return result.Result switch
        {
            Ok<TournamentDetailResponse> ok => ok,
            NotFound nf => nf,
            BadRequest<ProblemDetails> bad => bad,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<NoContent, ValidationProblem, NotFound, Conflict<ProblemDetails>, UnauthorizedHttpResult>> Cancel(
        Guid id,
        [FromBody] CancelTournamentRequest request,
        IValidator<CancelTournamentRequest> validator,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());
        if (!TryGetContext(user, out var complexId, out var userId)) return TypedResults.Unauthorized();

        var result = await service.CancelAsync(id, complexId, userId, request, ct);
        return result.Result switch
        {
            NoContent nc => nc,
            NotFound nf => nf,
            Conflict<ProblemDetails> c => c,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<IReadOnlyList<TournamentTeamResponse>>, NotFound, UnauthorizedHttpResult>> GetTeams(
        Guid id,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (!TryGetContext(user, out var complexId, out _)) return TypedResults.Unauthorized();
        var result = await service.GetTeamsAsync(id, complexId, ct);
        return result.Result switch
        {
            Ok<IReadOnlyList<TournamentTeamResponse>> ok => ok,
            NotFound nf => nf,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<IReadOnlyList<CatalogTeamSummaryResponse>>, NotFound, UnauthorizedHttpResult>> GetReusableTeams(
        Guid id,
        [FromQuery] string? search,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (!TryGetContext(user, out var complexId, out _)) return TypedResults.Unauthorized();
        var result = await service.GetReusableTeamsAsync(id, complexId, search, ct);
        return result.Result switch
        {
            Ok<IReadOnlyList<CatalogTeamSummaryResponse>> ok => ok,
            NotFound nf => nf,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<CatalogTeamDetailResponse>, NotFound, UnauthorizedHttpResult>> GetCatalogTeamDetail(
        Guid masterTeamId,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (!TryGetContext(user, out var complexId, out _)) return TypedResults.Unauthorized();
        var result = await service.GetCatalogTeamDetailAsync(masterTeamId, complexId, ct);
        return result.Result switch
        {
            Ok<CatalogTeamDetailResponse> ok => ok,
            NotFound nf => nf,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<PlayerLookupResponse>, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> LookupPlayerByDni(
        [FromQuery] string? documentNumber,
        [FromQuery] Guid? tournamentId,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (!TryGetContext(user, out var complexId, out _)) return TypedResults.Unauthorized();
        var result = await service.LookupPlayerByDniAsync(complexId, documentNumber ?? string.Empty, tournamentId, ct);
        return result.Result switch
        {
            Ok<PlayerLookupResponse> ok => ok,
            BadRequest<ProblemDetails> bad => bad,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Created<TournamentTeamResponse>, ValidationProblem, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>, UnauthorizedHttpResult>> CreateTeam(
        Guid id,
        [FromBody] CreateTournamentTeamRequest request,
        IValidator<CreateTournamentTeamRequest> validator,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());
        if (!TryGetContext(user, out var complexId, out var userId)) return TypedResults.Unauthorized();

        var result = await service.CreateTeamAsync(id, complexId, userId, request, ct);
        return result.Result switch
        {
            Created<TournamentTeamResponse> created => created,
            NotFound nf => nf,
            BadRequest<ProblemDetails> bad => bad,
            Conflict<ProblemDetails> c => c,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<TournamentTeamResponse>, ValidationProblem, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>, UnauthorizedHttpResult>> UpdateTeam(
        Guid id,
        Guid teamId,
        [FromBody] UpdateTournamentTeamRequest request,
        IValidator<UpdateTournamentTeamRequest> validator,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());
        if (!TryGetContext(user, out var complexId, out var userId)) return TypedResults.Unauthorized();

        var result = await service.UpdateTeamAsync(id, teamId, complexId, userId, request, ct);
        return result.Result switch
        {
            Ok<TournamentTeamResponse> ok => ok,
            NotFound nf => nf,
            BadRequest<ProblemDetails> bad => bad,
            Conflict<ProblemDetails> c => c,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<TournamentTeamResponse>, ValidationProblem, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>, UnauthorizedHttpResult>> ReplaceTeam(
        Guid id,
        Guid teamId,
        [FromBody] ReplaceTournamentTeamRequest request,
        IValidator<ReplaceTournamentTeamRequest> validator,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());
        if (!TryGetContext(user, out var complexId, out var userId)) return TypedResults.Unauthorized();

        var result = await service.ReplaceTeamAsync(id, teamId, complexId, userId, request, ct);
        return result.Result switch
        {
            Ok<TournamentTeamResponse> ok => ok,
            NotFound nf => nf,
            BadRequest<ProblemDetails> bad => bad,
            Conflict<ProblemDetails> c => c,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<NoContent, NotFound, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> WithdrawTeam(
        Guid id,
        Guid teamId,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (!TryGetContext(user, out var complexId, out var userId)) return TypedResults.Unauthorized();
        var result = await service.WithdrawTeamAsync(id, teamId, complexId, userId, ct);
        return result.Result switch
        {
            NoContent nc => nc,
            NotFound nf => nf,
            BadRequest<ProblemDetails> bad => bad,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<TournamentFixtureResponse>, NotFound, UnauthorizedHttpResult>> GetFixture(
        Guid id,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (!TryGetContext(user, out var complexId, out _)) return TypedResults.Unauthorized();
        var result = await service.GetFixtureAsync(id, complexId, ct);
        return result.Result switch
        {
            Ok<TournamentFixtureResponse> ok => ok,
            NotFound nf => nf,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<TournamentFixtureResponse>, ValidationProblem, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>, UnauthorizedHttpResult>> GenerateFixture(
        Guid id,
        [FromBody] GenerateFixtureRequest request,
        IValidator<GenerateFixtureRequest> validator,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());
        if (!TryGetContext(user, out var complexId, out var userId)) return TypedResults.Unauthorized();

        var result = await service.GenerateFixtureAsync(id, complexId, userId, request, ct);
        return result.Result switch
        {
            Ok<TournamentFixtureResponse> ok => ok,
            NotFound nf => nf,
            BadRequest<ProblemDetails> bad => bad,
            Conflict<ProblemDetails> c => c,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<ManualMatchWriteResponse>, ValidationProblem, NotFound, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> UpsertManualMatch(
        Guid id,
        [FromBody] UpsertManualMatchRequest request,
        IValidator<UpsertManualMatchRequest> validator,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());
        if (!TryGetContext(user, out var complexId, out var userId)) return TypedResults.Unauthorized();

        var result = await service.UpsertManualMatchAsync(id, complexId, userId, request, ct);
        return result.Result switch
        {
            Ok<ManualMatchWriteResponse> ok => ok,
            NotFound nf => nf,
            BadRequest<ProblemDetails> bad => bad,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<NoContent, NotFound, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> DeleteManualMatch(
        Guid id,
        Guid matchId,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (!TryGetContext(user, out var complexId, out var userId)) return TypedResults.Unauthorized();
        var result = await service.DeleteManualMatchAsync(id, matchId, complexId, userId, ct);
        return result.Result switch
        {
            NoContent nc => nc,
            NotFound nf => nf,
            BadRequest<ProblemDetails> bad => bad,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<IReadOnlyList<PlayoffPreviewSeedResponse>>, NotFound, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> PreviewPlayoffSeeds(
        Guid id,
        Guid stageId,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (!TryGetContext(user, out var complexId, out _)) return TypedResults.Unauthorized();
        var result = await service.PreviewPlayoffSeedsAsync(id, stageId, complexId, ct);
        return result.Result switch
        {
            Ok<IReadOnlyList<PlayoffPreviewSeedResponse>> ok => ok,
            NotFound nf => nf,
            BadRequest<ProblemDetails> bad => bad,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<TournamentFixtureResponse>, ValidationProblem, NotFound, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> GeneratePlayoffs(
        Guid id,
        Guid stageId,
        [FromBody] GeneratePlayoffsRequest request,
        IValidator<GeneratePlayoffsRequest> validator,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());
        if (!TryGetContext(user, out var complexId, out var userId)) return TypedResults.Unauthorized();

        var result = await service.GeneratePlayoffsAsync(id, stageId, complexId, userId, request, ct);
        return result.Result switch
        {
            Ok<TournamentFixtureResponse> ok => ok,
            NotFound nf => nf,
            BadRequest<ProblemDetails> bad => bad,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<IReadOnlyList<CompatibleCourtResponse>>, NotFound, UnauthorizedHttpResult>> GetCompatibleCourts(
        Guid id,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (!TryGetContext(user, out var complexId, out _)) return TypedResults.Unauthorized();
        var result = await service.GetCompatibleCourtsAsync(id, complexId, ct);
        return result.Result switch
        {
            Ok<IReadOnlyList<CompatibleCourtResponse>> ok => ok,
            NotFound nf => nf,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<TournamentMatchResponse>, ValidationProblem, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>, UnauthorizedHttpResult>> ScheduleMatch(
        Guid id,
        Guid matchId,
        [FromBody] ScheduleTournamentMatchRequest request,
        IValidator<ScheduleTournamentMatchRequest> validator,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());
        if (!TryGetContext(user, out var complexId, out var userId)) return TypedResults.Unauthorized();

        var result = await service.ScheduleMatchAsync(id, matchId, complexId, userId, request, ct);
        return result.Result switch
        {
            Ok<TournamentMatchResponse> ok => ok,
            NotFound nf => nf,
            BadRequest<ProblemDetails> bad => bad,
            Conflict<ProblemDetails> c => c,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<BatchScheduleResponse>, ValidationProblem, NotFound, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> BatchScheduleRound(
        Guid id,
        Guid stageId,
        int roundNumber,
        [FromBody] BatchScheduleRoundRequest request,
        IValidator<BatchScheduleRoundRequest> validator,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());
        if (!TryGetContext(user, out var complexId, out var userId)) return TypedResults.Unauthorized();

        var result = await service.BatchScheduleRoundAsync(id, stageId, roundNumber, complexId, userId, request, ct);
        return result.Result switch
        {
            Ok<BatchScheduleResponse> ok => ok,
            NotFound nf => nf,
            BadRequest<ProblemDetails> bad => bad,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<NoContent, NotFound, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> UnscheduleMatch(
        Guid id,
        Guid matchId,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (!TryGetContext(user, out var complexId, out var userId)) return TypedResults.Unauthorized();
        var result = await service.UnscheduleMatchAsync(id, matchId, complexId, userId, ct);
        return result.Result switch
        {
            NoContent nc => nc,
            NotFound nf => nf,
            BadRequest<ProblemDetails> bad => bad,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<TournamentMatchResponse>, ValidationProblem, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>, UnauthorizedHttpResult>> RecordMatchResult(
        Guid id,
        Guid matchId,
        [FromBody] RecordMatchResultRequest request,
        IValidator<RecordMatchResultRequest> validator,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());
        if (!TryGetContext(user, out var complexId, out var userId)) return TypedResults.Unauthorized();

        var result = await service.RecordMatchResultAsync(id, matchId, complexId, userId, request, ct);
        return result.Result switch
        {
            Ok<TournamentMatchResponse> ok => ok,
            NotFound nf => nf,
            BadRequest<ProblemDetails> bad => bad,
            Conflict<ProblemDetails> c => c,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<TournamentStandingsResponse>, NotFound, UnauthorizedHttpResult>> GetStandings(
        Guid id,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (!TryGetContext(user, out var complexId, out _)) return TypedResults.Unauthorized();
        var result = await service.GetStandingsAsync(id, complexId, ct);
        return result.Result switch
        {
            Ok<TournamentStandingsResponse> ok => ok,
            NotFound nf => nf,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<TournamentStatsResponse>, NotFound, UnauthorizedHttpResult>> GetStats(
        Guid id,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (!TryGetContext(user, out var complexId, out _)) return TypedResults.Unauthorized();
        var result = await service.GetStatsAsync(id, complexId, ct);
        return result.Result switch
        {
            Ok<TournamentStatsResponse> ok => ok,
            NotFound nf => nf,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<TournamentSuspensionResponse>, ValidationProblem, NotFound, UnauthorizedHttpResult>> UpdateSuspension(
        Guid id,
        Guid suspensionId,
        [FromBody] UpdateSuspensionRequest request,
        IValidator<UpdateSuspensionRequest> validator,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());
        if (!TryGetContext(user, out var complexId, out var userId)) return TypedResults.Unauthorized();

        var result = await service.UpdateSuspensionAsync(id, suspensionId, complexId, userId, request, ct);
        return result.Result switch
        {
            Ok<TournamentSuspensionResponse> ok => ok,
            NotFound nf => nf,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Ok<TournamentLedgerResponse>, NotFound, UnauthorizedHttpResult>> GetLedger(
        Guid id,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (!TryGetContext(user, out var complexId, out _)) return TypedResults.Unauthorized();
        var result = await service.GetLedgerAsync(id, complexId, ct);
        return result.Result switch
        {
            Ok<TournamentLedgerResponse> ok => ok,
            NotFound nf => nf,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }

    private static async Task<Results<Created<TournamentPaymentResponse>, ValidationProblem, NotFound, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> RecordPayment(
        Guid id,
        Guid teamId,
        [FromBody] RecordTournamentPaymentRequest request,
        IValidator<RecordTournamentPaymentRequest> validator,
        ITournamentService service,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());
        if (!TryGetContext(user, out var complexId, out var userId)) return TypedResults.Unauthorized();

        var result = await service.RecordPaymentAsync(id, teamId, complexId, userId, request, ct);
        return result.Result switch
        {
            Created<TournamentPaymentResponse> created => created,
            NotFound nf => nf,
            BadRequest<ProblemDetails> bad => bad,
            _ => throw new InvalidOperationException("Respuesta inesperada del servicio de torneos.")
        };
    }
}
