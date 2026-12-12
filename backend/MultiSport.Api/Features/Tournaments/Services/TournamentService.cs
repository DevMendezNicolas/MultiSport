using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Tournaments.Models.Dtos;
using MultiSport.Api.Features.Tournaments.Models.Entities;
using MultiSport.Api.Features.Tournaments.Repositories;
using Npgsql;

namespace MultiSport.Api.Features.Tournaments.Services;

public sealed class TournamentService : ITournamentService
{
    private readonly ITournamentRepository _repository;
    private readonly ILogger<TournamentService> _logger;

    public TournamentService(ITournamentRepository repository, ILogger<TournamentService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<Ok<IReadOnlyList<TournamentSummaryResponse>>> GetAllAsync(
        Guid complexId,
        string? status,
        Guid? sportId,
        CancellationToken ct)
    {
        var items = await _repository.GetTournamentsByComplexAsync(complexId, status, sportId, ct);
        return TypedResults.Ok(items);
    }

    public async Task<Results<Ok<TournamentDetailResponse>, NotFound>> GetByIdAsync(
        Guid tournamentId,
        Guid complexId,
        CancellationToken ct)
    {
        var detail = await BuildTournamentDetailAsync(tournamentId, complexId, ct);
        return detail is null ? TypedResults.NotFound() : TypedResults.Ok(detail);
    }

    public async Task<Results<Created<TournamentDetailResponse>, BadRequest<ProblemDetails>>> CreateAsync(
        Guid complexId,
        Guid userId,
        CreateTournamentRequest request,
        CancellationToken ct)
    {
        var sport = await _repository.GetActiveSportAsync(request.SportId, complexId, ct);
        if (sport is null)
        {
            return BadRequest("Deporte inválido", "La disciplina deportiva seleccionada no existe o no está activa.");
        }

        var scoringMode = TournamentConstants.InferScoringMode(sport.Name);
        var now = DateTimeOffset.UtcNow;
        var tournamentId = Guid.NewGuid();

        var tournament = new Tournament
        {
            Id = tournamentId,
            ComplexId = complexId,
            SportId = sport.Id,
            SportName = sport.Name,
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            Format = request.Format,
            ScoringMode = scoringMode,
            Status = "draft",
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            MatchDurationMinutes = request.MatchDurationMinutes,
            IsHomeAndAway = request.IsHomeAndAway,
            HasThirdPlaceMatch = request.HasThirdPlaceMatch,
            GroupCount = request.Format == "groups_playoffs" ? request.GroupCount ?? 2 : null,
            QualifiersPerGroup = request.Format == "groups_playoffs" ? request.QualifiersPerGroup ?? 2 : null,
            BestThirdPlacesCount = request.Format == "groups_playoffs" ? request.BestThirdPlacesCount : 0,
            PlayoffQualifiersCount = request.Format == "league_playoffs" ? request.PlayoffQualifiersCount ?? 4 : null,
            PlayoffHomeAndAway = request.PlayoffHomeAndAway,
            PlayoffAdvantageMode = request.PlayoffAdvantageMode,
            MinPlayersPerTeam = request.MinPlayersPerTeam,
            MaxPlayersPerTeam = request.MaxPlayersPerTeam,
            PointsWin = request.PointsWin,
            PointsDraw = scoringMode == "sets_games" ? 0 : request.PointsDraw,
            PointsLoss = request.PointsLoss,
            SetsToWin = scoringMode == "sets_games" ? request.SetsToWin ?? 2 : null,
            YellowCardsForSuspension = request.YellowCardsForSuspension,
            ResetYellowCardsOnPlayoffs = request.ResetYellowCardsOnPlayoffs,
            RegistrationFeePerTeam = request.RegistrationFeePerTeam,
            MatchFeePerTeam = request.MatchFeePerTeam,
            FixtureMode = request.FixtureMode,
            CreatedAt = now,
            CreatedBy = userId,
            UpdatedAt = now,
            UpdatedBy = userId
        };

        var (stages, groups) = BuildStagesAndGroups(tournament, now, userId);
        await _repository.CreateTournamentAsync(tournament, stages, groups, ct);

        _logger.LogInformation(
            "Torneo creado exitosamente. TournamentId: {TournamentId}, ComplexId: {ComplexId}, Format: {Format}",
            tournament.Id,
            complexId,
            tournament.Format);

        var detail = await BuildTournamentDetailAsync(tournament.Id, complexId, ct);
        return TypedResults.Created($"/api/v1/tournaments/{tournament.Id}", detail!);
    }

    public async Task<Results<Ok<TournamentDetailResponse>, NotFound, BadRequest<ProblemDetails>>> UpdateAsync(
        Guid tournamentId,
        Guid complexId,
        Guid userId,
        UpdateTournamentRequest request,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        if (tournament.Status is "completed" or "cancelled")
        {
            return BadRequest("Torneo cerrado", "No se pueden modificar las reglas de un torneo finalizado o cancelado.");
        }

        var matches = await _repository.GetMatchesAsync(tournamentId, ct);
        var hasCompletedMatches = matches.Any(m => !m.IsBye && m.Status is "completed" or "walkover");

        var nextFormat = request.Format ?? tournament.Format;
        var nextIsHomeAndAway = request.IsHomeAndAway ?? tournament.IsHomeAndAway;
        var nextHasThirdPlace = request.HasThirdPlaceMatch ?? tournament.HasThirdPlaceMatch;
        var nextGroupCount = nextFormat == "groups_playoffs" ? (request.GroupCount ?? tournament.GroupCount ?? 2) : (int?)null;
        var nextQualifiersPerGroup = nextFormat == "groups_playoffs" ? (request.QualifiersPerGroup ?? tournament.QualifiersPerGroup ?? 2) : (int?)null;
        var nextBestThirds = nextFormat == "groups_playoffs" ? (request.BestThirdPlacesCount ?? tournament.BestThirdPlacesCount) : 0;
        var nextPlayoffQualifiers = nextFormat == "league_playoffs" ? (request.PlayoffQualifiersCount ?? tournament.PlayoffQualifiersCount ?? 4) : (int?)null;
        var nextPlayoffHomeAndAway = request.PlayoffHomeAndAway ?? tournament.PlayoffHomeAndAway;

        var structuralChange = nextFormat != tournament.Format
            || nextIsHomeAndAway != tournament.IsHomeAndAway
            || nextHasThirdPlace != tournament.HasThirdPlaceMatch
            || nextGroupCount != tournament.GroupCount
            || nextQualifiersPerGroup != tournament.QualifiersPerGroup
            || nextBestThirds != tournament.BestThirdPlacesCount
            || nextPlayoffQualifiers != tournament.PlayoffQualifiersCount
            || nextPlayoffHomeAndAway != tournament.PlayoffHomeAndAway;

        if (structuralChange && hasCompletedMatches)
        {
            return BadRequest(
                "Formato bloqueado",
                "No es posible modificar la estructura o formato del torneo porque ya existen partidos con resultado cargado.");
        }

        var now = DateTimeOffset.UtcNow;
        tournament.Name = request.Name.Trim();
        tournament.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        tournament.StartDate = request.StartDate;
        tournament.EndDate = request.EndDate;
        tournament.MatchDurationMinutes = request.MatchDurationMinutes;
        tournament.MinPlayersPerTeam = request.MinPlayersPerTeam;
        tournament.MaxPlayersPerTeam = request.MaxPlayersPerTeam;
        tournament.PointsWin = request.PointsWin;
        tournament.PointsDraw = tournament.ScoringMode == "sets_games" ? 0 : request.PointsDraw;
        tournament.PointsLoss = request.PointsLoss;
        tournament.SetsToWin = tournament.ScoringMode == "sets_games" ? request.SetsToWin ?? 2 : null;
        tournament.YellowCardsForSuspension = request.YellowCardsForSuspension;
        tournament.ResetYellowCardsOnPlayoffs = request.ResetYellowCardsOnPlayoffs;
        tournament.RegistrationFeePerTeam = request.RegistrationFeePerTeam;
        tournament.MatchFeePerTeam = request.MatchFeePerTeam;
        tournament.Format = nextFormat;
        tournament.IsHomeAndAway = nextIsHomeAndAway;
        tournament.HasThirdPlaceMatch = nextHasThirdPlace;
        tournament.GroupCount = nextGroupCount;
        tournament.QualifiersPerGroup = nextQualifiersPerGroup;
        tournament.BestThirdPlacesCount = nextBestThirds;
        tournament.PlayoffQualifiersCount = nextPlayoffQualifiers;
        tournament.PlayoffHomeAndAway = nextPlayoffHomeAndAway;
        tournament.PlayoffAdvantageMode = request.PlayoffAdvantageMode ?? tournament.PlayoffAdvantageMode;
        tournament.FixtureMode = request.FixtureMode ?? tournament.FixtureMode;
        tournament.UpdatedAt = now;
        tournament.UpdatedBy = userId;

        IReadOnlyList<TournamentStage>? rebuiltStages = null;
        IReadOnlyList<TournamentGroup>? rebuiltGroups = null;
        if (structuralChange)
        {
            (rebuiltStages, rebuiltGroups) = BuildStagesAndGroups(tournament, now, userId);
        }

        await _repository.UpdateTournamentAsync(tournament, rebuiltStages, rebuiltGroups, ct);
        _logger.LogInformation("Torneo actualizado. TournamentId: {TournamentId}, StructuralRebuild: {StructuralRebuild}", tournamentId, structuralChange);

        var detail = await BuildTournamentDetailAsync(tournamentId, complexId, ct);
        return TypedResults.Ok(detail!);
    }

    public async Task<Results<NoContent, NotFound, Conflict<ProblemDetails>>> CancelAsync(
        Guid tournamentId,
        Guid complexId,
        Guid userId,
        CancelTournamentRequest request,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        if (tournament.Status == "cancelled")
        {
            return Conflict("Torneo ya cancelado", "Este torneo ya se encuentra cancelado.");
        }

        if (tournament.Status == "completed")
        {
            return Conflict("Torneo finalizado", "No es posible cancelar un torneo que ya finalizó.");
        }

        await _repository.CancelTournamentAsync(tournamentId, complexId, request.Reason.Trim(), userId, DateTimeOffset.UtcNow, ct);
        _logger.LogInformation("Torneo cancelado y reservas futuras liberadas. TournamentId: {TournamentId}", tournamentId);
        return TypedResults.NoContent();
    }

    public async Task<Results<Ok<IReadOnlyList<TournamentTeamResponse>>, NotFound>> GetTeamsAsync(
        Guid tournamentId,
        Guid complexId,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        var teams = await BuildTeamResponsesAsync(tournament, ct);
        return TypedResults.Ok(teams);
    }

    public async Task<Results<Ok<IReadOnlyList<CatalogTeamSummaryResponse>>, NotFound>> GetReusableTeamsAsync(
        Guid tournamentId,
        Guid complexId,
        string? search,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        var teams = await _repository.SearchCatalogTeamsAsync(complexId, tournament.SportId, search, tournamentId, ct);
        return TypedResults.Ok(teams);
    }

    public async Task<Results<Ok<CatalogTeamDetailResponse>, NotFound>> GetCatalogTeamDetailAsync(
        Guid masterTeamId,
        Guid complexId,
        CancellationToken ct)
    {
        var team = await _repository.GetMasterTeamByIdAsync(masterTeamId, complexId, ct);
        if (team is null)
        {
            return TypedResults.NotFound();
        }

        var roster = await _repository.GetHabitualRosterByMasterTeamIdAsync(masterTeamId, complexId, ct);
        var tournamentsCount = await _repository.GetTournamentsPlayedCountByMasterTeamIdAsync(masterTeamId, ct);

        return TypedResults.Ok(new CatalogTeamDetailResponse(
            team.Id,
            team.SportId,
            team.SportName,
            team.Name,
            team.DefaultCaptainName,
            team.DefaultCaptainPhone,
            team.DefaultCaptainEmail,
            team.Notes,
            team.IsActive,
            roster.Select(r => new CatalogTeamPlayerResponse(
                r.PlayerId,
                r.FullName,
                r.DocumentNumber,
                r.Phone,
                r.DefaultJerseyNumber,
                r.IsCaptain)).ToList(),
            tournamentsCount));
    }

    public async Task<Results<Ok<PlayerLookupResponse>, BadRequest<ProblemDetails>>> LookupPlayerByDniAsync(
        Guid complexId,
        string documentNumber,
        Guid? tournamentId,
        CancellationToken ct)
    {
        var normalized = TournamentConstants.NormalizeDni(documentNumber);
        if (!TournamentConstants.IsValidStrictDni(normalized))
        {
            return BadRequest(
                "DNI inválido",
                "El DNI debe contener exactamente 8 dígitos numéricos (sin letras, puntos ni espacios).");
        }

        var lookup = await _repository.LookupPlayerByDniAsync(complexId, normalized, tournamentId, ct);
        return TypedResults.Ok(lookup);
    }

    public async Task<Results<Created<TournamentTeamResponse>, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> CreateTeamAsync(
        Guid tournamentId,
        Guid complexId,
        Guid userId,
        CreateTournamentTeamRequest request,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        if (tournament.Status is "completed" or "cancelled")
        {
            return BadRequest("Torneo cerrado", "No se pueden inscribir equipos en un torneo finalizado o cancelado.");
        }

        var rosterError = ValidateRosterCountsAndDocuments(tournament, request.Players.Select(p => p.DocumentNumber).ToList());
        if (rosterError is not null)
        {
            return BadRequest("Lista de buena fe inválida", rosterError);
        }

        if (request.GroupId.HasValue)
        {
            var groups = await _repository.GetGroupsAsync(tournamentId, ct);
            if (groups.All(g => g.Id != request.GroupId.Value))
            {
                return BadRequest("Zona inválida", "La zona seleccionada no pertenece a este torneo.");
            }
        }

        var now = DateTimeOffset.UtcNow;
        MasterTeam? newMasterTeam = null;
        Guid masterTeamId;

        if (request.MasterTeamId.HasValue)
        {
            var existingMaster = await _repository.GetMasterTeamByIdAsync(request.MasterTeamId.Value, complexId, ct);
            if (existingMaster is null || !existingMaster.IsActive)
            {
                return BadRequest("Equipo no disponible", "El equipo seleccionado no existe o no se encuentra activo en este complejo.");
            }

            if (existingMaster.SportId != tournament.SportId)
            {
                return BadRequest(
                    "Deporte incompatible",
                    $"El equipo '{existingMaster.Name}' pertenece a {existingMaster.SportName} y no puede inscribirse en un torneo de {tournament.SportName}.");
            }

            masterTeamId = existingMaster.Id;
        }
        else
        {
            masterTeamId = Guid.NewGuid();
            newMasterTeam = new MasterTeam
            {
                Id = masterTeamId,
                ComplexId = complexId,
                SportId = tournament.SportId,
                Name = request.Name.Trim(),
                DefaultCaptainName = request.CaptainName.Trim(),
                DefaultCaptainPhone = request.CaptainPhone.Trim(),
                DefaultCaptainEmail = string.IsNullOrWhiteSpace(request.CaptainEmail) ? null : request.CaptainEmail.Trim(),
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                IsActive = true,
                CreatedAt = now,
                CreatedBy = userId,
                UpdatedAt = now,
                UpdatedBy = userId
            };
        }

        var requestedPlayerIds = request.Players
            .Where(p => p.PlayerId.HasValue)
            .Select(p => p.PlayerId!.Value)
            .Distinct()
            .ToList();
        var masterPlayersMap = (await _repository.GetMasterPlayersByIdsAsync(complexId, requestedPlayerIds, ct))
            .ToDictionary(p => p.Id);

        if (masterPlayersMap.Count != requestedPlayerIds.Count)
        {
            return BadRequest("Jugador inválido", "Uno o más jugadores seleccionados no pertenecen a este complejo.");
        }

        var team = new TournamentTeam
        {
            Id = Guid.NewGuid(),
            TournamentId = tournamentId,
            MasterTeamId = masterTeamId,
            GroupId = request.GroupId,
            Name = request.Name.Trim(),
            CaptainName = request.CaptainName.Trim(),
            CaptainPhone = request.CaptainPhone.Trim(),
            CaptainEmail = string.IsNullOrWhiteSpace(request.CaptainEmail) ? null : request.CaptainEmail.Trim(),
            SeedNumber = request.SeedNumber,
            RegistrationFeeOverride = request.RegistrationFeeOverride,
            Status = "active",
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            CreatedAt = now,
            CreatedBy = userId,
            UpdatedAt = now,
            UpdatedBy = userId
        };

        var players = new List<TournamentPlayer>(request.Players.Count);
        foreach (var p in request.Players)
        {
            var normalizedDoc = TournamentConstants.NormalizeDni(p.DocumentNumber);
            if (p.PlayerId.HasValue && masterPlayersMap.TryGetValue(p.PlayerId.Value, out var mp))
            {
                // Si se reutiliza un jugador existente sin cambiar su DNI, se preserva incluso si es documento legacy.
                if (!string.Equals(normalizedDoc, TournamentConstants.NormalizeDni(mp.DocumentNumber), StringComparison.OrdinalIgnoreCase) &&
                    !TournamentConstants.IsValidStrictDni(normalizedDoc))
                {
                    return BadRequest("DNI inválido", "El DNI debe contener exactamente 8 dígitos numéricos (sin letras, puntos ni espacios).");
                }
            }
            else if (!TournamentConstants.IsValidStrictDni(normalizedDoc))
            {
                return BadRequest("DNI inválido", "El DNI debe contener exactamente 8 dígitos numéricos (sin letras, puntos ni espacios).");
            }

            players.Add(new TournamentPlayer
            {
                Id = Guid.NewGuid(),
                TournamentId = tournamentId,
                TeamId = team.Id,
                PlayerId = p.PlayerId ?? Guid.Empty,
                FullName = p.FullName.Trim(),
                DocumentNumber = normalizedDoc,
                Phone = string.IsNullOrWhiteSpace(p.Phone) ? null : p.Phone.Trim(),
                JerseyNumber = p.JerseyNumber,
                IsCaptain = p.IsCaptain,
                IsActive = true,
                CreatedAt = now,
                CreatedBy = userId,
                UpdatedAt = now,
                UpdatedBy = userId
            });
        }

        try
        {
            await _repository.CreateTeamWithPlayersAsync(complexId, newMasterTeam, team, players, ct);
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            return MapUniqueConstraintConflict(ex);
        }

        _logger.LogInformation("Equipo inscripto en torneo. TournamentId: {TournamentId}, TeamId: {TeamId}, MasterTeamId: {MasterTeamId}, PlayersCount: {PlayersCount}", tournamentId, team.Id, masterTeamId, players.Count);
        var allTeams = await BuildTeamResponsesAsync(tournament, ct);
        var created = allTeams.First(t => t.Id == team.Id);
        return TypedResults.Created($"/api/v1/tournaments/{tournamentId}/teams/{team.Id}", created);
    }

    public async Task<Results<Ok<TournamentTeamResponse>, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> UpdateTeamAsync(
        Guid tournamentId,
        Guid teamId,
        Guid complexId,
        Guid userId,
        UpdateTournamentTeamRequest request,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        var team = await _repository.GetTeamByIdAsync(tournamentId, teamId, ct);
        if (team is null)
        {
            return TypedResults.NotFound();
        }

        if (team.Status == "replaced")
        {
            return BadRequest("Equipo reemplazado", "No se puede editar un equipo que ya fue reemplazado.");
        }

        var activeDocs = request.Players.Where(p => p.IsActive).Select(p => p.DocumentNumber).ToList();
        var rosterError = ValidateRosterCountsAndDocuments(tournament, activeDocs);
        if (rosterError is not null)
        {
            return BadRequest("Lista de buena fe inválida", rosterError);
        }

        var existingPlayers = (await _repository.GetPlayersAsync(tournamentId, ct))
            .Where(p => p.TeamId == teamId)
            .ToList();
        var existingById = existingPlayers.ToDictionary(p => p.Id);

        var now = DateTimeOffset.UtcNow;
        team.Name = request.Name.Trim();
        team.CaptainName = request.CaptainName.Trim();
        team.CaptainPhone = request.CaptainPhone.Trim();
        team.CaptainEmail = string.IsNullOrWhiteSpace(request.CaptainEmail) ? null : request.CaptainEmail.Trim();
        team.GroupId = request.GroupId;
        team.SeedNumber = request.SeedNumber;
        team.RegistrationFeeOverride = request.RegistrationFeeOverride;
        team.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        team.UpdatedAt = now;
        team.UpdatedBy = userId;

        var toInsert = new List<TournamentPlayer>();
        var toUpdate = new List<TournamentPlayer>();
        var keptIds = new HashSet<Guid>();

        var requestedMasterPlayerIds = request.Players
            .Where(p => p.PlayerId.HasValue)
            .Select(p => p.PlayerId!.Value)
            .Distinct()
            .ToList();
        var masterPlayersMap = (await _repository.GetMasterPlayersByIdsAsync(complexId, requestedMasterPlayerIds, ct))
            .ToDictionary(p => p.Id);

        if (masterPlayersMap.Count != requestedMasterPlayerIds.Count)
        {
            return BadRequest("Jugador inválido", "Uno o más jugadores seleccionados no pertenecen a este complejo.");
        }

        foreach (var input in request.Players)
        {
            var normalizedDoc = TournamentConstants.NormalizeDni(input.DocumentNumber);
            if (input.Id.HasValue && existingById.TryGetValue(input.Id.Value, out var existing))
            {
                var docChanged = !string.Equals(
                    normalizedDoc,
                    TournamentConstants.NormalizeDni(existing.DocumentNumber),
                    StringComparison.OrdinalIgnoreCase);

                if (docChanged && !TournamentConstants.IsValidStrictDni(normalizedDoc))
                {
                    return BadRequest("DNI inválido", "Al modificar el DNI, debe contener exactamente 8 dígitos numéricos (sin letras, puntos ni espacios).");
                }

                keptIds.Add(existing.Id);
                existing.FullName = input.FullName.Trim();
                existing.DocumentNumber = normalizedDoc;
                existing.PlayerId = docChanged ? (input.PlayerId ?? Guid.Empty) : existing.PlayerId;
                existing.Phone = string.IsNullOrWhiteSpace(input.Phone) ? null : input.Phone.Trim();
                existing.JerseyNumber = input.JerseyNumber;
                existing.IsCaptain = input.IsCaptain;
                existing.IsActive = input.IsActive;
                existing.UpdatedAt = now;
                existing.UpdatedBy = userId;
                toUpdate.Add(existing);
            }
            else
            {
                if (!input.PlayerId.HasValue && !TournamentConstants.IsValidStrictDni(normalizedDoc))
                {
                    return BadRequest("DNI inválido", "El DNI debe contener exactamente 8 dígitos numéricos (sin letras, puntos ni espacios).");
                }

                toInsert.Add(new TournamentPlayer
                {
                    Id = Guid.NewGuid(),
                    TournamentId = tournamentId,
                    TeamId = teamId,
                    PlayerId = input.PlayerId ?? Guid.Empty,
                    FullName = input.FullName.Trim(),
                    DocumentNumber = normalizedDoc,
                    Phone = string.IsNullOrWhiteSpace(input.Phone) ? null : input.Phone.Trim(),
                    JerseyNumber = input.JerseyNumber,
                    IsCaptain = input.IsCaptain,
                    IsActive = input.IsActive,
                    CreatedAt = now,
                    CreatedBy = userId,
                    UpdatedAt = now,
                    UpdatedBy = userId
                });
            }
        }

        var toSoftDelete = existingPlayers.Where(p => !keptIds.Contains(p.Id)).Select(p => p.Id).ToList();

        try
        {
            await _repository.UpdateTeamWithPlayersAsync(complexId, team, toInsert, toUpdate, toSoftDelete, userId, now, ct);
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            return MapUniqueConstraintConflict(ex);
        }

        var allTeams = await BuildTeamResponsesAsync(tournament, ct);
        return TypedResults.Ok(allTeams.First(t => t.Id == teamId));
    }

    public async Task<Results<Ok<TournamentTeamResponse>, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> ReplaceTeamAsync(
        Guid tournamentId,
        Guid teamId,
        Guid complexId,
        Guid userId,
        ReplaceTournamentTeamRequest request,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        var oldTeam = await _repository.GetTeamByIdAsync(tournamentId, teamId, ct);
        if (oldTeam is null)
        {
            return TypedResults.NotFound();
        }

        if (oldTeam.Status != "active")
        {
            return BadRequest("Operación inválida", "Solo se puede reemplazar un equipo activo.");
        }

        var rosterError = ValidateRosterCountsAndDocuments(tournament, request.Players.Select(p => p.DocumentNumber).ToList());
        if (rosterError is not null)
        {
            return BadRequest("Lista de buena fe inválida", rosterError);
        }

        var now = DateTimeOffset.UtcNow;
        MasterTeam? newMasterTeam = null;
        Guid masterTeamId;

        if (request.MasterTeamId.HasValue)
        {
            var existingMaster = await _repository.GetMasterTeamByIdAsync(request.MasterTeamId.Value, complexId, ct);
            if (existingMaster is null || !existingMaster.IsActive)
            {
                return BadRequest("Equipo no disponible", "El equipo seleccionado no existe o no se encuentra activo en este complejo.");
            }

            if (existingMaster.SportId != tournament.SportId)
            {
                return BadRequest(
                    "Deporte incompatible",
                    $"El equipo '{existingMaster.Name}' pertenece a {existingMaster.SportName} y no puede inscribirse en un torneo de {tournament.SportName}.");
            }

            masterTeamId = existingMaster.Id;
        }
        else
        {
            masterTeamId = Guid.NewGuid();
            newMasterTeam = new MasterTeam
            {
                Id = masterTeamId,
                ComplexId = complexId,
                SportId = tournament.SportId,
                Name = request.Name.Trim(),
                DefaultCaptainName = request.CaptainName.Trim(),
                DefaultCaptainPhone = request.CaptainPhone.Trim(),
                DefaultCaptainEmail = string.IsNullOrWhiteSpace(request.CaptainEmail) ? null : request.CaptainEmail.Trim(),
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                IsActive = true,
                CreatedAt = now,
                CreatedBy = userId,
                UpdatedAt = now,
                UpdatedBy = userId
            };
        }

        var replacePlayerIds = request.Players
            .Where(p => p.PlayerId.HasValue)
            .Select(p => p.PlayerId!.Value)
            .Distinct()
            .ToList();
        var replaceMasterPlayersMap = (await _repository.GetMasterPlayersByIdsAsync(complexId, replacePlayerIds, ct))
            .ToDictionary(p => p.Id);

        if (replaceMasterPlayersMap.Count != replacePlayerIds.Count)
        {
            return BadRequest("Jugador inválido", "Uno o más jugadores seleccionados no pertenecen a este complejo.");
        }

        var newTeam = new TournamentTeam
        {
            Id = Guid.NewGuid(),
            TournamentId = tournamentId,
            MasterTeamId = masterTeamId,
            GroupId = oldTeam.GroupId,
            Name = request.Name.Trim(),
            CaptainName = request.CaptainName.Trim(),
            CaptainPhone = request.CaptainPhone.Trim(),
            CaptainEmail = string.IsNullOrWhiteSpace(request.CaptainEmail) ? null : request.CaptainEmail.Trim(),
            SeedNumber = oldTeam.SeedNumber,
            RegistrationFeeOverride = request.RegistrationFeeOverride,
            Status = "active",
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? $"Reemplaza a {oldTeam.Name}" : request.Notes.Trim(),
            CreatedAt = now,
            CreatedBy = userId,
            UpdatedAt = now,
            UpdatedBy = userId
        };

        var newPlayers = new List<TournamentPlayer>(request.Players.Count);
        foreach (var p in request.Players)
        {
            var normalizedDoc = TournamentConstants.NormalizeDni(p.DocumentNumber);
            if (!p.PlayerId.HasValue && !TournamentConstants.IsValidStrictDni(normalizedDoc))
            {
                return BadRequest("DNI inválido", "El DNI debe contener exactamente 8 dígitos numéricos (sin letras, puntos ni espacios).");
            }

            newPlayers.Add(new TournamentPlayer
            {
                Id = Guid.NewGuid(),
                TournamentId = tournamentId,
                TeamId = newTeam.Id,
                PlayerId = p.PlayerId ?? Guid.Empty,
                FullName = p.FullName.Trim(),
                DocumentNumber = normalizedDoc,
                Phone = string.IsNullOrWhiteSpace(p.Phone) ? null : p.Phone.Trim(),
                JerseyNumber = p.JerseyNumber,
                IsCaptain = p.IsCaptain,
                IsActive = true,
                CreatedAt = now,
                CreatedBy = userId,
                UpdatedAt = now,
                UpdatedBy = userId
            });
        }

        try
        {
            await _repository.ReplaceTeamAsync(complexId, oldTeam.Id, newMasterTeam, newTeam, newPlayers, userId, now, ct);
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            return MapUniqueConstraintConflict(ex);
        }

        _logger.LogInformation(
            "Equipo reemplazado heredando puntos y reservas futuras. TournamentId: {TournamentId}, OldTeamId: {OldTeamId}, NewTeamId: {NewTeamId}",
            tournamentId,
            oldTeam.Id,
            newTeam.Id);

        var allTeams = await BuildTeamResponsesAsync(tournament, ct);
        return TypedResults.Ok(allTeams.First(t => t.Id == newTeam.Id));
    }

    public async Task<Results<NoContent, NotFound, BadRequest<ProblemDetails>>> WithdrawTeamAsync(
        Guid tournamentId,
        Guid teamId,
        Guid complexId,
        Guid userId,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        var team = await _repository.GetTeamByIdAsync(tournamentId, teamId, ct);
        if (team is null)
        {
            return TypedResults.NotFound();
        }

        if (team.Status != "active")
        {
            return BadRequest("Operación inválida", "El equipo no se encuentra activo.");
        }

        await _repository.WithdrawTeamAsync(tournamentId, teamId, userId, DateTimeOffset.UtcNow, ct);
        _logger.LogInformation("Equipo dado de baja y reservas futuras canceladas. TournamentId: {TournamentId}, TeamId: {TeamId}", tournamentId, teamId);
        return TypedResults.NoContent();
    }

    public async Task<Results<Ok<TournamentFixtureResponse>, NotFound>> GetFixtureAsync(
        Guid tournamentId,
        Guid complexId,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        var fixture = await BuildFixtureResponseAsync(tournament, ct);
        return TypedResults.Ok(fixture);
    }

    public async Task<Results<Ok<TournamentFixtureResponse>, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> GenerateFixtureAsync(
        Guid tournamentId,
        Guid complexId,
        Guid userId,
        GenerateFixtureRequest request,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        if (tournament.Status is "completed" or "cancelled")
        {
            return BadRequest("Torneo cerrado", "No se puede generar un fixture en un torneo finalizado o cancelado.");
        }

        var stages = await _repository.GetStagesAsync(tournamentId, ct);
        var groups = await _repository.GetGroupsAsync(tournamentId, ct);
        var teams = (await _repository.GetTeamsAsync(tournamentId, ct)).Where(t => t.Status == "active").ToList();
        var existingMatches = await _repository.GetMatchesAsync(tournamentId, ct);

        if (teams.Count < 2)
        {
            return BadRequest("Equipos insuficientes", "Debe inscribir al menos 2 equipos activos para generar el fixture.");
        }

        if (existingMatches.Any(m => !m.IsBye && m.Status is "completed" or "walkover"))
        {
            return Conflict("Fixture bloqueado", "Ya existen partidos finalizados. No es posible regenerar el fixture completo.");
        }

        if (existingMatches.Count > 0 && !request.ReplaceExistingUnplayed)
        {
            return Conflict("Fixture existente", "El torneo ya posee cruces creados. Confirme el reemplazo para regenerar el fixture.");
        }

        var players = await _repository.GetPlayersAsync(tournamentId, ct);
        var activePlayerCountByTeam = players
            .Where(p => p.IsActive)
            .GroupBy(p => p.TeamId)
            .ToDictionary(g => g.Key, g => g.Count());

        var underMinTeams = teams
            .Where(t => activePlayerCountByTeam.GetValueOrDefault(t.Id, 0) < tournament.MinPlayersPerTeam)
            .Select(t => t.Name)
            .ToList();

        if (underMinTeams.Count > 0)
        {
            return BadRequest(
                "Listas de buena fe incompletas",
                $"Los siguientes equipos no alcanzan el mínimo de {tournament.MinPlayersPerTeam} jugadores: {string.Join(", ", underMinTeams)}.");
        }

        var firstStage = stages.OrderBy(s => s.StageOrder).First();
        var groupAssignments = new Dictionary<Guid, Guid?>();
        var newMatches = new List<TournamentMatch>();
        var now = DateTimeOffset.UtcNow;
        var rng = Random.Shared;

        if (firstStage.StageType == "groups")
        {
            if (groups.Count < 2)
            {
                return BadRequest("Zonas insuficientes", "El torneo no tiene zonas configuradas.");
            }

            if (teams.Count < groups.Count * 2)
            {
                return BadRequest(
                    "Equipos insuficientes para zonas",
                    $"Para {groups.Count} zonas se requieren al menos {groups.Count * 2} equipos activos (2 por zona).");
            }

            if (request.ManualGroupAssignments is { Count: > 0 } && !request.AssignGroupsRandomly)
            {
                var validGroupIds = groups.Select(g => g.Id).ToHashSet();
                foreach (var assignment in request.ManualGroupAssignments)
                {
                    if (!validGroupIds.Contains(assignment.GroupId))
                    {
                        return BadRequest("Zona inválida", "Una de las asignaciones manuales apunta a una zona inexistente.");
                    }
                    groupAssignments[assignment.TeamId] = assignment.GroupId;
                }
            }
            else if (!request.AssignGroupsRandomly && teams.All(t => t.GroupId.HasValue))
            {
                foreach (var t in teams)
                {
                    groupAssignments[t.Id] = t.GroupId;
                }
            }
            else
            {
                groupAssignments = FixtureGeneratorEngine.DistributeTeamsIntoGroups(
                    teams.Select(t => t.Id).ToList(),
                    groups.OrderBy(g => g.GroupOrder).Select(g => g.Id).ToList(),
                    rng);
            }

            if (request.Mode == "random")
            {
                foreach (var group in groups.OrderBy(g => g.GroupOrder))
                {
                    var groupTeams = groupAssignments
                        .Where(kvp => kvp.Value == group.Id)
                        .Select(kvp => kvp.Key)
                        .ToList();

                    if (groupTeams.Count < 2)
                    {
                        return BadRequest("Zona incompleta", $"La zona {group.Name} debe contener al menos 2 equipos.");
                    }

                    newMatches.AddRange(FixtureGeneratorEngine.GenerateRoundRobin(
                        tournamentId,
                        firstStage.Id,
                        group.Id,
                        groupTeams,
                        firstStage.IsHomeAndAway,
                        now,
                        userId,
                        rng));
                }
            }
        }
        else if (firstStage.StageType == "league")
        {
            if (request.Mode == "random")
            {
                newMatches.AddRange(FixtureGeneratorEngine.GenerateRoundRobin(
                    tournamentId,
                    firstStage.Id,
                    null,
                    teams.Select(t => t.Id).ToList(),
                    firstStage.IsHomeAndAway,
                    now,
                    userId,
                    rng));
            }
        }
        else if (firstStage.StageType == "knockout")
        {
            if (request.Mode == "random")
            {
                var hasExplicitSeeds = teams.All(t => t.SeedNumber.HasValue);
                var orderedForBracket = hasExplicitSeeds
                    ? teams.OrderBy(t => t.SeedNumber!.Value).ToList()
                    : teams.OrderBy(_ => rng.Next()).ToList();

                var seeded = orderedForBracket
                    .Select((t, idx) => new SeededTeamEntry(idx + 1, t.Id, t.Name))
                    .ToList();

                newMatches.AddRange(FixtureGeneratorEngine.GenerateKnockoutBracket(
                    tournamentId,
                    firstStage.Id,
                    seeded,
                    firstStage.IsHomeAndAway,
                    tournament.HasThirdPlaceMatch,
                    now,
                    userId));
            }
        }

        await _repository.SaveGeneratedFixtureAsync(
            tournamentId,
            "in_progress",
            groupAssignments,
            stages.Select(s => s.Id).ToList(),
            newMatches,
            firstStage.Id,
            userId,
            now,
            ct);

        _logger.LogInformation(
            "Fixture generado. TournamentId: {TournamentId}, Mode: {Mode}, MatchesCreated: {MatchesCreated}",
            tournamentId,
            request.Mode,
            newMatches.Count);

        var fixture = await BuildFixtureResponseAsync(tournament, ct);
        return TypedResults.Ok(fixture);
    }

    public async Task<Results<Ok<ManualMatchWriteResponse>, NotFound, BadRequest<ProblemDetails>>> UpsertManualMatchAsync(
        Guid tournamentId,
        Guid complexId,
        Guid userId,
        UpsertManualMatchRequest request,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        if (tournament.Status is "completed" or "cancelled")
        {
            return BadRequest("Torneo cerrado", "No se pueden editar cruces en un torneo finalizado o cancelado.");
        }

        var stages = await _repository.GetStagesAsync(tournamentId, ct);
        var stage = stages.FirstOrDefault(s => s.Id == request.StageId);
        if (stage is null)
        {
            return BadRequest("Fase inválida", "La fase seleccionada no pertenece a este torneo.");
        }

        var teams = await _repository.GetTeamsAsync(tournamentId, ct);
        var activeIds = teams.Where(t => t.Status == "active").Select(t => t.Id).ToHashSet();
        if (!activeIds.Contains(request.HomeTeamId) || !activeIds.Contains(request.AwayTeamId))
        {
            return BadRequest("Equipos inválidos", "Ambos equipos deben estar activos dentro del torneo.");
        }

        var allMatches = await _repository.GetMatchesAsync(tournamentId, ct);
        var stageMatches = allMatches.Where(m => m.StageId == stage.Id).ToList();
        var warnings = FixtureGeneratorEngine.BuildManualMatchWarnings(stageMatches, request);
        var now = DateTimeOffset.UtcNow;

        TournamentMatch match;
        bool isInsert;

        if (request.MatchId.HasValue)
        {
            var existing = stageMatches.FirstOrDefault(m => m.Id == request.MatchId.Value);
            if (existing is null)
            {
                return TypedResults.NotFound();
            }

            if (existing.Status is "completed" or "walkover")
            {
                return BadRequest("Partido finalizado", "No se pueden cambiar los equipos de un partido ya finalizado.");
            }

            match = existing;
            match.GroupId = request.GroupId;
            match.RoundNumber = request.RoundNumber;
            match.RoundLabel = string.IsNullOrWhiteSpace(request.RoundLabel) ? $"Fecha {request.RoundNumber}" : request.RoundLabel.Trim();
            match.LegNumber = request.LegNumber;
            match.HomeTeamId = request.HomeTeamId;
            match.AwayTeamId = request.AwayTeamId;
            match.UpdatedAt = now;
            match.UpdatedBy = userId;
            isInsert = false;
        }
        else
        {
            var nextOrder = stageMatches
                .Where(m => m.RoundNumber == request.RoundNumber)
                .Select(m => m.MatchOrder)
                .DefaultIfEmpty(0)
                .Max() + 1;

            match = new TournamentMatch
            {
                Id = Guid.NewGuid(),
                TournamentId = tournamentId,
                StageId = stage.Id,
                GroupId = request.GroupId,
                RoundNumber = request.RoundNumber,
                RoundLabel = string.IsNullOrWhiteSpace(request.RoundLabel) ? $"Fecha {request.RoundNumber}" : request.RoundLabel.Trim(),
                MatchOrder = nextOrder,
                LegNumber = request.LegNumber,
                TieKey = stage.StageType == "knockout" ? $"R{request.RoundNumber}-M{nextOrder}" : null,
                HomeTeamId = request.HomeTeamId,
                AwayTeamId = request.AwayTeamId,
                IsBye = false,
                Status = "unscheduled",
                CreatedAt = now,
                CreatedBy = userId,
                UpdatedAt = now,
                UpdatedBy = userId
            };
            isInsert = true;
        }

        await _repository.UpsertManualMatchAsync(match, isInsert, tournamentId, stage.Id, userId, now, ct);

        var refreshed = await BuildSingleMatchResponseAsync(tournament, match.Id, ct);
        return TypedResults.Ok(new ManualMatchWriteResponse(refreshed!, warnings));
    }

    public async Task<Results<NoContent, NotFound, BadRequest<ProblemDetails>>> DeleteManualMatchAsync(
        Guid tournamentId,
        Guid matchId,
        Guid complexId,
        Guid userId,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        var match = await _repository.GetMatchByIdAsync(tournamentId, matchId, ct);
        if (match is null)
        {
            return TypedResults.NotFound();
        }

        if (match.Status is "completed" or "walkover")
        {
            return BadRequest("Partido finalizado", "No se puede eliminar un partido que ya tiene resultado registrado.");
        }

        await _repository.DeleteManualMatchAsync(tournamentId, matchId, userId, DateTimeOffset.UtcNow, ct);
        return TypedResults.NoContent();
    }

    public async Task<Results<Ok<IReadOnlyList<PlayoffPreviewSeedResponse>>, NotFound, BadRequest<ProblemDetails>>> PreviewPlayoffSeedsAsync(
        Guid tournamentId,
        Guid stageId,
        Guid complexId,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        var stages = await _repository.GetStagesAsync(tournamentId, ct);
        var playoffStage = stages.FirstOrDefault(s => s.Id == stageId && s.StageType == "knockout");
        if (playoffStage is null)
        {
            return BadRequest("Fase inválida", "La fase indicada no corresponde a Playoffs.");
        }

        var standings = await BuildStandingsResponseAsync(tournament, ct);
        var seeds = StandingsCalculator.SelectPlayoffQualifiers(tournament, standings.Tables);
        return TypedResults.Ok(seeds);
    }

    public async Task<Results<Ok<TournamentFixtureResponse>, NotFound, BadRequest<ProblemDetails>>> GeneratePlayoffsAsync(
        Guid tournamentId,
        Guid stageId,
        Guid complexId,
        Guid userId,
        GeneratePlayoffsRequest request,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        var stages = await _repository.GetStagesAsync(tournamentId, ct);
        var playoffStage = stages.FirstOrDefault(s => s.Id == stageId && s.StageType == "knockout");
        var regularStage = stages.FirstOrDefault(s => s.StageType is "league" or "groups");
        if (playoffStage is null || regularStage is null)
        {
            return BadRequest("Formato incompatible", "Este torneo no posee transición desde fase regular hacia Playoffs.");
        }

        var matches = await _repository.GetMatchesAsync(tournamentId, ct);
        var playoffCompleted = matches.Any(m => m.StageId == playoffStage.Id && !m.IsBye && m.Status is "completed" or "walkover");
        if (playoffCompleted)
        {
            return BadRequest("Playoffs iniciados", "Ya hay resultados cargados en las llaves de Playoffs.");
        }

        var regularPending = matches.Any(m => m.StageId == regularStage.Id && !m.IsBye && m.Status is "unscheduled" or "scheduled");
        if (regularPending)
        {
            return BadRequest("Fase regular incompleta", "Debe completar o cerrar todos los partidos de la fase regular antes de publicar los Playoffs.");
        }

        var teams = await _repository.GetTeamsAsync(tournamentId, ct);
        var teamLookup = teams.ToDictionary(t => t.Id);
        List<SeededTeamEntry> seededEntries;

        if (request.CustomSeeds is { Count: >= 2 })
        {
            seededEntries = new List<SeededTeamEntry>();
            foreach (var cs in request.CustomSeeds.OrderBy(x => x.Seed))
            {
                if (!teamLookup.TryGetValue(cs.TeamId, out var team) || team.Status != "active")
                {
                    return BadRequest("Equipo inválido", "Todos los clasificados deben ser equipos activos del torneo.");
                }
                seededEntries.Add(new SeededTeamEntry(cs.Seed, team.Id, team.Name));
            }
        }
        else
        {
            var standings = await BuildStandingsResponseAsync(tournament, ct);
            var preview = StandingsCalculator.SelectPlayoffQualifiers(tournament, standings.Tables);
            if (preview.Count < 2)
            {
                return BadRequest("Clasificados insuficientes", "No hay al menos 2 equipos activos clasificados para armar las llaves.");
            }
            seededEntries = preview
                .Select(p => new SeededTeamEntry(p.Seed, p.TeamId, p.SourceLabel))
                .ToList();
        }

        var now = DateTimeOffset.UtcNow;
        var bracketMatches = FixtureGeneratorEngine.GenerateKnockoutBracket(
            tournamentId,
            playoffStage.Id,
            seededEntries,
            playoffStage.IsHomeAndAway,
            tournament.HasThirdPlaceMatch,
            now,
            userId);

        await _repository.SavePlayoffBracketAsync(tournamentId, regularStage.Id, playoffStage.Id, bracketMatches, userId, now, ct);

        _logger.LogInformation("Llaves de Playoffs publicadas. TournamentId: {TournamentId}, QualifiersCount: {QualifiersCount}", tournamentId, seededEntries.Count);
        var fixture = await BuildFixtureResponseAsync(tournament, ct);
        return TypedResults.Ok(fixture);
    }

    public async Task<Results<Ok<IReadOnlyList<CompatibleCourtResponse>>, NotFound>> GetCompatibleCourtsAsync(
        Guid tournamentId,
        Guid complexId,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        var courts = await _repository.GetCompatibleCourtsAsync(complexId, tournament.SportId, ct);
        var windows = await _repository.GetCourtOperatingWindowsAsync(courts.Select(c => c.CourtId).ToList(), tournament.SportId, ct);
        var windowsByCourt = windows.GroupBy(w => w.CourtId).ToDictionary(g => g.Key, g => g.ToList());

        var result = courts.Select(c => new CompatibleCourtResponse(
            c.CourtId,
            c.CourtName,
            c.SurfaceType,
            c.IsCovered,
            c.DefaultDurationMinutes,
            c.BasePrice,
            windowsByCourt.TryGetValue(c.CourtId, out var list)
                ? list.Select(w => new CompatibleCourtOperatingWindowResponse(
                    w.DayOfWeek,
                    w.StartTime.ToString("HH:mm", CultureInfo.InvariantCulture),
                    w.EndTime == TimeOnly.MinValue && w.StartTime > TimeOnly.MinValue
                        ? "24:00"
                        : w.EndTime.ToString("HH:mm", CultureInfo.InvariantCulture)
                )).ToList()
                : Array.Empty<CompatibleCourtOperatingWindowResponse>()
        )).ToList();

        return TypedResults.Ok<IReadOnlyList<CompatibleCourtResponse>>(result);
    }

    public async Task<Results<Ok<TournamentMatchResponse>, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> ScheduleMatchAsync(
        Guid tournamentId,
        Guid matchId,
        Guid complexId,
        Guid userId,
        ScheduleTournamentMatchRequest request,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        if (tournament.Status is "completed" or "cancelled")
        {
            return BadRequest("Torneo cerrado", "No se pueden programar partidos en un torneo finalizado o cancelado.");
        }

        var match = await _repository.GetMatchByIdAsync(tournamentId, matchId, ct);
        if (match is null)
        {
            return TypedResults.NotFound();
        }

        if (match.IsBye || match.Status is "completed" or "walkover" or "cancelled")
        {
            return BadRequest("Partido no programable", "Solo se pueden asignar canchas a partidos pendientes o reprogramar partidos programados.");
        }

        if (!ComplexTimeHelper.IsQuarterHourAligned(request.StartTimeUtc))
        {
            return BadRequest("Horario inválido", "El horario de inicio debe estar alineado a intervalos de 15 minutos.");
        }

        var effectiveDuration = request.DurationMinutesOverride ?? match.DurationMinutes ?? tournament.MatchDurationMinutes;
        var endTimeUtc = request.StartTimeUtc.AddMinutes(effectiveDuration);
        var effectiveFeePerTeam = request.MatchFeePerTeamOverride ?? match.MatchFeePerTeamOverride ?? tournament.MatchFeePerTeam;
        var bookingTotalPrice = effectiveFeePerTeam * 2m;

        var teams = await _repository.GetTeamsAsync(tournamentId, ct);
        var homeTeam = match.HomeTeamId.HasValue ? teams.FirstOrDefault(t => t.Id == match.HomeTeamId.Value) : null;
        var awayTeam = match.AwayTeamId.HasValue ? teams.FirstOrDefault(t => t.Id == match.AwayTeamId.Value) : null;

        var payments = await _repository.GetPaymentsByTournamentAsync(tournamentId, ct);
        var alreadyPaid = payments
            .Where(p => p.MatchId == matchId && p.ChargeConcept == "match_fee")
            .Sum(p => p.Amount);

        var customerName = BuildBookingMatchLabel(match, homeTeam?.Name, awayTeam?.Name);
        var customerPhone = homeTeam?.CaptainPhone ?? awayTeam?.CaptainPhone ?? "0000000000";
        var notes = $"Torneo: {tournament.Name} · {match.RoundLabel ?? $"Fecha {match.RoundNumber}"}";

        try
        {
            var writeResult = await _repository.ScheduleMatchAsync(
                complexId,
                tournamentId,
                matchId,
                tournament.SportId,
                match.BookingId,
                request.CourtId,
                request.StartTimeUtc.ToUniversalTime(),
                endTimeUtc.ToUniversalTime(),
                request.DurationMinutesOverride,
                request.MatchFeePerTeamOverride,
                bookingTotalPrice,
                alreadyPaid,
                customerName,
                customerPhone,
                notes,
                userId,
                DateTimeOffset.UtcNow,
                ct);

            if (writeResult.Status != MatchScheduleWriteStatus.Success)
            {
                if (writeResult.Status is MatchScheduleWriteStatus.RecurringRuleConflict or MatchScheduleWriteStatus.OverlapConflict)
                {
                    return Conflict("Conflicto de horario", writeResult.ErrorMessage!);
                }
                return BadRequest("No se pudo asignar la cancha", writeResult.ErrorMessage!);
            }
        }
        catch (PostgresException ex) when (ex.SqlState == "23P01")
        {
            _logger.LogWarning("Colisión GiST al programar partido {MatchId} en cancha {CourtId}", matchId, request.CourtId);
            return Conflict(
                "Horario ocupado",
                "La cancha seleccionada ya tiene un turno, bloqueo operativo u otro partido de torneo en ese rango horario.");
        }

        _logger.LogInformation("Partido programado en agenda. TournamentId: {TournamentId}, MatchId: {MatchId}, CourtId: {CourtId}", tournamentId, matchId, request.CourtId);
        var response = await BuildSingleMatchResponseAsync(tournament, matchId, ct);
        return TypedResults.Ok(response!);
    }

    public async Task<Results<Ok<BatchScheduleResponse>, NotFound, BadRequest<ProblemDetails>>> BatchScheduleRoundAsync(
        Guid tournamentId,
        Guid stageId,
        int roundNumber,
        Guid complexId,
        Guid userId,
        BatchScheduleRoundRequest request,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        if (tournament.Status is "completed" or "cancelled")
        {
            return BadRequest("Torneo cerrado", "No se pueden programar partidos en un torneo finalizado o cancelado.");
        }

        if (!TryParseLocalTimeSpan(request.WindowStartLocal, allowMidnightEnd: false, out var windowStart) ||
            !TryParseLocalTimeSpan(request.WindowEndLocal, allowMidnightEnd: true, out var windowEnd) ||
            windowEnd <= windowStart)
        {
            return BadRequest("Franja horaria inválida", "La hora de fin debe ser posterior a la hora de inicio (formato HH:mm).");
        }

        var compatibleCourts = await _repository.GetCompatibleCourtsAsync(complexId, tournament.SportId, ct);
        var courtMap = compatibleCourts.ToDictionary(c => c.CourtId);
        var selectedCourtIds = request.CourtIds.Distinct().ToList();
        if (selectedCourtIds.Any(id => !courtMap.ContainsKey(id)))
        {
            return BadRequest("Cancha incompatible", "Una o más canchas seleccionadas no admiten el deporte de este torneo o están inactivas.");
        }

        var allMatches = await _repository.GetMatchesAsync(tournamentId, ct);
        var pendingMatches = allMatches
            .Where(m => m.StageId == stageId && m.RoundNumber == roundNumber && !m.IsBye && m.Status == "unscheduled")
            .OrderBy(m => m.MatchOrder)
            .ToList();

        if (pendingMatches.Count == 0)
        {
            return BadRequest("Sin partidos pendientes", "No hay partidos sin programar en la fecha/jornada seleccionada.");
        }

        var teams = await _repository.GetTeamsAsync(tournamentId, ct);
        var teamLookup = teams.ToDictionary(t => t.Id);
        var payments = await _repository.GetPaymentsByTournamentAsync(tournamentId, ct);

        var windows = await _repository.GetCourtOperatingWindowsAsync(selectedCourtIds, tournament.SportId, ct);
        var windowsByCourt = windows.GroupBy(w => w.CourtId).ToDictionary(g => g.Key, g => (IReadOnlyList<CourtOperatingWindowRow>)g.ToList());

        var recurring = await _repository.GetActiveRecurringRulesForCourtsAsync(complexId, selectedCourtIds, ct);
        var recurringByCourt = recurring.GroupBy(r => r.CourtId).ToDictionary(g => g.Key, g => (IReadOnlyList<ActiveRecurringRuleRow>)g.ToList());

        var rangeStartUtc = ComplexTimeHelper.CombineComplexLocalToUtc(request.Date, windowStart);
        var rangeEndUtc = ComplexTimeHelper.CombineComplexLocalToUtc(request.Date, windowEnd);
        var occupied = (await _repository.GetOccupiedSlotsAsync(complexId, selectedCourtIds, rangeStartUtc, rangeEndUtc, ct)).ToList();

        var scheduled = new List<BatchScheduledMatchItem>();
        var unscheduled = new List<BatchUnscheduledMatchItem>();
        var now = DateTimeOffset.UtcNow;

        foreach (var match in pendingMatches)
        {
            var duration = match.DurationMinutes ?? tournament.MatchDurationMinutes;
            var durationSpan = TimeSpan.FromMinutes(duration);
            var homeTeam = match.HomeTeamId.HasValue && teamLookup.TryGetValue(match.HomeTeamId.Value, out var ht) ? ht : null;
            var awayTeam = match.AwayTeamId.HasValue && teamLookup.TryGetValue(match.AwayTeamId.Value, out var at) ? at : null;
            var matchLabel = BuildBookingMatchLabel(match, homeTeam?.Name, awayTeam?.Name);
            var assigned = false;

            // Recorrer primero por horario y luego por cancha para aprovechar canchas en paralelo.
            for (var cursor = windowStart; cursor + durationSpan <= windowEnd && !assigned; cursor += TimeSpan.FromMinutes(15))
            {
                var candStartUtc = ComplexTimeHelper.CombineComplexLocalToUtc(request.Date, cursor);
                var candEndUtc = candStartUtc.AddMinutes(duration);

                foreach (var courtId in selectedCourtIds)
                {
                    var hasLocalConflict = occupied.Any(o =>
                        o.CourtId == courtId && o.StartTimeUtc < candEndUtc && o.EndTimeUtc > candStartUtc);
                    if (hasLocalConflict)
                    {
                        continue;
                    }

                    var courtWindows = windowsByCourt.GetValueOrDefault(courtId, Array.Empty<CourtOperatingWindowRow>());
                    var courtRecurring = recurringByCourt.GetValueOrDefault(courtId, Array.Empty<ActiveRecurringRuleRow>());
                    if (TournamentRepository.ValidateSlotAgainstRules(candStartUtc, candEndUtc, courtWindows, courtRecurring) is not null)
                    {
                        continue;
                    }

                    var effectiveFee = match.MatchFeePerTeamOverride ?? tournament.MatchFeePerTeam;
                    var paidAmount = payments
                        .Where(p => p.MatchId == match.Id && p.ChargeConcept == "match_fee")
                        .Sum(p => p.Amount);

                    try
                    {
                        var writeResult = await _repository.ScheduleMatchAsync(
                            complexId,
                            tournamentId,
                            match.Id,
                            tournament.SportId,
                            null,
                            courtId,
                            candStartUtc,
                            candEndUtc,
                            match.DurationMinutes,
                            match.MatchFeePerTeamOverride,
                            effectiveFee * 2m,
                            paidAmount,
                            matchLabel,
                            homeTeam?.CaptainPhone ?? awayTeam?.CaptainPhone ?? "0000000000",
                            $"Torneo: {tournament.Name} · {match.RoundLabel ?? $"Fecha {match.RoundNumber}"}",
                            userId,
                            now,
                            ct);

                        if (writeResult.Status == MatchScheduleWriteStatus.Success && writeResult.BookingId.HasValue)
                        {
                            occupied.Add(new OccupiedBookingSlotRow(writeResult.BookingId.Value, courtId, candStartUtc, candEndUtc, match.Id));
                            scheduled.Add(new BatchScheduledMatchItem(
                                match.Id,
                                writeResult.BookingId.Value,
                                courtId,
                                courtMap[courtId].CourtName,
                                matchLabel,
                                candStartUtc,
                                candEndUtc));
                            assigned = true;
                            break;
                        }
                    }
                    catch (PostgresException ex) when (ex.SqlState == "23P01")
                    {
                        occupied.Add(new OccupiedBookingSlotRow(Guid.NewGuid(), courtId, candStartUtc, candEndUtc, null));
                    }
                }
            }

            if (!assigned)
            {
                unscheduled.Add(new BatchUnscheduledMatchItem(
                    match.Id,
                    matchLabel,
                    "No se encontró un bloque libre continuo dentro de la franja y canchas seleccionadas."));
            }
        }

        _logger.LogInformation(
            "Asignación por lote completada. TournamentId: {TournamentId}, Round: {Round}, Scheduled: {Scheduled}, Unscheduled: {Unscheduled}",
            tournamentId,
            roundNumber,
            scheduled.Count,
            unscheduled.Count);

        return TypedResults.Ok(new BatchScheduleResponse(scheduled.Count, unscheduled.Count, scheduled, unscheduled));
    }

    public async Task<Results<NoContent, NotFound, BadRequest<ProblemDetails>>> UnscheduleMatchAsync(
        Guid tournamentId,
        Guid matchId,
        Guid complexId,
        Guid userId,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        var match = await _repository.GetMatchByIdAsync(tournamentId, matchId, ct);
        if (match is null)
        {
            return TypedResults.NotFound();
        }

        if (match.Status != "scheduled")
        {
            return BadRequest("Partido no programado", "Solo se puede desasignar la cancha de un partido en estado programado.");
        }

        await _repository.UnscheduleMatchAsync(complexId, tournamentId, matchId, userId, DateTimeOffset.UtcNow, ct);
        return TypedResults.NoContent();
    }

    public async Task<Results<Ok<TournamentMatchResponse>, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> RecordMatchResultAsync(
        Guid tournamentId,
        Guid matchId,
        Guid complexId,
        Guid userId,
        RecordMatchResultRequest request,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        if (tournament.Status == "cancelled")
        {
            return BadRequest("Torneo cancelado", "No se pueden cargar resultados en un torneo cancelado.");
        }

        var stages = await _repository.GetStagesAsync(tournamentId, ct);
        var allMatches = (await _repository.GetMatchesAsync(tournamentId, ct)).ToList();
        var match = allMatches.FirstOrDefault(m => m.Id == matchId);
        if (match is null)
        {
            return TypedResults.NotFound();
        }

        if (match.IsBye || match.Status == "cancelled")
        {
            return BadRequest("Partido no editable", "No se pueden cargar resultados para fechas libres o partidos cancelados.");
        }

        if (!match.HomeTeamId.HasValue || !match.AwayTeamId.HasValue)
        {
            return BadRequest("Cruces incompletos", "El partido debe tener ambos equipos definidos antes de cargar un resultado.");
        }

        var stage = stages.First(s => s.Id == match.StageId);
        var now = DateTimeOffset.UtcNow;
        var isSetsMode = tournament.ScoringMode == "sets_games";
        var setsEntities = new List<TournamentMatchSet>();

        int homeScore;
        int awayScore;
        Guid? winnerTeamId = null;

        if (request.IsWalkover)
        {
            var defaultWinScore = isSetsMode ? (tournament.SetsToWin ?? 2) : 3;
            if (request.WalkoverWinnerSide == "home")
            {
                homeScore = request.HomeScore ?? defaultWinScore;
                awayScore = request.AwayScore ?? 0;
                winnerTeamId = match.HomeTeamId.Value;
            }
            else
            {
                homeScore = request.HomeScore ?? 0;
                awayScore = request.AwayScore ?? defaultWinScore;
                winnerTeamId = match.AwayTeamId.Value;
            }
        }
        else if (isSetsMode)
        {
            if (request.Sets is null || request.Sets.Count == 0)
            {
                return BadRequest("Detalle por sets requerido", "Para deportes de sets (Pádel, Tenis, Voley) debe cargar el marcador de cada set.");
            }

            homeScore = 0;
            awayScore = 0;
            foreach (var s in request.Sets.OrderBy(x => x.SetNumber))
            {
                if (s.HomeGames == s.AwayGames)
                {
                    return BadRequest("Set empatado", $"El set {s.SetNumber} no puede finalizar empatado.");
                }

                if (s.HomeGames > s.AwayGames) homeScore++;
                else awayScore++;

                setsEntities.Add(new TournamentMatchSet
                {
                    Id = Guid.NewGuid(),
                    MatchId = match.Id,
                    SetNumber = s.SetNumber,
                    HomeGames = s.HomeGames,
                    AwayGames = s.AwayGames,
                    HomeTiebreakPoints = s.HomeTiebreakPoints,
                    AwayTiebreakPoints = s.AwayTiebreakPoints,
                    CreatedAt = now
                });
            }

            if (homeScore == awayScore)
            {
                return BadRequest("Marcador empatado", "En deportes por sets el partido debe tener un ganador definido.");
            }

            winnerTeamId = homeScore > awayScore ? match.HomeTeamId.Value : match.AwayTeamId.Value;
        }
        else
        {
            if (!request.HomeScore.HasValue || !request.AwayScore.HasValue)
            {
                return BadRequest("Marcador requerido", "Debe ingresar el puntaje tanto del equipo local como del visitante.");
            }

            homeScore = request.HomeScore.Value;
            awayScore = request.AwayScore.Value;
            if (homeScore > awayScore) winnerTeamId = match.HomeTeamId.Value;
            else if (awayScore > homeScore) winnerTeamId = match.AwayTeamId.Value;
        }

        // Validar eventos de jugadores y alertar/bloquear si algún jugador está suspendido salvo override confirmado.
        var players = await _repository.GetPlayersAsync(tournamentId, ct);
        var playerLookup = players.ToDictionary(p => p.Id);
        var existingSuspensions = await _repository.GetSuspensionsByTournamentAsync(tournamentId, ct);
        var suspendedIds = SuspensionEngine.GetActiveSuspendedPlayerIdsForMatch(match.Id, existingSuspensions);
        var suspendedFoundNames = new List<string>();
        var eventEntities = new List<TournamentMatchEvent>();

        if (request.Events is { Count: > 0 })
        {
            var allowedEventTypes = TournamentConstants.GetAllowedEventTypesForSport(tournament.SportName);
            foreach (var ev in request.Events)
            {
                if (!TournamentConstants.IsEventTypeAllowedForSport(tournament.SportName, ev.EventType))
                {
                    var allowedDesc = allowedEventTypes.Count > 0
                        ? $"Tipos permitidos para {tournament.SportName}: {string.Join(", ", allowedEventTypes)}."
                        : $"El deporte {tournament.SportName} no tiene tipos de incidencias estadísticas habilitados.";
                    return BadRequest(
                        "Incidencia no válida para el deporte",
                        $"El tipo de evento '{ev.EventType}' no está permitido para torneos de {tournament.SportName}. {allowedDesc}");
                }

                if (ev.TeamId != match.HomeTeamId && ev.TeamId != match.AwayTeamId)
                {
                    return BadRequest("Evento inválido", "El equipo indicado en un evento no participa de este partido.");
                }

                if (!playerLookup.TryGetValue(ev.PlayerId, out var player) || player.TeamId != ev.TeamId)
                {
                    return BadRequest("Jugador inválido", "Todos los jugadores registrados en eventos deben pertenecer al equipo correspondiente.");
                }

                if (suspendedIds.Contains(player.Id) && !suspendedFoundNames.Contains(player.FullName))
                {
                    suspendedFoundNames.Add(player.FullName);
                }

                eventEntities.Add(new TournamentMatchEvent
                {
                    Id = Guid.NewGuid(),
                    TournamentId = tournamentId,
                    MatchId = match.Id,
                    TeamId = ev.TeamId,
                    PlayerId = ev.PlayerId,
                    EventType = ev.EventType,
                    Quantity = ev.Quantity,
                    Minute = ev.Minute,
                    Notes = string.IsNullOrWhiteSpace(ev.Notes) ? null : ev.Notes.Trim(),
                    CreatedAt = now,
                    CreatedBy = userId
                });
            }
        }

        if (suspendedFoundNames.Count > 0 && !request.ConfirmSuspendedPlayersOverride)
        {
            return TypedResults.Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Jugador suspendido detectado",
                Detail = $"Los siguientes jugadores cumplen una suspensión activa: {string.Join(", ", suspendedFoundNames)}. Confirmá la excepción (override) para registrar estos eventos igualmente.",
                Extensions = { ["requiresSuspendedOverride"] = true, ["suspendedPlayers"] = suspendedFoundNames }
            });
        }

        match.Status = request.IsWalkover ? "walkover" : "completed";
        match.HomeScore = homeScore;
        match.AwayScore = awayScore;
        match.HomePenaltyScore = request.HomePenaltyScore;
        match.AwayPenaltyScore = request.AwayPenaltyScore;
        match.WinnerTeamId = winnerTeamId;
        match.WalkoverWinnerSide = request.IsWalkover ? request.WalkoverWinnerSide : null;
        match.Notes = request.Notes is null ? match.Notes : (string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim());
        match.CompletedAtUtc ??= now;
        match.UpdatedAt = now;
        match.UpdatedBy = userId;

        var propagatedMatches = new List<TournamentMatch>();
        Guid? championTeamId = null;

        if (stage.StageType == "knockout")
        {
            var stageMatches = allMatches.Where(m => m.StageId == stage.Id).ToList();
            var tieMatches = string.IsNullOrWhiteSpace(match.TieKey)
                ? new List<TournamentMatch> { match }
                : stageMatches.Where(m => m.TieKey == match.TieKey).ToList();

            var resolution = FixtureGeneratorEngine.ResolveKnockoutTie(tieMatches, tournament.PlayoffAdvantageMode);
            if (!resolution.IsResolved && !string.IsNullOrWhiteSpace(resolution.ErrorMessage))
            {
                return BadRequest("Desempate requerido", resolution.ErrorMessage);
            }

            if (resolution.IsResolved && resolution.WinnerTeamId.HasValue)
            {
                match.WinnerTeamId = resolution.WinnerTeamId;
                var decisive = tieMatches.OrderBy(m => m.LegNumber).Last();

                propagatedMatches.AddRange(FixtureGeneratorEngine.AssignTeamToTargetTie(
                    stageMatches,
                    decisive.NextMatchId,
                    decisive.NextMatchSlot,
                    resolution.WinnerTeamId.Value,
                    resolution.WinnerSeed,
                    now,
                    userId));

                if (resolution.LoserTeamId.HasValue)
                {
                    propagatedMatches.AddRange(FixtureGeneratorEngine.AssignTeamToTargetTie(
                        stageMatches,
                        decisive.LoserNextMatchId,
                        decisive.LoserNextMatchSlot,
                        resolution.LoserTeamId.Value,
                        resolution.LoserSeed,
                        now,
                        userId));
                }
            }
        }

        // Recalcular suspensiones automáticas en base al historial actualizado de eventos.
        var allEvents = (await _repository.GetMatchEventsByTournamentAsync(tournamentId, ct))
            .Where(e => e.MatchId != match.Id)
            .Concat(eventEntities)
            .ToList();

        var suspensionPlan = SuspensionEngine.RecomputeSuspensions(
            tournament,
            stages,
            allMatches,
            allEvents,
            existingSuspensions,
            now,
            userId);

        // Evaluar finalización automática de fase / torneo.
        var stageNonByeMatches = allMatches.Where(m => m.StageId == stage.Id && !m.IsBye && m.Status != "cancelled").ToList();
        var isStageComplete = stageNonByeMatches.Count > 0 && stageNonByeMatches.All(m => m.Status is "completed" or "walkover");
        Guid? completedStageId = isStageComplete ? stage.Id : null;
        var markTournamentCompleted = false;

        if (isStageComplete && tournament.Format == "league")
        {
            var teams = await _repository.GetTeamsAsync(tournamentId, ct);
            var allSets = (await _repository.GetMatchSetsByTournamentAsync(tournamentId, ct))
                .Where(s => s.MatchId != match.Id)
                .Concat(setsEntities)
                .ToList();
            var table = StandingsCalculator.CalculateTable(tournament, teams, teams, stageNonByeMatches, allSets, allEvents);
            championTeamId = table.FirstOrDefault()?.TeamId;
            markTournamentCompleted = true;
        }
        else if (isStageComplete && stage.StageType == "knockout")
        {
            var maxRound = stageNonByeMatches.Max(m => m.RoundNumber);
            var finalTie = stageNonByeMatches
                .Where(m => m.RoundNumber == maxRound && m.MatchOrder == 1)
                .ToList();
            var finalRes = FixtureGeneratorEngine.ResolveKnockoutTie(finalTie, tournament.PlayoffAdvantageMode);
            championTeamId = finalRes.WinnerTeamId;
            markTournamentCompleted = true;
        }

        var distinctPropagated = propagatedMatches.GroupBy(m => m.Id).Select(g => g.Last()).ToList();

        await _repository.SaveMatchResultAndSyncAsync(
            match,
            setsEntities,
            eventEntities,
            distinctPropagated,
            suspensionPlan.ToInsert,
            suspensionPlan.ToUpdate,
            suspensionPlan.AutoIdsToSoftDelete,
            completedStageId,
            markTournamentCompleted,
            championTeamId,
            userId,
            now,
            ct);

        _logger.LogInformation(
            "Resultado registrado. TournamentId: {TournamentId}, MatchId: {MatchId}, Score: {HomeScore}-{AwayScore}, Walkover: {IsWalkover}",
            tournamentId,
            matchId,
            homeScore,
            awayScore,
            request.IsWalkover);

        var response = await BuildSingleMatchResponseAsync(tournament, match.Id, ct);
        return TypedResults.Ok(response!);
    }

    public async Task<Results<Ok<TournamentStandingsResponse>, NotFound>> GetStandingsAsync(
        Guid tournamentId,
        Guid complexId,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        var standings = await BuildStandingsResponseAsync(tournament, ct);
        return TypedResults.Ok(standings);
    }

    public async Task<Results<Ok<TournamentStatsResponse>, NotFound>> GetStatsAsync(
        Guid tournamentId,
        Guid complexId,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        var events = await _repository.GetMatchEventsByTournamentAsync(tournamentId, ct);
        var suspensions = await _repository.GetSuspensionsByTournamentAsync(tournamentId, ct);

        var topScorers = events
            .Where(e => e.EventType is "goal" or "point")
            .GroupBy(e => (e.PlayerId, e.PlayerName, e.TeamId, e.TeamName))
            .Select(g => new TopScorerRowResponse(
                g.Key.PlayerId,
                g.Key.PlayerName,
                g.Key.TeamId,
                g.Key.TeamName,
                g.Sum(x => x.Quantity)))
            .OrderByDescending(r => r.TotalScoreEvents)
            .ThenBy(r => r.PlayerName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var cards = events
            .Where(e => e.EventType is "yellow_card" or "red_card")
            .GroupBy(e => (e.PlayerId, e.PlayerName, e.TeamId, e.TeamName))
            .Select(g => new CardLeaderRowResponse(
                g.Key.PlayerId,
                g.Key.PlayerName,
                g.Key.TeamId,
                g.Key.TeamName,
                g.Where(x => x.EventType == "yellow_card").Sum(x => x.Quantity),
                g.Where(x => x.EventType == "red_card").Sum(x => x.Quantity)))
            .OrderByDescending(r => r.RedCards)
            .ThenByDescending(r => r.YellowCards)
            .ThenBy(r => r.PlayerName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var suspensionResponses = suspensions.Select(ToSuspensionResponse).ToList();
        return TypedResults.Ok(new TournamentStatsResponse(tournamentId, tournament.ScoringMode, topScorers, cards, suspensionResponses));
    }

    public async Task<Results<Ok<TournamentSuspensionResponse>, NotFound>> UpdateSuspensionAsync(
        Guid tournamentId,
        Guid suspensionId,
        Guid complexId,
        Guid userId,
        UpdateSuspensionRequest request,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        var suspension = await _repository.GetSuspensionByIdAsync(tournamentId, suspensionId, ct);
        if (suspension is null)
        {
            return TypedResults.NotFound();
        }

        suspension.MatchesTotal = request.MatchesTotal;
        suspension.Status = request.Status;
        suspension.IsManualOverride = true;
        suspension.Notes = string.IsNullOrWhiteSpace(request.Notes) ? suspension.Notes : request.Notes.Trim();

        await _repository.UpdateSuspensionAsync(suspension, userId, DateTimeOffset.UtcNow, ct);
        var updated = await _repository.GetSuspensionByIdAsync(tournamentId, suspensionId, ct);
        return TypedResults.Ok(ToSuspensionResponse(updated!));
    }

    public async Task<Results<Ok<TournamentLedgerResponse>, NotFound>> GetLedgerAsync(
        Guid tournamentId,
        Guid complexId,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        var teams = await _repository.GetTeamsAsync(tournamentId, ct);
        var matches = await _repository.GetMatchesAsync(tournamentId, ct);
        var payments = await _repository.GetPaymentsByTournamentAsync(tournamentId, ct);

        var teamAccounts = new List<TeamAccountSummaryResponse>(teams.Count);
        foreach (var team in teams)
        {
            var regFee = team.RegistrationFeeOverride ?? tournament.RegistrationFeePerTeam;
            var teamPayments = payments.Where(p => p.TeamId == team.Id).ToList();
            var regPaid = teamPayments.Where(p => p.ChargeConcept == "registration").Sum(p => p.Amount);

            var prepaidMatchIds = teamPayments
                .Where(p => p.ChargeConcept == "match_fee" && p.MatchId.HasValue)
                .Select(p => p.MatchId!.Value)
                .ToHashSet();

            var billableMatches = matches
                .Where(m => !m.IsBye
                            && m.Status != "cancelled"
                            && (m.HomeTeamId == team.Id || m.AwayTeamId == team.Id)
                            && (m.Status is "scheduled" or "completed" or "walkover" || prepaidMatchIds.Contains(m.Id)))
                .ToList();

            var matchFeeItems = new List<TeamMatchFeeStatusResponse>(billableMatches.Count);
            foreach (var m in billableMatches)
            {
                var expected = m.MatchFeePerTeamOverride ?? tournament.MatchFeePerTeam;
                var paid = teamPayments
                    .Where(p => p.ChargeConcept == "match_fee" && p.MatchId == m.Id)
                    .Sum(p => p.Amount);
                var balance = expected - paid;
                var opponent = m.HomeTeamId == team.Id
                    ? (m.AwayTeamName ?? m.AwayPlaceholder ?? "A definir")
                    : (m.HomeTeamName ?? m.HomePlaceholder ?? "A definir");

                matchFeeItems.Add(new TeamMatchFeeStatusResponse(
                    m.Id,
                    m.RoundLabel ?? $"Fecha {m.RoundNumber}",
                    opponent,
                    expected,
                    paid,
                    balance,
                    ResolvePaymentStatus(expected, paid)));
            }

            var matchExpectedTotal = matchFeeItems.Sum(x => x.ExpectedFee);
            var matchPaidTotal = matchFeeItems.Sum(x => x.PaidAmount);
            var totalExpected = regFee + matchExpectedTotal;
            var totalPaid = regPaid + matchPaidTotal;

            teamAccounts.Add(new TeamAccountSummaryResponse(
                team.Id,
                team.Name,
                team.Status,
                regFee,
                regPaid,
                ResolvePaymentStatus(regFee, regPaid),
                matchExpectedTotal,
                matchPaidTotal,
                totalExpected,
                totalPaid,
                totalExpected - totalPaid,
                matchFeeItems));
        }

        var grandExpected = teamAccounts.Sum(t => t.TotalExpected);
        var grandCollected = teamAccounts.Sum(t => t.TotalPaid);

        var paymentResponses = payments.Select(p => new TournamentPaymentResponse(
            p.Id,
            p.TournamentId,
            p.TeamId,
            p.TeamName,
            p.MatchId,
            p.ChargeConcept,
            p.PaymentType,
            p.PaymentMethod,
            p.Amount,
            p.ReceiptUrl,
            p.Notes,
            p.CreatedAt)).ToList();

        return TypedResults.Ok(new TournamentLedgerResponse(
            tournamentId,
            grandExpected,
            grandCollected,
            grandExpected - grandCollected,
            teamAccounts,
            paymentResponses));
    }

    public async Task<Results<Created<TournamentPaymentResponse>, NotFound, BadRequest<ProblemDetails>>> RecordPaymentAsync(
        Guid tournamentId,
        Guid teamId,
        Guid complexId,
        Guid userId,
        RecordTournamentPaymentRequest request,
        CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return TypedResults.NotFound();
        }

        var team = await _repository.GetTeamByIdAsync(tournamentId, teamId, ct);
        if (team is null)
        {
            return TypedResults.NotFound();
        }

        Guid? bookingIdToSync = null;
        decimal updatedBookingPaidAmount = 0m;
        decimal bookingTotalPrice = 0m;

        if (request.ChargeConcept == "match_fee")
        {
            if (!request.MatchId.HasValue)
            {
                return BadRequest("Partido requerido", "Debe indicar el partido para registrar el pago de canon.");
            }

            var match = await _repository.GetMatchByIdAsync(tournamentId, request.MatchId.Value, ct);
            if (match is null || (match.HomeTeamId != teamId && match.AwayTeamId != teamId))
            {
                return BadRequest("Partido inválido", "El partido seleccionado no pertenece a este equipo.");
            }

            if (match.BookingId.HasValue)
            {
                var existingPayments = await _repository.GetPaymentsByTournamentAsync(tournamentId, ct);
                var currentMatchPaid = existingPayments
                    .Where(p => p.MatchId == match.Id && p.ChargeConcept == "match_fee")
                    .Sum(p => p.Amount);

                bookingIdToSync = match.BookingId.Value;
                updatedBookingPaidAmount = currentMatchPaid + request.Amount;
                bookingTotalPrice = (match.MatchFeePerTeamOverride ?? tournament.MatchFeePerTeam) * 2m;
            }
        }

        var now = DateTimeOffset.UtcNow;
        var payment = new TournamentPayment
        {
            Id = Guid.NewGuid(),
            TournamentId = tournamentId,
            TeamId = teamId,
            TeamName = team.Name,
            MatchId = request.ChargeConcept == "match_fee" ? request.MatchId : null,
            ChargeConcept = request.ChargeConcept,
            PaymentType = request.PaymentType,
            PaymentMethod = request.PaymentMethod,
            Amount = request.Amount,
            ReceiptUrl = string.IsNullOrWhiteSpace(request.ReceiptUrl) ? null : request.ReceiptUrl.Trim(),
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            CreatedAt = now,
            CreatedBy = userId
        };

        await _repository.RecordPaymentAndSyncBookingAsync(
            payment,
            bookingIdToSync,
            updatedBookingPaidAmount,
            bookingTotalPrice,
            userId,
            now,
            ct);

        _logger.LogInformation(
            "Movimiento financiero de torneo registrado. PaymentId: {PaymentId}, TournamentId: {TournamentId}, TeamId: {TeamId}, Concept: {Concept}, Amount: {Amount}",
            payment.Id,
            tournamentId,
            teamId,
            payment.ChargeConcept,
            payment.Amount);

        var response = new TournamentPaymentResponse(
            payment.Id,
            payment.TournamentId,
            payment.TeamId,
            payment.TeamName,
            payment.MatchId,
            payment.ChargeConcept,
            payment.PaymentType,
            payment.PaymentMethod,
            payment.Amount,
            payment.ReceiptUrl,
            payment.Notes,
            payment.CreatedAt);

        return TypedResults.Created($"/api/v1/tournaments/{tournamentId}/payments/{payment.Id}", response);
    }

    private async Task<TournamentDetailResponse?> BuildTournamentDetailAsync(Guid tournamentId, Guid complexId, CancellationToken ct)
    {
        var tournament = await _repository.GetTournamentByIdAsync(tournamentId, complexId, ct);
        if (tournament is null)
        {
            return null;
        }

        var stages = await _repository.GetStagesAsync(tournamentId, ct);
        var groups = await _repository.GetGroupsAsync(tournamentId, ct);
        var teams = await _repository.GetTeamsAsync(tournamentId, ct);
        var matches = await _repository.GetMatchesAsync(tournamentId, ct);

        var activeTeamsCount = teams.Count(t => t.Status == "active");
        var nonByeMatches = matches.Where(m => !m.IsBye && m.Status != "cancelled").ToList();
        var completedCount = nonByeMatches.Count(m => m.Status is "completed" or "walkover");
        var championName = tournament.ChampionTeamId.HasValue
            ? teams.FirstOrDefault(t => t.Id == tournament.ChampionTeamId.Value)?.Name
            : null;

        return new TournamentDetailResponse(
            tournament.Id,
            tournament.ComplexId,
            tournament.SportId,
            tournament.SportName,
            tournament.Name,
            tournament.Description,
            tournament.Format,
            tournament.ScoringMode,
            tournament.Status,
            tournament.StartDate,
            tournament.EndDate,
            tournament.MatchDurationMinutes,
            tournament.IsHomeAndAway,
            tournament.HasThirdPlaceMatch,
            tournament.GroupCount,
            tournament.QualifiersPerGroup,
            tournament.BestThirdPlacesCount,
            tournament.PlayoffQualifiersCount,
            tournament.PlayoffHomeAndAway,
            tournament.PlayoffAdvantageMode,
            tournament.MinPlayersPerTeam,
            tournament.MaxPlayersPerTeam,
            tournament.PointsWin,
            tournament.PointsDraw,
            tournament.PointsLoss,
            tournament.SetsToWin,
            tournament.YellowCardsForSuspension,
            tournament.ResetYellowCardsOnPlayoffs,
            tournament.RegistrationFeePerTeam,
            tournament.MatchFeePerTeam,
            tournament.FixtureMode,
            tournament.ChampionTeamId,
            championName,
            activeTeamsCount,
            nonByeMatches.Count,
            completedCount,
            completedCount > 0,
            stages.Select(s => new TournamentStageResponse(s.Id, s.StageType, s.Name, s.StageOrder, s.Status, s.IsHomeAndAway)).ToList(),
            groups.Select(g => new TournamentGroupResponse(g.Id, g.StageId, g.Name, g.GroupOrder)).ToList(),
            tournament.CreatedAt,
            TournamentConstants.GetAllowedEventTypesForSport(tournament.SportName));
    }

    private async Task<IReadOnlyList<TournamentTeamResponse>> BuildTeamResponsesAsync(Tournament tournament, CancellationToken ct)
    {
        var teams = await _repository.GetTeamsAsync(tournament.Id, ct);
        var players = await _repository.GetPlayersAsync(tournament.Id, ct);
        var matches = await _repository.GetMatchesAsync(tournament.Id, ct);
        var payments = await _repository.GetPaymentsByTournamentAsync(tournament.Id, ct);
        var suspensions = await _repository.GetSuspensionsByTournamentAsync(tournament.Id, ct);

        var suspendedPlayerIds = suspensions
            .Where(s => s.Status == "active" && s.MatchesServed < s.MatchesTotal)
            .Select(s => s.PlayerId)
            .ToHashSet();

        var playersByTeam = players.GroupBy(p => p.TeamId).ToDictionary(g => g.Key, g => g.ToList());
        var paymentsByTeam = payments.GroupBy(p => p.TeamId).ToDictionary(g => g.Key, g => g.ToList());

        var result = new List<TournamentTeamResponse>(teams.Count);
        foreach (var team in teams)
        {
            var regFee = team.RegistrationFeeOverride ?? tournament.RegistrationFeePerTeam;
            var teamPayments = paymentsByTeam.GetValueOrDefault(team.Id, new List<TournamentPayment>());
            var regPaid = teamPayments.Where(p => p.ChargeConcept == "registration").Sum(p => p.Amount);
            var matchPaid = teamPayments.Where(p => p.ChargeConcept == "match_fee").Sum(p => p.Amount);

            var prepaidMatchIds = teamPayments
                .Where(p => p.ChargeConcept == "match_fee" && p.MatchId.HasValue)
                .Select(p => p.MatchId!.Value)
                .ToHashSet();

            var matchExpected = matches
                .Where(m => !m.IsBye
                            && m.Status != "cancelled"
                            && (m.HomeTeamId == team.Id || m.AwayTeamId == team.Id)
                            && (m.Status is "scheduled" or "completed" or "walkover" || prepaidMatchIds.Contains(m.Id)))
                .Sum(m => m.MatchFeePerTeamOverride ?? tournament.MatchFeePerTeam);

            var teamPlayers = playersByTeam.GetValueOrDefault(team.Id, new List<TournamentPlayer>())
                .Select(p => new TournamentPlayerResponse(
                    p.Id,
                    p.TeamId,
                    p.FullName,
                    p.DocumentNumber,
                    p.Phone,
                    p.JerseyNumber,
                    p.IsCaptain,
                    p.IsActive,
                    suspendedPlayerIds.Contains(p.Id),
                    p.PlayerId))
                .ToList();

            result.Add(new TournamentTeamResponse(
                team.Id,
                team.TournamentId,
                team.GroupId,
                team.GroupName,
                team.Name,
                team.CaptainName,
                team.CaptainPhone,
                team.CaptainEmail,
                team.SeedNumber,
                regFee,
                regPaid,
                ResolvePaymentStatus(regFee, regPaid),
                matchExpected,
                matchPaid,
                (regFee + matchExpected) - (regPaid + matchPaid),
                team.Status,
                team.ReplacedByTeamId,
                team.Notes,
                teamPlayers,
                team.MasterTeamId));
        }

        return result;
    }

    private async Task<TournamentFixtureResponse> BuildFixtureResponseAsync(Tournament tournament, CancellationToken ct)
    {
        var stages = await _repository.GetStagesAsync(tournament.Id, ct);
        var groups = await _repository.GetGroupsAsync(tournament.Id, ct);
        var matches = await _repository.GetMatchesAsync(tournament.Id, ct);
        var sets = await _repository.GetMatchSetsByTournamentAsync(tournament.Id, ct);
        var events = await _repository.GetMatchEventsByTournamentAsync(tournament.Id, ct);

        var setsByMatch = sets.GroupBy(s => s.MatchId).ToDictionary(g => g.Key, g => g.ToList());
        var eventsByMatch = events.GroupBy(e => e.MatchId).ToDictionary(g => g.Key, g => g.ToList());

        return new TournamentFixtureResponse(
            tournament.Id,
            tournament.Format,
            tournament.ScoringMode,
            stages.Select(s => new TournamentStageResponse(s.Id, s.StageType, s.Name, s.StageOrder, s.Status, s.IsHomeAndAway)).ToList(),
            groups.Select(g => new TournamentGroupResponse(g.Id, g.StageId, g.Name, g.GroupOrder)).ToList(),
            matches.Select(m => ToMatchResponse(
                tournament,
                m,
                setsByMatch.GetValueOrDefault(m.Id, new List<TournamentMatchSet>()),
                eventsByMatch.GetValueOrDefault(m.Id, new List<TournamentMatchEvent>()))).ToList());
    }

    private async Task<TournamentMatchResponse?> BuildSingleMatchResponseAsync(Tournament tournament, Guid matchId, CancellationToken ct)
    {
        var match = await _repository.GetMatchByIdAsync(tournament.Id, matchId, ct);
        if (match is null)
        {
            return null;
        }

        var sets = (await _repository.GetMatchSetsByTournamentAsync(tournament.Id, ct)).Where(s => s.MatchId == matchId).ToList();
        var events = (await _repository.GetMatchEventsByTournamentAsync(tournament.Id, ct)).Where(e => e.MatchId == matchId).ToList();
        return ToMatchResponse(tournament, match, sets, events);
    }

    private async Task<TournamentStandingsResponse> BuildStandingsResponseAsync(Tournament tournament, CancellationToken ct)
    {
        var stages = await _repository.GetStagesAsync(tournament.Id, ct);
        var groups = await _repository.GetGroupsAsync(tournament.Id, ct);
        var teams = await _repository.GetTeamsAsync(tournament.Id, ct);
        var matches = await _repository.GetMatchesAsync(tournament.Id, ct);
        var sets = await _repository.GetMatchSetsByTournamentAsync(tournament.Id, ct);
        var events = await _repository.GetMatchEventsByTournamentAsync(tournament.Id, ct);

        var regularStage = stages.FirstOrDefault(s => s.StageType is "league" or "groups");
        if (regularStage is null)
        {
            return new TournamentStandingsResponse(tournament.Id, tournament.ScoringMode, Array.Empty<GroupStandingsResponse>());
        }

        var stageMatches = matches.Where(m => m.StageId == regularStage.Id).ToList();
        var tables = new List<GroupStandingsResponse>();

        if (regularStage.StageType == "groups" && groups.Count > 0)
        {
            foreach (var group in groups.OrderBy(g => g.GroupOrder))
            {
                var groupTeams = teams.Where(t => t.GroupId == group.Id).ToList();
                var groupMatches = stageMatches.Where(m => m.GroupId == group.Id).ToList();
                var rows = StandingsCalculator.CalculateTable(tournament, teams, groupTeams, groupMatches, sets, events);
                tables.Add(new GroupStandingsResponse(group.Id, group.Name, rows));
            }
        }
        else
        {
            var rows = StandingsCalculator.CalculateTable(tournament, teams, teams, stageMatches, sets, events);
            tables.Add(new GroupStandingsResponse(null, "Tabla General", rows));
        }

        return new TournamentStandingsResponse(tournament.Id, tournament.ScoringMode, tables);
    }

    private static (IReadOnlyList<TournamentStage> Stages, IReadOnlyList<TournamentGroup> Groups) BuildStagesAndGroups(
        Tournament tournament,
        DateTimeOffset now,
        Guid userId)
    {
        var stages = new List<TournamentStage>();
        var groups = new List<TournamentGroup>();

        switch (tournament.Format)
        {
            case "league":
                stages.Add(new TournamentStage
                {
                    Id = Guid.NewGuid(),
                    TournamentId = tournament.Id,
                    StageType = "league",
                    Name = "Fase Regular",
                    StageOrder = 1,
                    Status = "pending",
                    IsHomeAndAway = tournament.IsHomeAndAway,
                    CreatedAt = now,
                    CreatedBy = userId,
                    UpdatedAt = now,
                    UpdatedBy = userId
                });
                break;

            case "knockout":
                stages.Add(new TournamentStage
                {
                    Id = Guid.NewGuid(),
                    TournamentId = tournament.Id,
                    StageType = "knockout",
                    Name = "Eliminación Directa",
                    StageOrder = 1,
                    Status = "pending",
                    IsHomeAndAway = tournament.PlayoffHomeAndAway || tournament.IsHomeAndAway,
                    CreatedAt = now,
                    CreatedBy = userId,
                    UpdatedAt = now,
                    UpdatedBy = userId
                });
                break;

            case "league_playoffs":
                stages.Add(new TournamentStage
                {
                    Id = Guid.NewGuid(),
                    TournamentId = tournament.Id,
                    StageType = "league",
                    Name = "Fase Regular",
                    StageOrder = 1,
                    Status = "pending",
                    IsHomeAndAway = tournament.IsHomeAndAway,
                    CreatedAt = now,
                    CreatedBy = userId,
                    UpdatedAt = now,
                    UpdatedBy = userId
                });
                stages.Add(new TournamentStage
                {
                    Id = Guid.NewGuid(),
                    TournamentId = tournament.Id,
                    StageType = "knockout",
                    Name = "Playoffs",
                    StageOrder = 2,
                    Status = "pending",
                    IsHomeAndAway = tournament.PlayoffHomeAndAway,
                    CreatedAt = now,
                    CreatedBy = userId,
                    UpdatedAt = now,
                    UpdatedBy = userId
                });
                break;

            case "groups_playoffs":
                var groupStage = new TournamentStage
                {
                    Id = Guid.NewGuid(),
                    TournamentId = tournament.Id,
                    StageType = "groups",
                    Name = "Fase de Grupos",
                    StageOrder = 1,
                    Status = "pending",
                    IsHomeAndAway = tournament.IsHomeAndAway,
                    CreatedAt = now,
                    CreatedBy = userId,
                    UpdatedAt = now,
                    UpdatedBy = userId
                };
                stages.Add(groupStage);

                var count = tournament.GroupCount ?? 2;
                for (var i = 0; i < count; i++)
                {
                    var label = i < 26 ? $"Zona {(char)('A' + i)}" : $"Zona {i + 1}";
                    groups.Add(new TournamentGroup
                    {
                        Id = Guid.NewGuid(),
                        TournamentId = tournament.Id,
                        StageId = groupStage.Id,
                        Name = label,
                        GroupOrder = i + 1,
                        CreatedAt = now,
                        CreatedBy = userId,
                        UpdatedAt = now,
                        UpdatedBy = userId
                    });
                }

                stages.Add(new TournamentStage
                {
                    Id = Guid.NewGuid(),
                    TournamentId = tournament.Id,
                    StageType = "knockout",
                    Name = "Playoffs",
                    StageOrder = 2,
                    Status = "pending",
                    IsHomeAndAway = tournament.PlayoffHomeAndAway,
                    CreatedAt = now,
                    CreatedBy = userId,
                    UpdatedAt = now,
                    UpdatedBy = userId
                });
                break;
        }

        return (stages, groups);
    }

    private static string? ValidateRosterCountsAndDocuments(Tournament tournament, IReadOnlyList<string> rawDocuments)
    {
        if (rawDocuments.Count > tournament.MaxPlayersPerTeam)
        {
            return $"El equipo supera el máximo permitido de {tournament.MaxPlayersPerTeam} jugadores activos.";
        }

        var normalized = rawDocuments.Select(NormalizeDocument).ToList();
        if (normalized.Any(string.IsNullOrWhiteSpace))
        {
            return "Todos los jugadores deben contar con un número de documento (DNI) válido.";
        }

        var duplicates = normalized
            .GroupBy(d => d, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        if (duplicates.Count > 0)
        {
            return $"Existen documentos duplicados dentro de la misma lista de buena fe: {string.Join(", ", duplicates)}.";
        }

        return null;
    }

    private static string NormalizeDocument(string doc) =>
        doc.Trim().Replace(".", string.Empty, StringComparison.Ordinal).ToUpperInvariant();

    private static string ResolvePaymentStatus(decimal expected, decimal paid) =>
        expected <= 0m || paid >= expected
            ? "paid"
            : (paid > 0m ? "partial" : "pending");

    private static string BuildBookingMatchLabel(TournamentMatch match, string? homeName, string? awayName)
    {
        var label = $"{homeName ?? match.HomePlaceholder ?? "A definir"} vs {awayName ?? match.AwayPlaceholder ?? "A definir"}";
        return label.Length <= 150 ? label : label[..150];
    }

    private static bool TryParseLocalTimeSpan(string raw, bool allowMidnightEnd, out TimeSpan result)
    {
        result = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var trimmed = raw.Trim();
        if (allowMidnightEnd && trimmed == "24:00")
        {
            result = ComplexTimeHelper.EndOfDayTimeSpan;
            return true;
        }

        if (!TimeOnly.TryParseExact(trimmed, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        {
            return false;
        }

        if (!ComplexTimeHelper.IsQuarterHourAligned(time))
        {
            return false;
        }

        result = time.ToTimeSpan();
        return true;
    }

    private static TournamentMatchResponse ToMatchResponse(
        Tournament tournament,
        TournamentMatch m,
        IReadOnlyList<TournamentMatchSet> sets,
        IReadOnlyList<TournamentMatchEvent> events) => new(
            m.Id,
            m.TournamentId,
            m.StageId,
            m.GroupId,
            m.GroupName,
            m.BookingId,
            m.CourtId,
            m.CourtName,
            m.StartTimeUtc,
            m.EndTimeUtc,
            m.RoundNumber,
            m.RoundLabel,
            m.MatchOrder,
            m.LegNumber,
            m.TieKey,
            m.HomeTeamId,
            m.HomeTeamName,
            m.AwayTeamId,
            m.AwayTeamName,
            m.HomePlaceholder,
            m.AwayPlaceholder,
            m.HomeSeed,
            m.AwaySeed,
            m.NextMatchId,
            m.NextMatchSlot,
            m.LoserNextMatchId,
            m.LoserNextMatchSlot,
            m.IsBye,
            m.Status,
            m.DurationMinutes ?? tournament.MatchDurationMinutes,
            m.MatchFeePerTeamOverride ?? tournament.MatchFeePerTeam,
            m.HomeScore,
            m.AwayScore,
            m.HomePenaltyScore,
            m.AwayPenaltyScore,
            m.WinnerTeamId,
            m.WalkoverWinnerSide,
            m.Notes,
            m.CompletedAtUtc,
            sets.Select(s => new MatchSetResponse(s.Id, s.SetNumber, s.HomeGames, s.AwayGames, s.HomeTiebreakPoints, s.AwayTiebreakPoints)).ToList(),
            events.Select(e => new MatchEventResponse(e.Id, e.TeamId, e.TeamName, e.PlayerId, e.PlayerName, e.EventType, e.Quantity, e.Minute, e.Notes)).ToList());

    private static TournamentSuspensionResponse ToSuspensionResponse(TournamentSuspension s) => new(
        s.Id,
        s.PlayerId,
        s.PlayerName,
        s.TeamId,
        s.TeamName,
        s.SourceMatchId,
        s.Reason,
        s.MatchesTotal,
        s.MatchesServed,
        s.Status == "active" ? Math.Max(0, s.MatchesTotal - s.MatchesServed) : 0,
        s.Status,
        s.IsManualOverride,
        s.Notes,
        s.CreatedAt);

    private static Conflict<ProblemDetails> MapUniqueConstraintConflict(PostgresException ex)
    {
        if (string.Equals(ex.ConstraintName, "udx_tournament_players_dni_tournament", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(ex.ConstraintName, "udx_tournament_players_player_tournament", StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(
                "Jugador ya inscripto en el torneo",
                "Uno de los jugadores (DNI) ingresados ya se encuentra registrado en otro equipo activo de este mismo torneo.");
        }

        if (string.Equals(ex.ConstraintName, "udx_tournament_teams_master_active", StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(
                "Equipo ya inscripto en el torneo",
                "El equipo seleccionado ya se encuentra registrado en este torneo.");
        }

        if (string.Equals(ex.ConstraintName, "udx_tournament_teams_name_active", StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(
                "Nombre de equipo duplicado",
                "Ya existe un equipo registrado con ese mismo nombre en este torneo.");
        }

        if (string.Equals(ex.ConstraintName, "uq_teams_complex_sport_name", StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(
                "Equipo ya existente en el catálogo",
                "Ya existe un equipo activo con ese nombre para este deporte en tu complejo. Utilizá la opción 'Reutilizar equipo existente' para inscribirlo.");
        }

        if (string.Equals(ex.ConstraintName, "uq_players_complex_dni", StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(
                "DNI ya registrado",
                "El DNI ingresado ya pertenece a un jugador existente en tu complejo.");
        }

        return Conflict("Registro duplicado", "Ya existe un registro con los mismos datos únicos en este torneo.");
    }

    private static BadRequest<ProblemDetails> BadRequest(string title, string detail) =>
        TypedResults.BadRequest(new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = title,
            Detail = detail
        });

    private static Conflict<ProblemDetails> Conflict(string title, string detail) =>
        TypedResults.Conflict(new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = title,
            Detail = detail
        });
}
