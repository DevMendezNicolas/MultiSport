using MultiSport.Api.Features.Tournaments.Models.Dtos;
using MultiSport.Api.Features.Tournaments.Models.Entities;
using MultiSport.Api.Features.Tournaments.Validators;
using Xunit;

namespace MultiSport.Tests.Tournaments;

public sealed class TeamAndPlayerReuseTests
{
    [Theory]
    [InlineData("35100001", "35100001", true)]
    [InlineData("35.100.001", "35100001", true)]
    [InlineData(" 35 100 001 ", "35100001", true)]
    [InlineData("35-100-001", "35100001", true)]
    [InlineData("1234567", "1234567", false)]
    [InlineData("123456789", "123456789", false)]
    [InlineData("Q214421", "Q214421", false)]
    [InlineData("3510000A", "3510000A", false)]
    [InlineData("", "", false)]
    public void NormalizeAndValidateStrictDni_EnforcesExactly8NumericDigits(
        string raw,
        string expectedNormalized,
        bool expectedValid)
    {
        Assert.Equal(expectedNormalized, TournamentConstants.NormalizeDni(raw));
        Assert.Equal(expectedValid, TournamentConstants.IsValidStrictDni(raw));
    }

    [Fact]
    public void CreatePlayerValidator_NewPlayerWithValid8DigitDni_Passes()
    {
        var validator = new CreateTournamentPlayerRequestValidator();
        var request = new CreateTournamentPlayerRequest("Juan Pérez", "35.100.001", "+5491112345678", 10, true, null);

        var result = validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("1234567")]
    [InlineData("332432432")]
    [InlineData("Q214421")]
    [InlineData("AB123456")]
    public void CreatePlayerValidator_NewPlayerWithInvalidDni_Fails(string invalidDni)
    {
        var validator = new CreateTournamentPlayerRequestValidator();
        var request = new CreateTournamentPlayerRequest("Juan Pérez", invalidDni, null, 10, false, null);

        var result = validator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateTournamentPlayerRequest.DocumentNumber));
    }

    [Fact]
    public void CreatePlayerValidator_ExistingLinkedLegacyPlayer_PreservesCompatibility()
    {
        var validator = new CreateTournamentPlayerRequestValidator();
        var request = new CreateTournamentPlayerRequest("Jugador Histórico", "Q214421", null, 7, false, Guid.NewGuid());

        var result = validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void UpsertPlayerValidator_ExistingTournamentPlayerWithLegacyDni_PassesValidatorForServiceCheck()
    {
        var validator = new UpsertTournamentPlayerRequestValidator();
        var request = new UpsertTournamentPlayerRequest(
            Id: Guid.NewGuid(),
            FullName: "Jugador Histórico",
            DocumentNumber: "Q214421",
            Phone: null,
            JerseyNumber: 9,
            IsCaptain: false,
            IsActive: true,
            PlayerId: Guid.NewGuid());

        var result = validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void UpsertPlayerValidator_NewPlayerWithoutIdsAndInvalidDni_Fails()
    {
        var validator = new UpsertTournamentPlayerRequestValidator();
        var request = new UpsertTournamentPlayerRequest(
            Id: null,
            FullName: "Nuevo Jugador",
            DocumentNumber: "12345",
            Phone: null,
            JerseyNumber: 9,
            IsCaptain: false,
            IsActive: true,
            PlayerId: null);

        var result = validator.Validate(request);

        Assert.False(result.IsValid);
    }
}
