using MultiSport.Api.Features.Tournaments.Models.Entities;
using MultiSport.Api.Features.Tournaments.Services;
using Xunit;

namespace MultiSport.Tests.Tournaments;

public sealed class StandingsCalculatorTests
{
    [Fact]
    public void CalculateTable_GoalsMode_BreaksTieUsingHeadToHeadThenFairPlay()
    {
        var tournament = new Tournament
        {
            Id = Guid.NewGuid(),
            ScoringMode = "goals_points",
            PointsWin = 3,
            PointsDraw = 1,
            PointsLoss = 0
        };

        var teamA = new TournamentTeam { Id = Guid.NewGuid(), Name = "Alpha", Status = "active" };
        var teamB = new TournamentTeam { Id = Guid.NewGuid(), Name = "Beta", Status = "active" };
        var teamC = new TournamentTeam { Id = Guid.NewGuid(), Name = "Gamma", Status = "active" };

        // Alpha y Beta terminan ambos con 3 pts, DG 0, GF 2; pero Beta le ganó 2-1 a Alpha.
        var matches = new List<TournamentMatch>
        {
            new() { Id = Guid.NewGuid(), HomeTeamId = teamA.Id, AwayTeamId = teamB.Id, HomeScore = 1, AwayScore = 2, Status = "completed" },
            new() { Id = Guid.NewGuid(), HomeTeamId = teamA.Id, AwayTeamId = teamC.Id, HomeScore = 1, AwayScore = 0, Status = "completed" },
            new() { Id = Guid.NewGuid(), HomeTeamId = teamB.Id, AwayTeamId = teamC.Id, HomeScore = 0, AwayScore = 1, Status = "completed" }
        };

        // Los 3 equipos empatan en 3 pts, DG 0, GF 2 y 3 pts entre sí; Gamma recibe una roja y queda último.
        var events = new List<TournamentMatchEvent>
        {
            new() { MatchId = matches[2].Id, TeamId = teamC.Id, EventType = "red_card", Quantity = 1 },
            new() { MatchId = matches[0].Id, TeamId = teamA.Id, EventType = "yellow_card", Quantity = 2 }
        };

        var table = StandingsCalculator.CalculateTable(
            tournament,
            [teamA, teamB, teamC],
            [teamA, teamB, teamC],
            matches,
            Array.Empty<TournamentMatchSet>(),
            events);

        Assert.Equal(teamB.Id, table[0].TeamId);
        Assert.Equal(teamA.Id, table[1].TeamId);
        Assert.Equal(teamC.Id, table[2].TeamId);
    }

    [Fact]
    public void CalculateTable_SetsMode_CalculatesSetsAndGamesDifference()
    {
        var tournament = new Tournament
        {
            Id = Guid.NewGuid(),
            ScoringMode = "sets_games",
            PointsWin = 2,
            PointsDraw = 0,
            PointsLoss = 0
        };

        var pair1 = new TournamentTeam { Id = Guid.NewGuid(), Name = "Pareja 1", Status = "active" };
        var pair2 = new TournamentTeam { Id = Guid.NewGuid(), Name = "Pareja 2", Status = "active" };
        var matchId = Guid.NewGuid();

        var matches = new List<TournamentMatch>
        {
            new() { Id = matchId, HomeTeamId = pair1.Id, AwayTeamId = pair2.Id, HomeScore = 2, AwayScore = 1, Status = "completed" }
        };

        var sets = new List<TournamentMatchSet>
        {
            new() { MatchId = matchId, SetNumber = 1, HomeGames = 6, AwayGames = 4 },
            new() { MatchId = matchId, SetNumber = 2, HomeGames = 3, AwayGames = 6 },
            new() { MatchId = matchId, SetNumber = 3, HomeGames = 6, AwayGames = 2 }
        };

        var table = StandingsCalculator.CalculateTable(
            tournament,
            [pair1, pair2],
            [pair1, pair2],
            matches,
            sets,
            Array.Empty<TournamentMatchEvent>());

        Assert.Equal(2, table[0].SetsFor);
        Assert.Equal(1, table[0].SetsAgainst);
        Assert.Equal(15, table[0].GoalsFor);   // games ganados
        Assert.Equal(12, table[0].GoalsAgainst); // games perdidos
        Assert.Equal(3, table[0].GoalDifference);
    }

    [Fact]
    public void CalculateTable_ReplacedTeam_ReplacementInheritsCompletedMatchPoints()
    {
        var tournament = new Tournament
        {
            Id = Guid.NewGuid(),
            ScoringMode = "goals_points",
            PointsWin = 3,
            PointsDraw = 1,
            PointsLoss = 0
        };

        var replacementId = Guid.NewGuid();
        var oldTeam = new TournamentTeam { Id = Guid.NewGuid(), Name = "Saliente FC", Status = "replaced", ReplacedByTeamId = replacementId };
        var newTeam = new TournamentTeam { Id = replacementId, Name = "Entrante FC", Status = "active" };
        var rival = new TournamentTeam { Id = Guid.NewGuid(), Name = "Rival FC", Status = "active" };

        var matches = new List<TournamentMatch>
        {
            new() { Id = Guid.NewGuid(), HomeTeamId = oldTeam.Id, AwayTeamId = rival.Id, HomeScore = 3, AwayScore = 1, Status = "completed" }
        };

        var table = StandingsCalculator.CalculateTable(
            tournament,
            [oldTeam, newTeam, rival],
            [oldTeam, newTeam, rival],
            matches,
            Array.Empty<TournamentMatchSet>(),
            Array.Empty<TournamentMatchEvent>());

        Assert.Equal(2, table.Count);
        Assert.Equal(newTeam.Id, table[0].TeamId);
        Assert.Equal(3, table[0].Points);
        Assert.Equal(2, table[0].GoalDifference);
    }
}
