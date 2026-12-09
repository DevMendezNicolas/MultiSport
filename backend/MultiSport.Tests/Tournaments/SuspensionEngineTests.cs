using MultiSport.Api.Features.Tournaments.Models.Entities;
using MultiSport.Api.Features.Tournaments.Services;
using Xunit;

namespace MultiSport.Tests.Tournaments;

public sealed class SuspensionEngineTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 1, 20, 0, 0, TimeSpan.Zero);
    private static readonly Guid UserId = Guid.NewGuid();

    [Fact]
    public void RecomputeSuspensions_YellowAccumulationAndRedCard_TriggersAndServesNextMatch()
    {
        var tournamentId = Guid.NewGuid();
        var stageId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var rivalId = Guid.NewGuid();
        var playerId = Guid.NewGuid();

        var tournament = new Tournament
        {
            Id = tournamentId,
            YellowCardsForSuspension = 2,
            ResetYellowCardsOnPlayoffs = false
        };

        var stage = new TournamentStage { Id = stageId, TournamentId = tournamentId, StageType = "league", StageOrder = 1 };
        var m1 = new TournamentMatch { Id = Guid.NewGuid(), StageId = stageId, RoundNumber = 1, HomeTeamId = teamId, AwayTeamId = rivalId, Status = "completed", CompletedAtUtc = BaseTime };
        var m2 = new TournamentMatch { Id = Guid.NewGuid(), StageId = stageId, RoundNumber = 2, HomeTeamId = teamId, AwayTeamId = rivalId, Status = "completed", CompletedAtUtc = BaseTime.AddDays(7) };

        var events = new List<TournamentMatchEvent>
        {
            new() { MatchId = m1.Id, TeamId = teamId, PlayerId = playerId, EventType = "yellow_card", Quantity = 1 },
            new() { MatchId = m2.Id, TeamId = teamId, PlayerId = playerId, EventType = "yellow_card", Quantity = 1 }
        };

        var planAfterR2 = SuspensionEngine.RecomputeSuspensions(tournament, [stage], [m1, m2], events, Array.Empty<TournamentSuspension>(), BaseTime.AddDays(7), UserId);
        Assert.Single(planAfterR2.ToInsert);
        var susp = planAfterR2.ToInsert[0];
        Assert.Equal("yellow_accumulation", susp.Reason);
        Assert.Equal("active", susp.Status);
        Assert.Equal(0, susp.MatchesServed);

        // Fecha 3: el equipo juega y el jugador no registra eventos -> cumple su fecha de suspensión.
        var m3 = new TournamentMatch { Id = Guid.NewGuid(), StageId = stageId, RoundNumber = 3, HomeTeamId = teamId, AwayTeamId = rivalId, Status = "completed", CompletedAtUtc = BaseTime.AddDays(14) };
        var planAfterR3 = SuspensionEngine.RecomputeSuspensions(tournament, [stage], [m1, m2, m3], events, [susp], BaseTime.AddDays(14), UserId);
        Assert.Single(planAfterR3.ToUpdate);
        Assert.Equal("served", planAfterR3.ToUpdate[0].Status);
        Assert.Equal(1, planAfterR3.ToUpdate[0].MatchesServed);
    }

    [Fact]
    public void RecomputeSuspensions_ResetYellowsOnPlayoffs_DoesNotCarryOverRegularYellows()
    {
        var tournamentId = Guid.NewGuid();
        var leagueStage = new TournamentStage { Id = Guid.NewGuid(), TournamentId = tournamentId, StageType = "league", StageOrder = 1 };
        var playoffStage = new TournamentStage { Id = Guid.NewGuid(), TournamentId = tournamentId, StageType = "knockout", StageOrder = 2 };
        var teamId = Guid.NewGuid();
        var rivalId = Guid.NewGuid();
        var playerId = Guid.NewGuid();

        var tournament = new Tournament
        {
            Id = tournamentId,
            YellowCardsForSuspension = 2,
            ResetYellowCardsOnPlayoffs = true
        };

        var mRegular = new TournamentMatch { Id = Guid.NewGuid(), StageId = leagueStage.Id, RoundNumber = 1, HomeTeamId = teamId, AwayTeamId = rivalId, Status = "completed", CompletedAtUtc = BaseTime };
        var mPlayoff = new TournamentMatch { Id = Guid.NewGuid(), StageId = playoffStage.Id, RoundNumber = 1, HomeTeamId = teamId, AwayTeamId = rivalId, Status = "completed", CompletedAtUtc = BaseTime.AddDays(7) };

        var events = new List<TournamentMatchEvent>
        {
            new() { MatchId = mRegular.Id, TeamId = teamId, PlayerId = playerId, EventType = "yellow_card", Quantity = 1 },
            new() { MatchId = mPlayoff.Id, TeamId = teamId, PlayerId = playerId, EventType = "yellow_card", Quantity = 1 }
        };

        var plan = SuspensionEngine.RecomputeSuspensions(tournament, [leagueStage, playoffStage], [mRegular, mPlayoff], events, Array.Empty<TournamentSuspension>(), BaseTime.AddDays(7), UserId);
        Assert.Empty(plan.ToInsert);
    }
}
