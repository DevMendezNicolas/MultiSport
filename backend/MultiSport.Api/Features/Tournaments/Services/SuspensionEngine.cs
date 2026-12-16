using MultiSport.Api.Features.Tournaments.Models.Entities;

namespace MultiSport.Api.Features.Tournaments.Services;

public sealed record SuspensionSyncPlan(
    IReadOnlyList<TournamentSuspension> ToInsert,
    IReadOnlyList<TournamentSuspension> ToUpdate,
    IReadOnlyList<Guid> AutoIdsToSoftDelete
);

public static class SuspensionEngine
{
    /// <summary>
    /// Recalcula de forma determinística las suspensiones automáticas (roja directa y acumulación de amarillas)
    /// y el progreso de fechas cumplidas preservando suspensiones manuales y overrides del administrador.
    /// </summary>
    public static SuspensionSyncPlan RecomputeSuspensions(
        Tournament tournament,
        IReadOnlyList<TournamentStage> stages,
        IReadOnlyList<TournamentMatch> allMatches,
        IReadOnlyList<TournamentMatchEvent> allEvents,
        IReadOnlyList<TournamentSuspension> existingSuspensions,
        DateTimeOffset now,
        Guid userId)
    {
        var stageLookup = stages.ToDictionary(s => s.Id);
        var orderedFinished = allMatches
            .Where(m => !m.IsBye && m.Status is "completed" or "walkover")
            .OrderBy(m => stageLookup.TryGetValue(m.StageId, out var st) ? st.StageOrder : 99)
            .ThenBy(m => m.RoundNumber)
            .ThenBy(m => m.LegNumber)
            .ThenBy(m => m.CompletedAtUtc ?? m.UpdatedAt)
            .ThenBy(m => m.Id)
            .ToList();

        var eventsByMatch = allEvents
            .GroupBy(e => e.MatchId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var existingAutoByKey = existingSuspensions
            .Where(s => s.Reason is "red_card" or "yellow_accumulation" && s.SourceMatchId.HasValue)
            .GroupBy(s => (s.PlayerId, s.SourceMatchId!.Value, s.Reason))
            .ToDictionary(g => g.Key, g => g.First());

        var yellowCounts = new Dictionary<(Guid PlayerId, bool IsPlayoffBucket), int>();
        var tracked = new List<(TournamentSuspension Entity, bool IsNew)>();
        var matchedExistingAutoIds = new HashSet<Guid>();

        // Incluir suspensiones manuales preexistentes para mantener actualizado su conteo si corresponde.
        foreach (var manual in existingSuspensions.Where(s => s.Reason == "manual"))
        {
            tracked.Add((CloneForUpdate(manual), false));
        }

        foreach (var match in orderedFinished)
        {
            var isKnockout = stageLookup.TryGetValue(match.StageId, out var stage) && stage.StageType == "knockout";
            var matchEvents = eventsByMatch.TryGetValue(match.Id, out var list)
                ? list
                : new List<TournamentMatchEvent>();
            var playersWithEvents = matchEvents.Select(e => e.PlayerId).ToHashSet();

            // 1. Cumplir 1 fecha de suspensión activa para jugadores de los equipos que disputaron este partido (si no participaron).
            foreach (var entry in tracked)
            {
                var susp = entry.Entity;
                if (susp.Status != "active") continue;
                if (susp.SourceMatchId == match.Id) continue;

                if (susp.Reason == "manual" && (match.CompletedAtUtc ?? match.UpdatedAt) < susp.CreatedAt) continue;

                var teamPlayed = match.HomeTeamId == susp.TeamId || match.AwayTeamId == susp.TeamId;
                if (!teamPlayed) continue;
                if (playersWithEvents.Contains(susp.PlayerId)) continue;

                susp.MatchesServed++;
                if (susp.MatchesServed >= susp.MatchesTotal)
                {
                    susp.Status = "served";
                }
            }

            // 2. Evaluar nuevas infracciones ocurridas en este partido.
            var byPlayer = matchEvents.GroupBy(e => (e.PlayerId, e.TeamId));
            foreach (var pg in byPlayer)
            {
                var redCount = pg.Where(e => e.EventType == "red_card").Sum(e => e.Quantity);
                var yellowCount = pg.Where(e => e.EventType == "yellow_card").Sum(e => e.Quantity);

                if (redCount > 0)
                {
                    RegisterOrKeepAutoSuspension(
                        tournament.Id,
                        match.StageId,
                        pg.Key.TeamId,
                        pg.Key.PlayerId,
                        match.Id,
                        "red_card",
                        $"Expulsión (tarjeta roja) en {match.RoundLabel ?? $"Fecha {match.RoundNumber}"}",
                        existingAutoByKey,
                        matchedExistingAutoIds,
                        tracked,
                        now,
                        userId);
                }

                if (yellowCount > 0 && tournament.YellowCardsForSuspension > 0)
                {
                    var bucketKey = (pg.Key.PlayerId, tournament.ResetYellowCardsOnPlayoffs && isKnockout);
                    var prev = yellowCounts.GetValueOrDefault(bucketKey, 0);
                    var next = prev + yellowCount;
                    yellowCounts[bucketKey] = next;

                    var prevThreshold = prev / tournament.YellowCardsForSuspension;
                    var nextThreshold = next / tournament.YellowCardsForSuspension;
                    if (nextThreshold > prevThreshold)
                    {
                        RegisterOrKeepAutoSuspension(
                            tournament.Id,
                            match.StageId,
                            pg.Key.TeamId,
                            pg.Key.PlayerId,
                            match.Id,
                            "yellow_accumulation",
                            $"Acumulación de {tournament.YellowCardsForSuspension} tarjetas amarillas en {match.RoundLabel ?? $"Fecha {match.RoundNumber}"}",
                            existingAutoByKey,
                            matchedExistingAutoIds,
                            tracked,
                            now,
                            userId);
                    }
                }
            }
        }

        var toInsert = tracked.Where(t => t.IsNew).Select(t => t.Entity).ToList();
        var toUpdate = new List<TournamentSuspension>();
        var existingById = existingSuspensions.ToDictionary(s => s.Id);

        foreach (var (entity, isNew) in tracked)
        {
            if (isNew) continue;
            if (existingById.TryGetValue(entity.Id, out var original))
            {
                if (original.Status == "lifted")
                {
                    continue;
                }

                if (original.MatchesServed != entity.MatchesServed || original.Status != entity.Status)
                {
                    entity.UpdatedAt = now;
                    entity.UpdatedBy = userId;
                    toUpdate.Add(entity);
                }
            }
        }

        // Eliminar lógicamente suspensiones automáticas obsoletas (por ej. si se corrigió un resultado) salvo overrides manuales.
        var toSoftDelete = existingSuspensions
            .Where(s => s.Reason is "red_card" or "yellow_accumulation"
                        && !s.IsManualOverride
                        && !matchedExistingAutoIds.Contains(s.Id))
            .Select(s => s.Id)
            .ToList();

        return new SuspensionSyncPlan(toInsert, toUpdate, toSoftDelete);
    }

    public static HashSet<Guid> GetActiveSuspendedPlayerIdsForMatch(
        Guid targetMatchId,
        IReadOnlyList<TournamentSuspension> existingSuspensions)
    {
        return existingSuspensions
            .Where(s => s.Status == "active" && s.SourceMatchId != targetMatchId && s.MatchesServed < s.MatchesTotal)
            .Select(s => s.PlayerId)
            .ToHashSet();
    }

    private static void RegisterOrKeepAutoSuspension(
        Guid tournamentId,
        Guid stageId,
        Guid teamId,
        Guid playerId,
        Guid sourceMatchId,
        string reason,
        string defaultNote,
        Dictionary<(Guid PlayerId, Guid SourceMatchId, string Reason), TournamentSuspension> existingAutoByKey,
        HashSet<Guid> matchedExistingAutoIds,
        List<(TournamentSuspension Entity, bool IsNew)> tracked,
        DateTimeOffset now,
        Guid userId)
    {
        var key = (playerId, sourceMatchId, reason);
        if (existingAutoByKey.TryGetValue(key, out var existing))
        {
            matchedExistingAutoIds.Add(existing.Id);
            var copy = CloneForUpdate(existing);
            copy.MatchesServed = 0;
            if (copy.Status != "lifted")
            {
                copy.Status = "active";
            }
            tracked.Add((copy, false));
            return;
        }

        tracked.Add((new TournamentSuspension
        {
            Id = Guid.NewGuid(),
            TournamentId = tournamentId,
            StageId = stageId,
            TeamId = teamId,
            PlayerId = playerId,
            SourceMatchId = sourceMatchId,
            Reason = reason,
            MatchesTotal = 1,
            MatchesServed = 0,
            Status = "active",
            IsManualOverride = false,
            Notes = defaultNote,
            CreatedAt = now,
            CreatedBy = userId,
            UpdatedAt = now,
            UpdatedBy = userId
        }, true));
    }

    private static TournamentSuspension CloneForUpdate(TournamentSuspension src) => new()
    {
        Id = src.Id,
        TournamentId = src.TournamentId,
        StageId = src.StageId,
        TeamId = src.TeamId,
        PlayerId = src.PlayerId,
        SourceMatchId = src.SourceMatchId,
        Reason = src.Reason,
        MatchesTotal = src.MatchesTotal,
        MatchesServed = 0,
        Status = src.Status == "lifted" ? "lifted" : "active",
        IsManualOverride = src.IsManualOverride,
        Notes = src.Notes,
        CreatedAt = src.CreatedAt,
        CreatedBy = src.CreatedBy,
        UpdatedAt = src.UpdatedAt,
        UpdatedBy = src.UpdatedBy
    };
}
