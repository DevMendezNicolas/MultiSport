using Dapper;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Courts.Models.Dtos;
using MultiSport.Api.Features.Courts.Repositories;
using MultiSport.Api.Features.Courts.Services;
using MultiSport.Api.Features.Sports.Models.Dtos;
using MultiSport.Api.Features.Sports.Repositories;
using MultiSport.Api.Features.Sports.Services;
using MultiSport.Api.Features.Tournaments.Models.Dtos;
using MultiSport.Api.Features.Tournaments.Repositories;
using MultiSport.Api.Features.Tournaments.Services;
using MultiSport.Tests.Infrastructure;
using Xunit;

namespace MultiSport.Tests.Sports;

public sealed class ComplexSportsIntegrationTests : IAsyncLifetime
{
    private IDbConnectionFactory _factory = null!;
    private ISportService _sportService = null!;
    private ICourtService _courtService = null!;
    private ITournamentService _tournamentService = null!;

    private Guid _complexA;
    private Guid _complexB;
    private readonly Guid _userA = Guid.NewGuid();
    private readonly Guid _userB = Guid.NewGuid();

    public async Task InitializeAsync()
    {
        _factory = PostgresTestEnvironment.CreateConnectionFactory();
        _sportService = new SportService(new SportRepository(_factory), NullLogger<SportService>.Instance);
        _courtService = new CourtService(new CourtRepository(_factory), NullLogger<CourtService>.Instance);
        _tournamentService = new TournamentService(new TournamentRepository(_factory), NullLogger<TournamentService>.Instance);

        _complexA = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, $"SportsA-{Guid.NewGuid():N}");
        _complexB = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, $"SportsB-{Guid.NewGuid():N}");
    }

    public async Task DisposeAsync()
    {
        if (_complexA != Guid.Empty)
        {
            await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, _complexA);
        }
        if (_complexB != Guid.Empty)
        {
            await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, _complexB);
        }
    }

    [Fact]
    public async Task CustomSport_IsIsolatedPerComplex_AndAllowsSameNameInDifferentComplexes()
    {
        var createA = await _sportService.CreateCustomSportAsync(
            _complexA, _userA, new CreateCustomSportRequest("Squash Indoor", 4), CancellationToken.None);
        var createdA = Assert.IsType<Created<ComplexSportItemResponse>>(createA.Result).Value!;

        // Complejo B NO debe ver el deporte propio de Complejo A
        var catalogB = await _sportService.GetCatalogAsync(_complexB, CancellationToken.None);
        Assert.DoesNotContain(catalogB.Value!.EnabledSports, s => s.Id == createdA.Id);

        var courtSportsB = await _courtService.GetAvailableSportsAsync(_complexB, CancellationToken.None);
        Assert.DoesNotContain(courtSportsB, s => s.Id == createdA.Id);

        // Complejo B NO puede crear cancha ni torneo usando el sportId propio de Complejo A
        var invalidCourtB = await _courtService.CreateCourtAsync(
            _complexB,
            _userB,
            new CreateCourtRequest(
                "Cancha Cruzada",
                "Cemento",
                true,
                true,
                15000m,
                60,
                [createdA.Id],
                [new CourtPricingTierDto(1, new TimeOnly(8, 0), new TimeOnly(22, 0), 15000m, 60)]),
            CancellationToken.None);
        Assert.IsType<ValidationProblem>(invalidCourtB.Result);

        var invalidTournamentB = await _tournamentService.CreateAsync(
            _complexB,
            _userB,
            BuildTournamentRequest(createdA.Id, "Torneo Cruzado"),
            CancellationToken.None);
        Assert.IsType<BadRequest<ProblemDetails>>(invalidTournamentB.Result);

        // Complejo B SÍ puede crear su propio deporte con el mismo nombre
        var createB = await _sportService.CreateCustomSportAsync(
            _complexB, _userB, new CreateCustomSportRequest("Squash Indoor", 2), CancellationToken.None);
        var createdB = Assert.IsType<Created<ComplexSportItemResponse>>(createB.Result).Value!;
        Assert.NotEqual(createdA.Id, createdB.Id);

        // Duplicado dentro del mismo complejo A se rechaza con 409 Conflict
        var duplicateA = await _sportService.CreateCustomSportAsync(
            _complexA, _userA, new CreateCustomSportRequest("squash indoor", 4), CancellationToken.None);
        Assert.IsType<Conflict<ProblemDetails>>(duplicateA.Result);
    }

    [Fact]
    public async Task DisablingBaseSport_BlocksWhenInActiveUse_AndGuidesReactivationOnDuplicateName()
    {
        var catalogA = (await _sportService.GetCatalogAsync(_complexA, CancellationToken.None)).Value!;
        var handball = catalogA.EnabledSports.First(s => !s.IsCustom && s.Name == "Handball");

        // Deshabilitar Handball en Complejo A sin uso activo -> OK, y Complejo B sigue viéndolo
        var disableOk = await _sportService.DisableBaseSportAsync(_complexA, handball.Id, _userA, CancellationToken.None);
        Assert.IsType<Ok<ComplexSportItemResponse>>(disableOk.Result);

        var sportsA = await _courtService.GetAvailableSportsAsync(_complexA, CancellationToken.None);
        Assert.DoesNotContain(sportsA, s => s.Id == handball.Id);

        var sportsB = await _courtService.GetAvailableSportsAsync(_complexB, CancellationToken.None);
        Assert.Contains(sportsB, s => s.Id == handball.Id);

        // Intentar crear un custom llamado "Handball" sugiere reactivar el base
        var conflictBase = await _sportService.CreateCustomSportAsync(
            _complexA, _userA, new CreateCustomSportRequest("Handball", 14), CancellationToken.None);
        var conflictDetails = Assert.IsType<Conflict<ProblemDetails>>(conflictBase.Result).Value!;
        Assert.Contains("habilitarlo directamente", conflictDetails.Detail, StringComparison.OrdinalIgnoreCase);

        // Rehabilitar Handball en Complejo A
        var enableOk = await _sportService.EnableBaseSportAsync(_complexA, handball.Id, _userA, CancellationToken.None);
        Assert.IsType<Ok<ComplexSportItemResponse>>(enableOk.Result);

        // Asignar Handball a una cancha vigente -> bloquea deshabilitar
        var courtRes = await _courtService.CreateCourtAsync(
            _complexA,
            _userA,
            new CreateCourtRequest(
                "Cancha Handball",
                "Parquet",
                true,
                true,
                22000m,
                60,
                [handball.Id],
                [new CourtPricingTierDto(1, new TimeOnly(8, 0), new TimeOnly(22, 0), 22000m, 60)]),
            CancellationToken.None);
        var createdCourt = Assert.IsType<Created<CourtResponse>>(courtRes.Result).Value!;

        var disableBlocked = await _sportService.DisableBaseSportAsync(_complexA, handball.Id, _userA, CancellationToken.None);
        Assert.IsType<Conflict<ProblemDetails>>(disableBlocked.Result);

        // Soft delete de la cancha -> ahora sí permite deshabilitar Handball (ignora canchas eliminadas)
        var deleteCourtRes = await _courtService.DeleteCourtAsync(createdCourt.Id, _complexA, _userA, CancellationToken.None);
        Assert.IsType<NoContent>(deleteCourtRes.Result);

        var disableAfterCourtDelete = await _sportService.DisableBaseSportAsync(_complexA, handball.Id, _userA, CancellationToken.None);
        Assert.IsType<Ok<ComplexSportItemResponse>>(disableAfterCourtDelete.Result);
    }

    [Fact]
    public async Task CustomSport_EditAndDeleteLifecycle_RespectsActiveTournamentAndHistoricalRecords()
    {
        var createRes = await _sportService.CreateCustomSportAsync(
            _complexA, _userA, new CreateCustomSportRequest("Pickleball", 4), CancellationToken.None);
        var sport = Assert.IsType<Created<ComplexSportItemResponse>>(createRes.Result).Value!;

        // Editar nombre y maxPlayers
        var updateRes = await _sportService.UpdateCustomSportAsync(
            _complexA, sport.Id, new UpdateCustomSportRequest("Pickleball Dobles", 4), CancellationToken.None);
        var updated = Assert.IsType<Ok<ComplexSportItemResponse>>(updateRes.Result).Value!;
        Assert.Equal("Pickleball Dobles", updated.Name);

        // Crear torneo activo (draft) con este deporte propio -> bloquea eliminación
        var tournamentRes = await _tournamentService.CreateAsync(
            _complexA,
            _userA,
            BuildTournamentRequest(sport.Id, "Copa Pickleball"),
            CancellationToken.None);
        var createdTournament = Assert.IsType<Created<TournamentDetailResponse>>(tournamentRes.Result).Value!;

        var deleteBlocked = await _sportService.DeleteCustomSportAsync(_complexA, sport.Id, _userA, CancellationToken.None);
        Assert.IsType<Conflict<ProblemDetails>>(deleteBlocked.Result);

        // Cancelar el torneo -> ahora es histórico y permite dar de baja el deporte propio
        await _tournamentService.CancelAsync(
            createdTournament.Id,
            _complexA,
            _userA,
            new CancelTournamentRequest("Cancelado en prueba"),
            CancellationToken.None);

        var deleteOk = await _sportService.DeleteCustomSportAsync(_complexA, sport.Id, _userA, CancellationToken.None);
        Assert.IsType<NoContent>(deleteOk.Result);

        // El torneo histórico cancelado sigue resolviendo el nombre del deporte vía JOIN sports
        await using var conn = await _factory.CreateConnectionAsync();
        var historicalSportName = await conn.ExecuteScalarAsync<string>(
            "SELECT s.name FROM tournaments t JOIN sports s ON s.id = t.sport_id WHERE t.id = @Id;",
            new { Id = createdTournament.Id });
        Assert.Equal("Pickleball Dobles", historicalSportName);

        // Se puede volver a crear un deporte propio con el mismo nombre tras soft delete
        var recreateRes = await _sportService.CreateCustomSportAsync(
            _complexA, _userA, new CreateCustomSportRequest("Pickleball Dobles", 4), CancellationToken.None);
        Assert.IsType<Created<ComplexSportItemResponse>>(recreateRes.Result);
    }

    [Fact]
    public async Task BaseCatalog_IncludesFutsalNatacionHockey_HasNoAccentDuplicates_AndRejectsAccentedConflicts()
    {
        var catalogA = await _sportService.GetCatalogAsync(_complexA, CancellationToken.None);
        var enabledNames = catalogA.Value!.EnabledSports.Select(s => s.Name).ToList();

        Assert.Contains("Futbol 5", enabledNames);
        Assert.Contains("Futsal", enabledNames);
        Assert.Contains("Natacion", enabledNames);
        Assert.Contains("Hockey", enabledNames);
        Assert.DoesNotContain("Fútbol 5", enabledNames);

        // EnsureSportAsync con tilde debe resolver el UUID canónico de Futbol 5 sin duplicar
        var resolvedF5 = await PostgresTestEnvironment.EnsureSportAsync(_factory, "Fútbol 5");
        Assert.Equal(Guid.Parse("608029c8-745f-4841-8bbc-5cb413c92917"), resolvedF5);

        // Crear deportes propios con tilde sobre nombres base debe devolverse como 409 Conflict
        var conflictFutbol = await _sportService.CreateCustomSportAsync(
            _complexA, _userA, new CreateCustomSportRequest("Fútbol 5", 10), CancellationToken.None);
        Assert.IsType<Conflict<ProblemDetails>>(conflictFutbol.Result);

        var conflictNatacion = await _sportService.CreateCustomSportAsync(
            _complexA, _userA, new CreateCustomSportRequest("Natación", 1), CancellationToken.None);
        Assert.IsType<Conflict<ProblemDetails>>(conflictNatacion.Result);

        var conflictPadel = await _sportService.CreateCustomSportAsync(
            _complexA, _userA, new CreateCustomSportRequest("Pádel", 4), CancellationToken.None);
        Assert.IsType<Conflict<ProblemDetails>>(conflictPadel.Result);
    }

    private static CreateTournamentRequest BuildTournamentRequest(Guid sportId, string name) =>
        new(
            SportId: sportId,
            Name: name,
            Description: null,
            Format: "league",
            StartDate: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),
            EndDate: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)),
            MatchDurationMinutes: 60,
            IsHomeAndAway: false,
            HasThirdPlaceMatch: false,
            GroupCount: null,
            QualifiersPerGroup: null,
            BestThirdPlacesCount: 0,
            PlayoffQualifiersCount: null,
            PlayoffHomeAndAway: false,
            PlayoffAdvantageMode: "penalties",
            MinPlayersPerTeam: 2,
            MaxPlayersPerTeam: 6,
            PointsWin: 3,
            PointsDraw: 1,
            PointsLoss: 0,
            SetsToWin: null,
            YellowCardsForSuspension: 3,
            ResetYellowCardsOnPlayoffs: false,
            RegistrationFeePerTeam: 0m,
            MatchFeePerTeam: 0m,
            FixtureMode: "random");
}
