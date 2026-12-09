using MultiSport.Api.Features.Tournaments.Models.Dtos;
using MultiSport.Api.Features.Tournaments.Models.Entities;
using MultiSport.Api.Features.Tournaments.Services;
using Xunit;

namespace MultiSport.Tests.Tournaments;

public sealed class FixtureGeneratorEngineTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid UserId = Guid.NewGuid();

    [Fact]
    public void GenerateRoundRobin_WithEvenTeams_ProducesBalancedRoundsWithoutByes()
    {
        var tournamentId = Guid.NewGuid();
        var stageId = Guid.NewGuid();
        var teams = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()).ToList();

        var matches = FixtureGeneratorEngine.GenerateRoundRobin(
            tournamentId,
            stageId,
            null,
            teams,
            isHomeAndAway: false,
            Now,
            UserId,
            new Random(42));

        Assert.Equal(15, matches.Count); // 6 * 5 / 2
        Assert.DoesNotContain(matches, m => m.IsBye);
        Assert.Equal(5, matches.Select(m => m.RoundNumber).Distinct().Count());

        // Cada equipo juega exactamente una vez por fecha.
        foreach (var roundGroup in matches.GroupBy(m => m.RoundNumber))
        {
            var appearing = roundGroup.SelectMany(m => new[] { m.HomeTeamId!.Value, m.AwayTeamId!.Value }).ToList();
            Assert.Equal(6, appearing.Distinct().Count());
        }

        // Todos los pares únicos se enfrentan exactamente una vez.
        var pairs = matches
            .Select(m => m.HomeTeamId!.Value.CompareTo(m.AwayTeamId!.Value) < 0
                ? (m.HomeTeamId.Value, m.AwayTeamId.Value)
                : (m.AwayTeamId.Value, m.HomeTeamId.Value))
            .ToHashSet();
        Assert.Equal(15, pairs.Count);
    }

    [Fact]
    public void GenerateRoundRobin_WithOddTeamsAndHomeAndAway_AssignsExactlyOneByePerRoundAndReversesSecondLeg()
    {
        var tournamentId = Guid.NewGuid();
        var stageId = Guid.NewGuid();
        var teams = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToList();

        var matches = FixtureGeneratorEngine.GenerateRoundRobin(
            tournamentId,
            stageId,
            null,
            teams,
            isHomeAndAway: true,
            Now,
            UserId,
            new Random(7));

        Assert.Equal(10, matches.Select(m => m.RoundNumber).Distinct().Count());
        Assert.All(matches.GroupBy(m => m.RoundNumber), g => Assert.Equal(1, g.Count(m => m.IsBye)));

        var playable = matches.Where(m => !m.IsBye).ToList();
        Assert.Equal(20, playable.Count); // 5 * 4
        Assert.Equal(10, playable.Count(m => m.LegNumber == 1));
        Assert.Equal(10, playable.Count(m => m.LegNumber == 2));
    }

    [Fact]
    public void GenerateKnockoutBracket_WithSixTeamsAndThirdPlace_PropagatesTwoByesToSemifinals()
    {
        var tournamentId = Guid.NewGuid();
        var stageId = Guid.NewGuid();
        var seeded = Enumerable.Range(1, 6)
            .Select(s => new SeededTeamEntry(s, Guid.NewGuid(), $"Equipo {s}"))
            .ToList();

        var matches = FixtureGeneratorEngine.GenerateKnockoutBracket(
            tournamentId,
            stageId,
            seeded,
            isHomeAndAway: false,
            hasThirdPlaceMatch: true,
            Now,
            UserId);

        var qf = matches.Where(m => m.RoundNumber == 1).ToList();
        var sf = matches.Where(m => m.RoundNumber == 2).ToList();
        var finals = matches.Where(m => m.RoundNumber == 3).ToList();

        Assert.Equal(4, qf.Count);
        Assert.Equal(2, qf.Count(m => m.IsBye));
        Assert.Equal(2, sf.Count);
        Assert.Equal(2, finals.Count); // Final + Tercer Puesto
        Assert.Contains(finals, m => m.RoundLabel == "Final");
        Assert.Contains(finals, m => m.RoundLabel == "Tercer Puesto");

        // Seeds 1 y 2 deben haber avanzado automáticamente a semifinales por BYE.
        var semiTeamIds = sf.SelectMany(m => new[] { m.HomeTeamId, m.AwayTeamId }).Where(id => id.HasValue).ToHashSet();
        Assert.Contains(seeded[0].TeamId, semiTeamIds);
        Assert.Contains(seeded[1].TeamId, semiTeamIds);
    }

    [Fact]
    public void ResolveKnockoutTie_TwoLegsAggregateTied_UsesHigherSeedOrPenaltiesWithoutAwayGoals()
    {
        var teamA = Guid.NewGuid();
        var teamB = Guid.NewGuid();

        // Ida: A 2 - 1 B | Vuelta: B 1 - 0 A (global 2-2; A no avanza por gol visitante porque no existe).
        var leg1 = new TournamentMatch
        {
            LegNumber = 1,
            HomeTeamId = teamA,
            AwayTeamId = teamB,
            HomeSeed = 1,
            AwaySeed = 4,
            HomeScore = 2,
            AwayScore = 1,
            Status = "completed"
        };
        var leg2 = new TournamentMatch
        {
            LegNumber = 2,
            HomeTeamId = teamB,
            AwayTeamId = teamA,
            HomeSeed = 4,
            AwaySeed = 1,
            HomeScore = 1,
            AwayScore = 0,
            Status = "completed"
        };

        var needsPenalties = FixtureGeneratorEngine.ResolveKnockoutTie([leg1, leg2], "penalties");
        Assert.False(needsPenalties.IsResolved);
        Assert.NotNull(needsPenalties.ErrorMessage);

        var byAdvantage = FixtureGeneratorEngine.ResolveKnockoutTie([leg1, leg2], "higher_seed_advantage");
        Assert.True(byAdvantage.IsResolved);
        Assert.Equal(teamA, byAdvantage.WinnerTeamId);

        leg2.HomePenaltyScore = 5;
        leg2.AwayPenaltyScore = 4;
        var byPenalties = FixtureGeneratorEngine.ResolveKnockoutTie([leg1, leg2], "penalties");
        Assert.True(byPenalties.IsResolved);
        Assert.Equal(teamB, byPenalties.WinnerTeamId);
    }

    [Fact]
    public void BuildManualMatchWarnings_FlagsDoubleRoundAndDuplicatePair()
    {
        var teamA = Guid.NewGuid();
        var teamB = Guid.NewGuid();
        var stageId = Guid.NewGuid();
        var existing = new List<TournamentMatch>
        {
            new()
            {
                Id = Guid.NewGuid(),
                StageId = stageId,
                RoundNumber = 1,
                LegNumber = 1,
                HomeTeamId = teamA,
                AwayTeamId = teamB,
                Status = "unscheduled"
            }
        };

        var warnings = FixtureGeneratorEngine.BuildManualMatchWarnings(
            existing,
            new UpsertManualMatchRequest(null, stageId, null, 1, "Fecha 1", teamB, teamA, 1));

        Assert.Contains(warnings, w => w.Code == "TEAM_DOUBLE_ROUND_HOME");
        Assert.Contains(warnings, w => w.Code == "TEAM_DOUBLE_ROUND_AWAY");
        Assert.Contains(warnings, w => w.Code == "DUPLICATE_PAIRING");
    }
}
