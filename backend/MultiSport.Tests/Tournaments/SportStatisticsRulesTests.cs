using MultiSport.Api.Features.Tournaments.Models.Entities;
using Xunit;

namespace MultiSport.Tests.Tournaments;

public sealed class SportStatisticsRulesTests
{
    [Theory]
    [InlineData("Futbol 5")]
    [InlineData("Fútbol 11")]
    [InlineData("Futsal")]
    public void Football_AllowsGoalsAndCards_AndRejectsPoint(string sportName)
    {
        var allowed = TournamentConstants.GetAllowedEventTypesForSport(sportName);

        Assert.Equal(4, allowed.Count);
        Assert.Contains("goal", allowed);
        Assert.Contains("own_goal", allowed);
        Assert.Contains("yellow_card", allowed);
        Assert.Contains("red_card", allowed);
        Assert.DoesNotContain("point", allowed);

        Assert.True(TournamentConstants.IsEventTypeAllowedForSport(sportName, "goal"));
        Assert.True(TournamentConstants.IsEventTypeAllowedForSport(sportName, "own_goal"));
        Assert.True(TournamentConstants.IsEventTypeAllowedForSport(sportName, "yellow_card"));
        Assert.True(TournamentConstants.IsEventTypeAllowedForSport(sportName, "red_card"));
        Assert.False(TournamentConstants.IsEventTypeAllowedForSport(sportName, "point"));
    }

    [Theory]
    [InlineData("Voley")]
    [InlineData("Vóley")]
    [InlineData("Volley")]
    public void Volleyball_AllowsOnlyPoint_AndRejectsFootballEvents(string sportName)
    {
        var allowed = TournamentConstants.GetAllowedEventTypesForSport(sportName);

        Assert.Single(allowed);
        Assert.Contains("point", allowed);

        Assert.True(TournamentConstants.IsEventTypeAllowedForSport(sportName, "point"));
        Assert.False(TournamentConstants.IsEventTypeAllowedForSport(sportName, "goal"));
        Assert.False(TournamentConstants.IsEventTypeAllowedForSport(sportName, "own_goal"));
        Assert.False(TournamentConstants.IsEventTypeAllowedForSport(sportName, "yellow_card"));
        Assert.False(TournamentConstants.IsEventTypeAllowedForSport(sportName, "red_card"));
    }

    [Theory]
    [InlineData("Basket")]
    [InlineData("Padel")]
    [InlineData("Tenis")]
    public void PointBasedSports_AllowOnlyPoint(string sportName)
    {
        var allowed = TournamentConstants.GetAllowedEventTypesForSport(sportName);

        Assert.Single(allowed);
        Assert.Equal("point", allowed[0]);
        Assert.False(TournamentConstants.IsEventTypeAllowedForSport(sportName, "goal"));
        Assert.False(TournamentConstants.IsEventTypeAllowedForSport(sportName, "yellow_card"));
    }

    [Fact]
    public void Handball_AllowsGoalsAndCards_AndRejectsPoint()
    {
        var allowed = TournamentConstants.GetAllowedEventTypesForSport("Handball");

        Assert.Equal(4, allowed.Count);
        Assert.True(TournamentConstants.IsEventTypeAllowedForSport("Handball", "goal"));
        Assert.True(TournamentConstants.IsEventTypeAllowedForSport("Handball", "red_card"));
        Assert.False(TournamentConstants.IsEventTypeAllowedForSport("Handball", "point"));
    }

    [Fact]
    public void Hockey_AllowsGoalsAndCards_AndRejectsPoint()
    {
        var allowed = TournamentConstants.GetAllowedEventTypesForSport("Hockey");

        Assert.Equal(4, allowed.Count);
        Assert.True(TournamentConstants.IsEventTypeAllowedForSport("Hockey", "goal"));
        Assert.True(TournamentConstants.IsEventTypeAllowedForSport("Hockey", "yellow_card"));
        Assert.True(TournamentConstants.IsEventTypeAllowedForSport("Hockey", "red_card"));
        Assert.False(TournamentConstants.IsEventTypeAllowedForSport("Hockey", "point"));
    }

    [Fact]
    public void UndefinedSport_DoesNotSilentlyReuseFootballEvents()
    {
        var allowed = TournamentConstants.GetAllowedEventTypesForSport("Ajedrez");

        Assert.Empty(allowed);
        Assert.False(TournamentConstants.IsEventTypeAllowedForSport("Ajedrez", "goal"));
        Assert.False(TournamentConstants.IsEventTypeAllowedForSport("Ajedrez", "point"));
    }
}
