using MultiSport.Api.Features.Tournaments.Models.Dtos;
using MultiSport.Api.Features.Tournaments.Models.Entities;

namespace MultiSport.Api.Features.Tournaments.Services;

public static class StandingsCalculator
{
    private sealed class MutableStanding
    {
        public Guid TeamId { get; init; }
        public string TeamName { get; init; } = string.Empty;
        public string TeamStatus { get; init; } = "active";
        public int Played { get; set; }
        public int Won { get; set; }
        public int Drawn { get; set; }
        public int Lost { get; set; }
        public int GoalsFor { get; set; }
        public int GoalsAgainst { get; set; }
        public int SetsFor { get; set; }
        public int SetsAgainst { get; set; }
        public int Points { get; set; }
        public int YellowCards { get; set; }
        public int RedCards { get; set; }

        public int GoalDiff => GoalsFor - GoalsAgainst;
        public int SetsDiff => SetsFor - SetsAgainst;
    }

    /// <summary>
    /// Resuelve la cadena de reemplazos (replaced_by_team_id) de modo que el equipo reemplazante
    /// hereda los puntos y estadísticas de los partidos ya disputados por el equipo saliente.
    /// </summary>
    public static Guid ResolveEffectiveTeamId(Guid teamId, IReadOnlyDictionary<Guid, Guid?> replacementMap)
    {
        var current = teamId;
        var visited = new HashSet<Guid> { current };
        while (replacementMap.TryGetValue(current, out var next) && next.HasValue && visited.Add(next.Value))
        {
            current = next.Value;
        }

        return current;
    }

    public static IReadOnlyList<StandingRowResponse> CalculateTable(
        Tournament tournament,
        IReadOnlyList<TournamentTeam> allTournamentTeams,
        IReadOnlyList<TournamentTeam> tableTeams,
        IReadOnlyList<TournamentMatch> matches,
        IReadOnlyList<TournamentMatchSet> allSets,
        IReadOnlyList<TournamentMatchEvent> allEvents)
    {
        var replacementMap = allTournamentTeams.ToDictionary(t => t.Id, t => t.ReplacedByTeamId);
        var isSetsMode = tournament.ScoringMode == "sets_games";

        // Mostrar equipos activos o dados de baja; los reemplazados ceden su historial al equipo entrante.
        var rowsByTeam = tableTeams
            .Where(t => t.Status != "replaced")
            .ToDictionary(
                t => t.Id,
                t => new MutableStanding
                {
                    TeamId = t.Id,
                    TeamName = t.Name,
                    TeamStatus = t.Status
                });

        var setsByMatch = allSets.GroupBy(s => s.MatchId).ToDictionary(g => g.Key, g => g.ToList());
        var finishedMatches = matches
            .Where(m => !m.IsBye && m.Status is "completed" or "walkover" && m.HomeTeamId.HasValue && m.AwayTeamId.HasValue)
            .ToList();

        var relevantMatchIds = new HashSet<Guid>();

        foreach (var match in finishedMatches)
        {
            var homeId = ResolveEffectiveTeamId(match.HomeTeamId!.Value, replacementMap);
            var awayId = ResolveEffectiveTeamId(match.AwayTeamId!.Value, replacementMap);

            if (!rowsByTeam.TryGetValue(homeId, out var home) || !rowsByTeam.TryGetValue(awayId, out var away))
            {
                continue;
            }

            relevantMatchIds.Add(match.Id);
            ApplyMatchToStandings(tournament, isSetsMode, match, setsByMatch, home, away);
        }

        foreach (var ev in allEvents.Where(e => relevantMatchIds.Contains(e.MatchId)))
        {
            var effectiveTeamId = ResolveEffectiveTeamId(ev.TeamId, replacementMap);
            if (!rowsByTeam.TryGetValue(effectiveTeamId, out var row))
            {
                continue;
            }

            if (ev.EventType == "yellow_card")
            {
                row.YellowCards += ev.Quantity;
            }
            else if (ev.EventType == "red_card")
            {
                row.RedCards += ev.Quantity;
            }
        }

        var ordered = SortWithHeadToHead(rowsByTeam.Values.ToList(), tournament, isSetsMode, finishedMatches, setsByMatch, replacementMap);

        var result = new List<StandingRowResponse>(ordered.Count);
        for (var i = 0; i < ordered.Count; i++)
        {
            var r = ordered[i];
            result.Add(new StandingRowResponse(
                r.TeamId,
                r.TeamName,
                r.TeamStatus,
                i + 1,
                r.Played,
                r.Won,
                r.Drawn,
                r.Lost,
                r.GoalsFor,
                r.GoalsAgainst,
                r.GoalDiff,
                r.SetsFor,
                r.SetsAgainst,
                r.SetsDiff,
                r.Points,
                r.YellowCards,
                r.RedCards));
        }

        return result;
    }

    public static IReadOnlyList<PlayoffPreviewSeedResponse> SelectPlayoffQualifiers(
        Tournament tournament,
        IReadOnlyList<GroupStandingsResponse> groupTables)
    {
        var activeSeeds = new List<PlayoffPreviewSeedResponse>();

        if (tournament.Format == "league_playoffs")
        {
            var table = groupTables.FirstOrDefault()?.Rows ?? Array.Empty<StandingRowResponse>();
            var count = Math.Min(tournament.PlayoffQualifiersCount ?? 4, table.Count(r => r.TeamStatus == "active"));
            var qualified = table.Where(r => r.TeamStatus == "active").Take(count).ToList();
            for (var i = 0; i < qualified.Count; i++)
            {
                activeSeeds.Add(new PlayoffPreviewSeedResponse(
                    i + 1,
                    qualified[i].TeamId,
                    qualified[i].TeamName,
                    $"{qualified[i].Position}° Fase Regular"));
            }
            return activeSeeds;
        }

        if (tournament.Format == "groups_playoffs")
        {
            var perGroup = tournament.QualifiersPerGroup ?? 2;
            var bestThirds = tournament.BestThirdPlacesCount;
            var orderedGroups = groupTables.ToList();
            var isSetsMode = tournament.ScoringMode == "sets_games";

            // Rankear por puesto (primero todos los 1°, luego todos los 2°, etc.) para emparejar cruzado (1°A vs 2°B).
            var directBuckets = new List<(StandingRowResponse Row, string GroupName, int RankInGroup)>();
            for (var rank = 1; rank <= perGroup; rank++)
            {
                var tier = new List<(StandingRowResponse Row, string GroupName, int RankInGroup)>();
                foreach (var group in orderedGroups)
                {
                    var candidate = group.Rows.Where(r => r.TeamStatus == "active").Skip(rank - 1).FirstOrDefault();
                    if (candidate is not null)
                    {
                        tier.Add((candidate, group.GroupName, rank));
                    }
                }

                // Ordenar por coeficiente de puntos por partido si los grupos tienen distinto tamaño.
                tier.Sort((a, b) => CompareNormalized(a.Row, b.Row, isSetsMode));
                directBuckets.AddRange(tier);
            }

            if (bestThirds > 0)
            {
                var thirdCandidates = new List<(StandingRowResponse Row, string GroupName, int RankInGroup)>();
                var targetRank = perGroup + 1;
                foreach (var group in orderedGroups)
                {
                    var candidate = group.Rows.Where(r => r.TeamStatus == "active").Skip(targetRank - 1).FirstOrDefault();
                    if (candidate is not null)
                    {
                        thirdCandidates.Add((candidate, group.GroupName, targetRank));
                    }
                }

                thirdCandidates.Sort((a, b) => CompareNormalized(a.Row, b.Row, isSetsMode));
                directBuckets.AddRange(thirdCandidates.Take(bestThirds));
            }

            for (var i = 0; i < directBuckets.Count; i++)
            {
                var item = directBuckets[i];
                activeSeeds.Add(new PlayoffPreviewSeedResponse(
                    i + 1,
                    item.Row.TeamId,
                    item.Row.TeamName,
                    $"{item.RankInGroup}° {item.GroupName}"));
            }
        }

        return activeSeeds;
    }

    private static List<MutableStanding> SortWithHeadToHead(
        List<MutableStanding> items,
        Tournament tournament,
        bool isSetsMode,
        List<TournamentMatch> finishedMatches,
        Dictionary<Guid, List<TournamentMatchSet>> setsByMatch,
        Dictionary<Guid, Guid?> replacementMap)
    {
        var primaryGrouped = items
            .GroupBy(r => isSetsMode
                ? (r.Points, r.SetsDiff, r.SetsFor, r.GoalDiff, r.GoalsFor)
                : (r.Points, r.GoalDiff, r.GoalsFor, 0, 0))
            .OrderByDescending(g => g.Key.Item1)
            .ThenByDescending(g => g.Key.Item2)
            .ThenByDescending(g => g.Key.Item3)
            .ThenByDescending(g => g.Key.Item4)
            .ThenByDescending(g => g.Key.Item5);

        var finalOrder = new List<MutableStanding>(items.Count);
        foreach (var group in primaryGrouped)
        {
            var tied = group.ToList();
            if (tied.Count <= 1)
            {
                finalOrder.AddRange(tied);
                continue;
            }

            var tiedIds = tied.Select(t => t.TeamId).ToHashSet();
            var miniTable = tied.ToDictionary(
                t => t.TeamId,
                t => new MutableStanding { TeamId = t.TeamId, TeamName = t.TeamName });

            foreach (var match in finishedMatches)
            {
                var homeId = ResolveEffectiveTeamId(match.HomeTeamId!.Value, replacementMap);
                var awayId = ResolveEffectiveTeamId(match.AwayTeamId!.Value, replacementMap);
                if (tiedIds.Contains(homeId) && tiedIds.Contains(awayId))
                {
                    ApplyMatchToStandings(tournament, isSetsMode, match, setsByMatch, miniTable[homeId], miniTable[awayId]);
                }
            }

            tied.Sort((a, b) =>
            {
                var ma = miniTable[a.TeamId];
                var mb = miniTable[b.TeamId];

                var cmp = mb.Points.CompareTo(ma.Points);
                if (cmp != 0) return cmp;

                if (isSetsMode)
                {
                    cmp = mb.SetsDiff.CompareTo(ma.SetsDiff);
                    if (cmp != 0) return cmp;
                    cmp = mb.SetsFor.CompareTo(ma.SetsFor);
                    if (cmp != 0) return cmp;
                }

                cmp = mb.GoalDiff.CompareTo(ma.GoalDiff);
                if (cmp != 0) return cmp;

                cmp = mb.GoalsFor.CompareTo(ma.GoalsFor);
                if (cmp != 0) return cmp;

                // Fair play: menos tarjetas rojas, luego menos amarillas.
                cmp = a.RedCards.CompareTo(b.RedCards);
                if (cmp != 0) return cmp;

                cmp = a.YellowCards.CompareTo(b.YellowCards);
                if (cmp != 0) return cmp;

                return string.Compare(a.TeamName, b.TeamName, StringComparison.OrdinalIgnoreCase);
            });

            finalOrder.AddRange(tied);
        }

        return finalOrder;
    }

    private static void ApplyMatchToStandings(
        Tournament tournament,
        bool isSetsMode,
        TournamentMatch match,
        Dictionary<Guid, List<TournamentMatchSet>> setsByMatch,
        MutableStanding home,
        MutableStanding away)
    {
        var hs = match.HomeScore ?? 0;
        var @as = match.AwayScore ?? 0;

        home.Played++;
        away.Played++;

        if (isSetsMode)
        {
            home.SetsFor += hs;
            home.SetsAgainst += @as;
            away.SetsFor += @as;
            away.SetsAgainst += hs;

            if (setsByMatch.TryGetValue(match.Id, out var matchSets))
            {
                foreach (var s in matchSets)
                {
                    home.GoalsFor += s.HomeGames;
                    home.GoalsAgainst += s.AwayGames;
                    away.GoalsFor += s.AwayGames;
                    away.GoalsAgainst += s.HomeGames;
                }
            }
        }
        else
        {
            home.GoalsFor += hs;
            home.GoalsAgainst += @as;
            away.GoalsFor += @as;
            away.GoalsAgainst += hs;
        }

        if (match.Status == "walkover")
        {
            if (match.WalkoverWinnerSide == "home")
            {
                home.Won++;
                home.Points += tournament.PointsWin;
                away.Lost++;
                away.Points += tournament.PointsLoss;
            }
            else
            {
                away.Won++;
                away.Points += tournament.PointsWin;
                home.Lost++;
                home.Points += tournament.PointsLoss;
            }
            return;
        }

        if (hs > @as)
        {
            home.Won++;
            home.Points += tournament.PointsWin;
            away.Lost++;
            away.Points += tournament.PointsLoss;
        }
        else if (@as > hs)
        {
            away.Won++;
            away.Points += tournament.PointsWin;
            home.Lost++;
            home.Points += tournament.PointsLoss;
        }
        else
        {
            home.Drawn++;
            away.Drawn++;
            home.Points += tournament.PointsDraw;
            away.Points += tournament.PointsDraw;
        }
    }

    private static int CompareNormalized(StandingRowResponse a, StandingRowResponse b, bool isSetsMode)
    {
        var ppgA = a.Played > 0 ? (double)a.Points / a.Played : 0d;
        var ppgB = b.Played > 0 ? (double)b.Points / b.Played : 0d;
        var cmp = ppgB.CompareTo(ppgA);
        if (cmp != 0) return cmp;

        if (isSetsMode)
        {
            var sdA = a.Played > 0 ? (double)a.SetsDifference / a.Played : 0d;
            var sdB = b.Played > 0 ? (double)b.SetsDifference / b.Played : 0d;
            cmp = sdB.CompareTo(sdA);
            if (cmp != 0) return cmp;
        }

        var gdA = a.Played > 0 ? (double)a.GoalDifference / a.Played : 0d;
        var gdB = b.Played > 0 ? (double)b.GoalDifference / b.Played : 0d;
        cmp = gdB.CompareTo(gdA);
        if (cmp != 0) return cmp;

        cmp = b.GoalsFor.CompareTo(a.GoalsFor);
        if (cmp != 0) return cmp;

        cmp = a.RedCards.CompareTo(b.RedCards);
        if (cmp != 0) return cmp;

        cmp = a.YellowCards.CompareTo(b.YellowCards);
        if (cmp != 0) return cmp;

        return string.Compare(a.TeamName, b.TeamName, StringComparison.OrdinalIgnoreCase);
    }
}
