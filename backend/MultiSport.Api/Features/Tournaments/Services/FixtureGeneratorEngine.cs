using MultiSport.Api.Features.Tournaments.Models.Dtos;
using MultiSport.Api.Features.Tournaments.Models.Entities;

namespace MultiSport.Api.Features.Tournaments.Services;

public sealed record SeededTeamEntry(int Seed, Guid TeamId, string? DisplayLabel = null);

public sealed record KnockoutResolutionResult(
    bool IsResolved,
    Guid? WinnerTeamId,
    int? WinnerSeed,
    Guid? LoserTeamId,
    int? LoserSeed,
    string? ErrorMessage = null
);

public static class FixtureGeneratorEngine
{
    public static Dictionary<Guid, Guid?> DistributeTeamsIntoGroups(
        IReadOnlyList<Guid> teamIds,
        IReadOnlyList<Guid> orderedGroupIds,
        Random? rng = null)
    {
        if (orderedGroupIds.Count == 0)
        {
            return teamIds.ToDictionary(id => id, _ => (Guid?)null);
        }

        var working = teamIds.ToList();
        if (rng is not null)
        {
            Shuffle(working, rng);
        }

        var result = new Dictionary<Guid, Guid?>(working.Count);
        for (var i = 0; i < working.Count; i++)
        {
            var cycle = i / orderedGroupIds.Count;
            var offset = i % orderedGroupIds.Count;
            var groupIndex = cycle % 2 == 0 ? offset : orderedGroupIds.Count - 1 - offset;
            result[working[i]] = orderedGroupIds[groupIndex];
        }

        return result;
    }

    /// <summary>
    /// Genera cruces todos contra todos usando el método circular (Berger).
    /// Si la cantidad de equipos es impar agrega una fecha libre (BYE) automática por jornada.
    /// </summary>
    public static List<TournamentMatch> GenerateRoundRobin(
        Guid tournamentId,
        Guid stageId,
        Guid? groupId,
        IReadOnlyList<Guid> teamIds,
        bool isHomeAndAway,
        DateTimeOffset now,
        Guid userId,
        Random? rng = null)
    {
        var participants = teamIds.ToList();
        if (participants.Count < 2)
        {
            return new List<TournamentMatch>();
        }

        if (rng is not null)
        {
            Shuffle(participants, rng);
        }

        if (participants.Count % 2 != 0)
        {
            participants.Add(Guid.Empty);
        }

        var n = participants.Count;
        var roundsPerLeg = n - 1;
        var half = n / 2;
        var matches = new List<TournamentMatch>();

        var rotating = participants.Skip(1).ToList();
        var pivot = participants[0];

        var firstLegRounds = new List<List<(Guid Home, Guid Away)>>(roundsPerLeg);

        for (var round = 0; round < roundsPerLeg; round++)
        {
            var roundPairs = new List<(Guid Home, Guid Away)>(half);

            var opponentOfPivot = rotating[0];
            if (round % 2 == 0)
            {
                roundPairs.Add((pivot, opponentOfPivot));
            }
            else
            {
                roundPairs.Add((opponentOfPivot, pivot));
            }

            for (var i = 1; i < half; i++)
            {
                var teamA = rotating[i];
                var teamB = rotating[n - 1 - i];
                if ((round + i) % 2 == 0)
                {
                    roundPairs.Add((teamA, teamB));
                }
                else
                {
                    roundPairs.Add((teamB, teamA));
                }
            }

            firstLegRounds.Add(roundPairs);

            // Rotar en sentido horario el anillo (excepto el pivote).
            var last = rotating[^1];
            rotating.RemoveAt(rotating.Count - 1);
            rotating.Insert(0, last);
        }

        for (var r = 0; r < firstLegRounds.Count; r++)
        {
            var roundNumber = r + 1;
            var matchOrder = 1;
            foreach (var (home, away) in firstLegRounds[r])
            {
                matches.Add(BuildRoundRobinMatch(
                    tournamentId,
                    stageId,
                    groupId,
                    roundNumber,
                    matchOrder++,
                    legNumber: 1,
                    home,
                    away,
                    now,
                    userId));
            }
        }

        if (isHomeAndAway)
        {
            for (var r = 0; r < firstLegRounds.Count; r++)
            {
                var roundNumber = roundsPerLeg + r + 1;
                var matchOrder = 1;
                foreach (var (home, away) in firstLegRounds[r])
                {
                    matches.Add(BuildRoundRobinMatch(
                        tournamentId,
                        stageId,
                        groupId,
                        roundNumber,
                        matchOrder++,
                        legNumber: 2,
                        away,
                        home,
                        now,
                        userId));
                }
            }
        }

        return matches;
    }

    /// <summary>
    /// Genera una llave de eliminación directa con potencia de 2 superior, sembrado estándar,
    /// BYEs automáticos en primera ronda propagados a ronda 2, soporte ida/vuelta y 3er puesto opcional.
    /// </summary>
    public static List<TournamentMatch> GenerateKnockoutBracket(
        Guid tournamentId,
        Guid stageId,
        IReadOnlyList<SeededTeamEntry> seededTeams,
        bool isHomeAndAway,
        bool hasThirdPlaceMatch,
        DateTimeOffset now,
        Guid userId)
    {
        if (seededTeams.Count < 2)
        {
            return new List<TournamentMatch>();
        }

        var ordered = seededTeams
            .OrderBy(s => s.Seed)
            .ToList();

        var bracketSize = 2;
        var totalRounds = 1;
        while (bracketSize < ordered.Count)
        {
            bracketSize *= 2;
            totalRounds++;
        }

        var seedOrder = BuildStandardSeedOrder(bracketSize);
        var seedMap = new Dictionary<int, SeededTeamEntry>();
        for (var i = 0; i < ordered.Count; i++)
        {
            seedMap[i + 1] = ordered[i];
        }

        // Estructura tie[roundIndex][tieIndex] => (Leg1, DecisiveLeg)
        var roundTies = new List<List<(TournamentMatch Leg1, TournamentMatch Decisive)>>(totalRounds);
        var allMatches = new List<TournamentMatch>();

        for (var r = 1; r <= totalRounds; r++)
        {
            var tiesInRound = bracketSize / (1 << r);
            var roundLabel = GetKnockoutRoundLabel(tiesInRound, isThirdPlace: false);
            var ties = new List<(TournamentMatch Leg1, TournamentMatch Decisive)>(tiesInRound);

            for (var t = 0; t < tiesInRound; t++)
            {
                var tieKey = $"R{r}-T{t + 1}";
                SeededTeamEntry? homeEntry = null;
                SeededTeamEntry? awayEntry = null;
                string? homePlaceholder = null;
                string? awayPlaceholder = null;

                if (r == 1)
                {
                    var sHome = seedOrder[t * 2];
                    var sAway = seedOrder[t * 2 + 1];
                    seedMap.TryGetValue(sHome, out homeEntry);
                    seedMap.TryGetValue(sAway, out awayEntry);
                    homePlaceholder = homeEntry?.DisplayLabel ?? (homeEntry is null ? "LIBRE" : $"Seed {sHome}");
                    awayPlaceholder = awayEntry?.DisplayLabel ?? (awayEntry is null ? "LIBRE" : $"Seed {sAway}");
                }
                else
                {
                    var prevLabel = GetKnockoutRoundLabel(tiesInRound * 2, isThirdPlace: false);
                    homePlaceholder = $"Ganador {prevLabel} {t * 2 + 1}";
                    awayPlaceholder = $"Ganador {prevLabel} {t * 2 + 2}";
                }

                var isBye = r == 1 && (homeEntry is null || awayEntry is null);
                var realByeTeam = isBye ? (homeEntry ?? awayEntry) : null;

                if (isBye || !isHomeAndAway)
                {
                    var match = new TournamentMatch
                    {
                        Id = Guid.NewGuid(),
                        TournamentId = tournamentId,
                        StageId = stageId,
                        RoundNumber = r,
                        RoundLabel = roundLabel,
                        MatchOrder = t + 1,
                        LegNumber = 1,
                        TieKey = tieKey,
                        HomeTeamId = isBye ? realByeTeam?.TeamId : homeEntry?.TeamId,
                        AwayTeamId = isBye ? null : awayEntry?.TeamId,
                        HomePlaceholder = homePlaceholder,
                        AwayPlaceholder = isBye ? "LIBRE" : awayPlaceholder,
                        HomeSeed = isBye ? realByeTeam?.Seed : homeEntry?.Seed,
                        AwaySeed = isBye ? null : awayEntry?.Seed,
                        IsBye = isBye,
                        Status = isBye ? "completed" : "unscheduled",
                        WinnerTeamId = isBye ? realByeTeam?.TeamId : null,
                        CompletedAtUtc = isBye ? now : null,
                        CreatedAt = now,
                        CreatedBy = userId,
                        UpdatedAt = now,
                        UpdatedBy = userId
                    };
                    ties.Add((match, match));
                    allMatches.Add(match);
                }
                else
                {
                    var leg1 = new TournamentMatch
                    {
                        Id = Guid.NewGuid(),
                        TournamentId = tournamentId,
                        StageId = stageId,
                        RoundNumber = r,
                        RoundLabel = roundLabel,
                        MatchOrder = t + 1,
                        LegNumber = 1,
                        TieKey = tieKey,
                        HomeTeamId = homeEntry?.TeamId,
                        AwayTeamId = awayEntry?.TeamId,
                        HomePlaceholder = homePlaceholder,
                        AwayPlaceholder = awayPlaceholder,
                        HomeSeed = homeEntry?.Seed,
                        AwaySeed = awayEntry?.Seed,
                        IsBye = false,
                        Status = "unscheduled",
                        CreatedAt = now,
                        CreatedBy = userId,
                        UpdatedAt = now,
                        UpdatedBy = userId
                    };

                    var leg2 = new TournamentMatch
                    {
                        Id = Guid.NewGuid(),
                        TournamentId = tournamentId,
                        StageId = stageId,
                        RoundNumber = r,
                        RoundLabel = roundLabel,
                        MatchOrder = t + 1,
                        LegNumber = 2,
                        TieKey = tieKey,
                        HomeTeamId = awayEntry?.TeamId,
                        AwayTeamId = homeEntry?.TeamId,
                        HomePlaceholder = awayPlaceholder,
                        AwayPlaceholder = homePlaceholder,
                        HomeSeed = awayEntry?.Seed,
                        AwaySeed = homeEntry?.Seed,
                        IsBye = false,
                        Status = "unscheduled",
                        CreatedAt = now,
                        CreatedBy = userId,
                        UpdatedAt = now,
                        UpdatedBy = userId
                    };

                    ties.Add((leg1, leg2));
                    allMatches.Add(leg1);
                    allMatches.Add(leg2);
                }
            }

            roundTies.Add(ties);
        }

        // Enlazar ganadores de cada ronda hacia la ronda siguiente (apunta a Leg1; la propagación sincroniza Leg2 por TieKey).
        for (var r = 0; r < totalRounds - 1; r++)
        {
            var currentRound = roundTies[r];
            var nextRound = roundTies[r + 1];

            for (var t = 0; t < currentRound.Count; t++)
            {
                var nextTie = nextRound[t / 2];
                var slot = t % 2 == 0 ? "home" : "away";
                currentRound[t].Decisive.NextMatchId = nextTie.Leg1.Id;
                currentRound[t].Decisive.NextMatchSlot = slot;
            }
        }

        // Partido opcional por Tercer Puesto desde perdedores de semifinal.
        if (hasThirdPlaceMatch && totalRounds >= 2)
        {
            var semiFinalRound = roundTies[totalRounds - 2];
            var thirdPlaceTieKey = $"R{totalRounds}-3RD";
            var thirdPlaceMatch = new TournamentMatch
            {
                Id = Guid.NewGuid(),
                TournamentId = tournamentId,
                StageId = stageId,
                RoundNumber = totalRounds,
                RoundLabel = GetKnockoutRoundLabel(1, isThirdPlace: true),
                MatchOrder = 2,
                LegNumber = 1,
                TieKey = thirdPlaceTieKey,
                HomePlaceholder = "Perdedor Semifinal 1",
                AwayPlaceholder = "Perdedor Semifinal 2",
                IsBye = false,
                Status = "unscheduled",
                CreatedAt = now,
                CreatedBy = userId,
                UpdatedAt = now,
                UpdatedBy = userId
            };
            allMatches.Add(thirdPlaceMatch);

            semiFinalRound[0].Decisive.LoserNextMatchId = thirdPlaceMatch.Id;
            semiFinalRound[0].Decisive.LoserNextMatchSlot = "home";
            semiFinalRound[1].Decisive.LoserNextMatchId = thirdPlaceMatch.Id;
            semiFinalRound[1].Decisive.LoserNextMatchSlot = "away";
        }

        // Propagar automáticamente ganadores de BYEs en ronda 1 hacia ronda 2.
        if (totalRounds >= 2)
        {
            foreach (var tie in roundTies[0])
            {
                if (!tie.Decisive.IsBye || tie.Decisive.WinnerTeamId is not Guid byeWinnerId)
                {
                    continue;
                }

                AssignTeamToTargetTie(
                    allMatches,
                    tie.Decisive.NextMatchId,
                    tie.Decisive.NextMatchSlot,
                    byeWinnerId,
                    tie.Decisive.HomeSeed,
                    now,
                    userId);
            }
        }

        return allMatches;
    }

    public static List<TournamentMatch> AssignTeamToTargetTie(
        IReadOnlyList<TournamentMatch> stageMatches,
        Guid? targetLeg1Id,
        string? slot,
        Guid teamId,
        int? seed,
        DateTimeOffset now,
        Guid userId)
    {
        var modified = new List<TournamentMatch>();
        if (!targetLeg1Id.HasValue || string.IsNullOrWhiteSpace(slot))
        {
            return modified;
        }

        var targetLeg1 = stageMatches.FirstOrDefault(m => m.Id == targetLeg1Id.Value);
        if (targetLeg1 is null)
        {
            return modified;
        }

        var sameTie = string.IsNullOrWhiteSpace(targetLeg1.TieKey)
            ? new List<TournamentMatch> { targetLeg1 }
            : stageMatches.Where(m => m.StageId == targetLeg1.StageId && m.TieKey == targetLeg1.TieKey).ToList();

        foreach (var match in sameTie)
        {
            // En Leg 2 la localía se invierte respecto a Leg 1.
            var effectiveSlot = match.LegNumber == 2
                ? (slot == "home" ? "away" : "home")
                : slot;

            if (effectiveSlot == "home")
            {
                match.HomeTeamId = teamId;
                match.HomeSeed = seed;
            }
            else
            {
                match.AwayTeamId = teamId;
                match.AwaySeed = seed;
            }

            match.UpdatedAt = now;
            match.UpdatedBy = userId;
            modified.Add(match);
        }

        return modified;
    }

    /// <summary>
    /// Resuelve ganador/perdedor de una llave eliminatoria (partido único o global ida/vuelta sin gol de visitante).
    /// </summary>
    public static KnockoutResolutionResult ResolveKnockoutTie(
        IReadOnlyList<TournamentMatch> tieMatches,
        string advantageMode)
    {
        var ordered = tieMatches.OrderBy(m => m.LegNumber).ToList();
        if (ordered.Count == 0)
        {
            return new KnockoutResolutionResult(false, null, null, null, null);
        }

        if (ordered.Count == 1)
        {
            var m = ordered[0];
            if (m.Status is not ("completed" or "walkover"))
            {
                return new KnockoutResolutionResult(false, null, null, null, null);
            }

            if (!m.HomeTeamId.HasValue || !m.AwayTeamId.HasValue)
            {
                return new KnockoutResolutionResult(true, m.HomeTeamId ?? m.AwayTeamId, m.HomeSeed ?? m.AwaySeed, null, null);
            }

            if (m.Status == "walkover")
            {
                var homeWins = m.WalkoverWinnerSide == "home";
                return homeWins
                    ? new KnockoutResolutionResult(true, m.HomeTeamId, m.HomeSeed, m.AwayTeamId, m.AwaySeed)
                    : new KnockoutResolutionResult(true, m.AwayTeamId, m.AwaySeed, m.HomeTeamId, m.HomeSeed);
            }

            var hs = m.HomeScore ?? 0;
            var @as = m.AwayScore ?? 0;
            if (hs != @as)
            {
                return hs > @as
                    ? new KnockoutResolutionResult(true, m.HomeTeamId, m.HomeSeed, m.AwayTeamId, m.AwaySeed)
                    : new KnockoutResolutionResult(true, m.AwayTeamId, m.AwaySeed, m.HomeTeamId, m.HomeSeed);
            }

            return ResolveTiebreaker(
                m.HomeTeamId.Value,
                m.HomeSeed,
                m.AwayTeamId.Value,
                m.AwaySeed,
                m.HomePenaltyScore,
                m.AwayPenaltyScore,
                advantageMode);
        }

        var leg1 = ordered[0];
        var leg2 = ordered[1];
        if (leg1.Status is not ("completed" or "walkover") || leg2.Status is not ("completed" or "walkover"))
        {
            return new KnockoutResolutionResult(false, null, null, null, null);
        }

        if (!leg1.HomeTeamId.HasValue || !leg1.AwayTeamId.HasValue)
        {
            return new KnockoutResolutionResult(false, null, null, null, null, "La llave no tiene ambos equipos definidos.");
        }

        var teamAId = leg1.HomeTeamId.Value;
        var teamASeed = leg1.HomeSeed;
        var teamBId = leg1.AwayTeamId.Value;
        var teamBSeed = leg1.AwaySeed;

        var teamATotal = (leg1.HomeScore ?? 0) + (leg2.HomeTeamId == teamAId ? leg2.HomeScore ?? 0 : leg2.AwayScore ?? 0);
        var teamBTotal = (leg1.AwayScore ?? 0) + (leg2.HomeTeamId == teamBId ? leg2.HomeScore ?? 0 : leg2.AwayScore ?? 0);

        if (teamATotal != teamBTotal)
        {
            return teamATotal > teamBTotal
                ? new KnockoutResolutionResult(true, teamAId, teamASeed, teamBId, teamBSeed)
                : new KnockoutResolutionResult(true, teamBId, teamBSeed, teamAId, teamASeed);
        }

        int? teamAPen = leg2.HomeTeamId == teamAId ? leg2.HomePenaltyScore : leg2.AwayPenaltyScore;
        int? teamBPen = leg2.HomeTeamId == teamBId ? leg2.HomePenaltyScore : leg2.AwayPenaltyScore;

        return ResolveTiebreaker(teamAId, teamASeed, teamBId, teamBSeed, teamAPen, teamBPen, advantageMode);
    }

    public static List<FixtureWarningItem> BuildManualMatchWarnings(
        IReadOnlyList<TournamentMatch> existingStageMatches,
        UpsertManualMatchRequest request)
    {
        var warnings = new List<FixtureWarningItem>();
        var active = existingStageMatches
            .Where(m => m.Id != request.MatchId && !m.IsBye && m.Status != "cancelled")
            .ToList();

        var sameRound = active.Where(m => m.RoundNumber == request.RoundNumber).ToList();
        if (sameRound.Any(m => m.HomeTeamId == request.HomeTeamId || m.AwayTeamId == request.HomeTeamId))
        {
            warnings.Add(new FixtureWarningItem(
                "TEAM_DOUBLE_ROUND_HOME",
                "El equipo local ya tiene otro partido cargado en esta misma fecha/jornada."));
        }

        if (sameRound.Any(m => m.HomeTeamId == request.AwayTeamId || m.AwayTeamId == request.AwayTeamId))
        {
            warnings.Add(new FixtureWarningItem(
                "TEAM_DOUBLE_ROUND_AWAY",
                "El equipo visitante ya tiene otro partido cargado en esta misma fecha/jornada."));
        }

        var repeatedPair = active.Any(m =>
            (m.HomeTeamId == request.HomeTeamId && m.AwayTeamId == request.AwayTeamId && m.LegNumber == request.LegNumber) ||
            (m.HomeTeamId == request.AwayTeamId && m.AwayTeamId == request.HomeTeamId && m.LegNumber == request.LegNumber));

        if (repeatedPair)
        {
            warnings.Add(new FixtureWarningItem(
                "DUPLICATE_PAIRING",
                "Estos dos equipos ya poseen un enfrentamiento registrado en esta fase y vuelta."));
        }

        return warnings;
    }

    public static string GetKnockoutRoundLabel(int tiesInRound, bool isThirdPlace)
    {
        if (isThirdPlace)
        {
            return "Tercer Puesto";
        }

        return tiesInRound switch
        {
            1 => "Final",
            2 => "Semifinal",
            4 => "Cuartos de Final",
            8 => "Octavos de Final",
            16 => "Dieciseisavos de Final",
            _ => $"Llave de {tiesInRound * 2}"
        };
    }

    private static KnockoutResolutionResult ResolveTiebreaker(
        Guid teamAId,
        int? teamASeed,
        Guid teamBId,
        int? teamBSeed,
        int? teamAPen,
        int? teamBPen,
        string advantageMode)
    {
        if (teamAPen.HasValue && teamBPen.HasValue && teamAPen.Value != teamBPen.Value)
        {
            return teamAPen.Value > teamBPen.Value
                ? new KnockoutResolutionResult(true, teamAId, teamASeed, teamBId, teamBSeed)
                : new KnockoutResolutionResult(true, teamBId, teamBSeed, teamAId, teamASeed);
        }

        if (advantageMode == "higher_seed_advantage" && teamASeed.HasValue && teamBSeed.HasValue && teamASeed.Value != teamBSeed.Value)
        {
            return teamASeed.Value < teamBSeed.Value
                ? new KnockoutResolutionResult(true, teamAId, teamASeed, teamBId, teamBSeed)
                : new KnockoutResolutionResult(true, teamBId, teamBSeed, teamAId, teamASeed);
        }

        return new KnockoutResolutionResult(
            false,
            null,
            null,
            null,
            null,
            "La llave eliminatoria terminó empatada. Debe cargar el resultado de la tanda de penales para definir al ganador.");
    }

    private static List<int> BuildStandardSeedOrder(int bracketSize)
    {
        var order = new List<int> { 1, 2 };
        while (order.Count < bracketSize)
        {
            var nextSize = order.Count * 2;
            var expanded = new List<int>(nextSize);
            foreach (var seed in order)
            {
                expanded.Add(seed);
                expanded.Add(nextSize + 1 - seed);
            }
            order = expanded;
        }

        return order;
    }

    private static TournamentMatch BuildRoundRobinMatch(
        Guid tournamentId,
        Guid stageId,
        Guid? groupId,
        int roundNumber,
        int matchOrder,
        int legNumber,
        Guid home,
        Guid away,
        DateTimeOffset now,
        Guid userId)
    {
        var isBye = home == Guid.Empty || away == Guid.Empty;
        var realTeam = home == Guid.Empty ? away : home;

        return new TournamentMatch
        {
            Id = Guid.NewGuid(),
            TournamentId = tournamentId,
            StageId = stageId,
            GroupId = groupId,
            RoundNumber = roundNumber,
            RoundLabel = $"Fecha {roundNumber}",
            MatchOrder = matchOrder,
            LegNumber = legNumber,
            HomeTeamId = isBye ? realTeam : home,
            AwayTeamId = isBye ? null : away,
            AwayPlaceholder = isBye ? "FECHA LIBRE" : null,
            IsBye = isBye,
            Status = isBye ? "completed" : "unscheduled",
            WinnerTeamId = isBye ? realTeam : null,
            CompletedAtUtc = isBye ? now : null,
            CreatedAt = now,
            CreatedBy = userId,
            UpdatedAt = now,
            UpdatedBy = userId
        };
    }

    private static void Shuffle<T>(IList<T> items, Random rng)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}
