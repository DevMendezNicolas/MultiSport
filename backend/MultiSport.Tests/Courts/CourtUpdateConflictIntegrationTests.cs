using Dapper;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Bookings.Models.Dtos;
using MultiSport.Api.Features.Bookings.Repositories;
using MultiSport.Api.Features.Bookings.Services;
using MultiSport.Api.Features.Coupons.Repositories;
using MultiSport.Api.Features.Courts.Models.Dtos;
using MultiSport.Api.Features.Courts.Repositories;
using MultiSport.Api.Features.Courts.Services;
using MultiSport.Api.Features.Customers.Models.Dtos;
using MultiSport.Api.Features.Customers.Repositories;
using MultiSport.Api.Features.Customers.Services;
using MultiSport.Api.Features.Events.Models.Dtos;
using MultiSport.Api.Features.Events.Models.Entities;
using MultiSport.Api.Features.Events.Repositories;
using MultiSport.Api.Features.Events.Services;
using MultiSport.Api.Features.Tournaments.Models.Dtos;
using MultiSport.Api.Features.Tournaments.Repositories;
using MultiSport.Api.Features.Tournaments.Services;
using MultiSport.Tests.Infrastructure;
using Xunit;

namespace MultiSport.Tests.Courts;

public sealed class CourtUpdateConflictIntegrationTests : IAsyncLifetime
{
    private IDbConnectionFactory _factory = null!;
    private ICourtService _courtService = null!;
    private IBookingService _bookingService = null!;
    private IEventService _eventService = null!;
    private ICustomerService _customerService = null!;
    private ITournamentService _tournamentService = null!;

    private Guid _complexId;
    private Guid _futbolId;
    private Guid _padelId;
    private Guid _tenisId;
    private Guid _customerId;
    private readonly Guid _userId = Guid.NewGuid();

    public async Task InitializeAsync()
    {
        _factory = PostgresTestEnvironment.CreateConnectionFactory();
        var courtRepo = new CourtRepository(_factory);
        var couponRepo = new CouponRepository(_factory);
        var bookingRepo = new BookingRepository(_factory, couponRepo);
        var eventRepo = new EventRepository(_factory);
        var customerRepo = new CustomerRepository(_factory);
        var tournamentRepo = new TournamentRepository(_factory);

        _courtService = new CourtService(courtRepo, NullLogger<CourtService>.Instance);
        _bookingService = new BookingService(bookingRepo, NullLogger<BookingService>.Instance);
        _eventService = new EventService(eventRepo, NullLogger<EventService>.Instance);
        _customerService = new CustomerService(customerRepo, NullLogger<CustomerService>.Instance);
        _tournamentService = new TournamentService(tournamentRepo, NullLogger<TournamentService>.Instance);

        _futbolId = await PostgresTestEnvironment.EnsureSportAsync(_factory, "Futbol 5");
        _padelId = await PostgresTestEnvironment.EnsureSportAsync(_factory, "Padel");
        _tenisId = await PostgresTestEnvironment.EnsureSportAsync(_factory, "Tenis");
        _complexId = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, $"CourtEdit-{Guid.NewGuid():N}");

        var custRes = await _customerService.CreateAsync(_complexId, _userId, new CreateCustomerRequest(
            "individual", "Cliente Canchas", "+5491177770001", "canchas@test.local", "32111222", null), CancellationToken.None);
        _customerId = Assert.IsType<Created<CustomerDetailResponse>>(custRes.Result).Value!.Id;
    }

    public async Task DisposeAsync()
    {
        if (_complexId != Guid.Empty)
        {
            await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, _complexId);
        }
    }

    private static DateTimeOffset LocalAr(int year, int month, int day, int hour, int minute) =>
        new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.FromHours(-3)).ToUniversalTime();

    private static List<CourtPricingTierDto> BuildWeekTiers(int[] days, TimeOnly start, TimeOnly end, decimal price = 20000m, int duration = 60) =>
        days.Select(d => new CourtPricingTierDto(d, start, end, price, duration)).ToList();

    [Fact]
    public async Task MetadataAdditiveScheduleAndEventOutsideHours_AllSucceed_AndPlaceholderSportReassignedOnSportRemoval()
    {
        // Cancha Lun-Sáb (1..6) 10:00-20:00 con Fútbol 5 (primer deporte -> placeholder de eventos) y Pádel
        var initialTiers = BuildWeekTiers([1, 2, 3, 4, 5, 6], new TimeOnly(10, 0), new TimeOnly(20, 0));
        var createRes = await _courtService.CreateCourtAsync(_complexId, _userId, new CreateCourtRequest(
            "Cancha Flexible", "Césped Sintético", false, true, 20000m, 60, [_futbolId, _padelId], initialTiers, null, "photo-futbol-cesped"), CancellationToken.None);
        var court = Assert.IsType<Created<CourtResponse>>(createRes.Result).Value!;

        // 1. Crear Evento futuro FUERA de horario operativo (Domingo 2027-06-06 07:00-23:00 — día cerrado y fuera de 10-20)
        var eventRes = await _eventService.CreateAsync(_complexId, _userId, new CreateEventRequest(
            _customerId, "Jornada Corporativa Domingo", EventConstants.TypeFullDayRental,
            LocalAr(2027, 6, 6, 7, 0), LocalAr(2027, 6, 6, 23, 0),
            [court.Id], CustomBasePrice: 250000m), CancellationToken.None);
        var ev = Assert.IsType<Created<EventDetailResponse>>(eventRes.Result).Value!;

        // 2. Crear turno regular de Pádel (Lunes 2027-06-07 18:00-19:00) y bloqueo operativo en Fútbol (Miércoles 11:00-12:00)
        Assert.IsType<Created<BookingResponse>>((await _bookingService.CreateBookingAsync(_complexId, _userId, new CreateBookingRequest(
            court.Id, _padelId, "Cliente Pádel", "+5491177770001", null,
            LocalAr(2027, 6, 7, 18, 0), LocalAr(2027, 6, 7, 19, 0),
            null, 20000m, "cash", false, null, _customerId), CancellationToken.None)).Result);

        Assert.IsType<Created<BookingResponse>>((await _bookingService.CreateBlockAsync(_complexId, _userId, new CreateBlockRequest(
            court.Id, LocalAr(2027, 6, 9, 11, 0), LocalAr(2027, 6, 9, 12, 0), "Pintura"), CancellationToken.None)).Result);

        // 3. Escenario A + B + metadatos: renombrar, cambiar imagen/superficie/precio, sumar Tenis, extender a 23:00 y abrir Domingo
        // Pese al Evento fuera de horario y al turno existente 18:00-19:00, debe responder 200 OK
        var expandedTiers = BuildWeekTiers([0, 1, 2, 3, 4, 5, 6], new TimeOnly(10, 0), new TimeOnly(23, 0), price: 25000m);
        var expandRes = await _courtService.UpdateCourtAsync(court.Id, _complexId, _userId, new UpdateCourtRequest(
            "Cancha Flexible Renovada", "Cristal / Blindex", true, false, 25000m, 90,
            [_futbolId, _padelId, _tenisId], expandedTiers, null, "photo-padel-cristal"), CancellationToken.None);

        var updated = Assert.IsType<Ok<CourtResponse>>(expandRes.Result).Value!;
        Assert.Equal("Cancha Flexible Renovada", updated.Name);
        Assert.Equal("photo-padel-cristal", updated.ImageKey);
        Assert.Equal(3, updated.Sports.Count);

        // 4. Escenario D: reducir cierre de 23:00 a 21:00 (tramo 21:00-23:00 vacío; el Evento del Domingo hasta 23:00 debe IGNORARSE)
        // Además quitar Fútbol 5 (que era el placeholder de Evento y Bloqueo, pero no tiene turnos regulares) -> debe responder 200 OK y reasignar placeholder
        var shrunkCleanTiers = BuildWeekTiers([1, 2, 3, 4, 5, 6], new TimeOnly(10, 0), new TimeOnly(21, 0), price: 25000m);
        var shrinkRes = await _courtService.UpdateCourtAsync(court.Id, _complexId, _userId, new UpdateCourtRequest(
            "Cancha Flexible Renovada", "Cristal / Blindex", true, false, 25000m, 90,
            [_padelId, _tenisId], shrunkCleanTiers, null, "photo-padel-cristal"), CancellationToken.None);

        var updatedAfterShrink = Assert.IsType<Ok<CourtResponse>>(shrinkRes.Result).Value!;
        Assert.Equal(2, updatedAfterShrink.Sports.Count);
        Assert.DoesNotContain(updatedAfterShrink.Sports, s => s.SportId == _futbolId);

        // Verificar que la reserva técnica del Evento y el bloqueo reasignaron su sport_id placeholder a un deporte activo (Pádel)
        await using var conn = await _factory.CreateConnectionAsync();
        var placeholderSports = (await conn.QueryAsync<Guid>(
            "SELECT sport_id FROM bookings WHERE court_id = @CourtId AND (event_id = @EventId OR status = 'blocked') AND deleted_at IS NULL;",
            new { CourtId = court.Id, EventId = ev.Id })).AsList();
        Assert.Equal(2, placeholderSports.Count);
        Assert.All(placeholderSports, sid => Assert.Equal(_padelId, sid));
    }

    [Fact]
    public async Task ScheduleReductionAndSportRemoval_ProtectRegularBookingsTournamentMatchesLegacyRulesAndOngoing_ReturningAllStructuredConflictsAtomically()
    {
        // Cancha Lun-Sáb (1..6) 08:00-23:00 con Fútbol 5 y Pádel
        var fullTiers = BuildWeekTiers([1, 2, 3, 4, 5, 6], new TimeOnly(8, 0), new TimeOnly(23, 0));
        var createRes = await _courtService.CreateCourtAsync(_complexId, _userId, new CreateCourtRequest(
            "Cancha Compromisos", "Césped Sintético", false, true, 20000m, 60, [_futbolId, _padelId], fullTiers), CancellationToken.None);
        var court = Assert.IsType<Created<CourtResponse>>(createRes.Result).Value!;

        // 1. Turno regular futuro de Fútbol 5 el Lunes 2027-06-14 18:00-19:00 (Escenario C)
        Assert.IsType<Created<BookingResponse>>((await _bookingService.CreateBookingAsync(_complexId, _userId, new CreateBookingRequest(
            court.Id, _futbolId, "Jugador Regular", "+5491177770001", null,
            LocalAr(2027, 6, 14, 18, 0), LocalAr(2027, 6, 14, 19, 0),
            null, 20000m, "cash", false, null, _customerId), CancellationToken.None)).Result);

        // 2. Partido de torneo futuro de Fútbol 5 programado el Martes 2027-06-15 21:00-22:00
        var tourRes = await _tournamentService.CreateAsync(_complexId, _userId, new CreateTournamentRequest(
            SportId: _futbolId, Name: "Copa Invierno 2027", Description: null, Format: "league",
            StartDate: new DateOnly(2027, 6, 10), EndDate: new DateOnly(2027, 7, 10), MatchDurationMinutes: 60,
            IsHomeAndAway: false, HasThirdPlaceMatch: false, GroupCount: null, QualifiersPerGroup: null, BestThirdPlacesCount: 0,
            PlayoffQualifiersCount: null, PlayoffHomeAndAway: false, PlayoffAdvantageMode: "penalties",
            MinPlayersPerTeam: 1, MaxPlayersPerTeam: 10, PointsWin: 3, PointsDraw: 1, PointsLoss: 0,
            SetsToWin: null, YellowCardsForSuspension: 3, ResetYellowCardsOnPlayoffs: false,
            RegistrationFeePerTeam: 50000m, MatchFeePerTeam: 15000m, FixtureMode: "random"), CancellationToken.None);
        var tournament = Assert.IsType<Created<TournamentDetailResponse>>(tourRes.Result).Value!;

        var teamARes = await _tournamentService.CreateTeamAsync(tournament.Id, _complexId, _userId, new CreateTournamentTeamRequest(
            "Equipo A", "Cap A", "+5491111111111", null, null, null, null, null,
            [new CreateTournamentPlayerRequest("Cap A", "30111001", "+5491111111111", 10, true)]), CancellationToken.None);
        var teamBRes = await _tournamentService.CreateTeamAsync(tournament.Id, _complexId, _userId, new CreateTournamentTeamRequest(
            "Equipo B", "Cap B", "+5491111111112", null, null, null, null, null,
            [new CreateTournamentPlayerRequest("Cap B", "30111002", "+5491111111112", 9, true)]), CancellationToken.None);
        Assert.IsType<Created<TournamentTeamResponse>>(teamARes.Result);
        Assert.IsType<Created<TournamentTeamResponse>>(teamBRes.Result);

        var fixtureRes = await _tournamentService.GenerateFixtureAsync(
            tournament.Id, _complexId, _userId, new GenerateFixtureRequest("random"), CancellationToken.None);
        var fixture = Assert.IsType<Ok<TournamentFixtureResponse>>(fixtureRes.Result).Value!;
        var matchId = fixture.Matches[0].Id;

        var schedRes = await _tournamentService.ScheduleMatchAsync(
            tournament.Id, matchId, _complexId, _userId,
            new ScheduleTournamentMatchRequest(court.Id, LocalAr(2027, 6, 15, 21, 0)), CancellationToken.None);
        var match = Assert.IsType<Ok<TournamentMatchResponse>>(schedRes.Result).Value!;
        Assert.NotNull(match.BookingId);

        // 3. Regla fija legada (legacy_infinite) activa en Pádel los Jueves (4) 20:00-21:00
        await using var conn = await _factory.CreateConnectionAsync();
        await conn.ExecuteAsync(@"
            INSERT INTO recurring_booking_rules (
                id, complex_id, court_id, sport_id, customer_id, customer_name, customer_phone,
                day_of_week, start_time, end_time, price, is_active, generation_mode, created_at, updated_at
            ) VALUES (
                @Id, @ComplexId, @CourtId, @SportId, @CustomerId, 'Fijo Legado Pádel', '+5491177770001',
                4, '20:00'::time, '21:00'::time, 20000, TRUE, 'legacy_infinite', NOW(), NOW()
            );",
            new { Id = Guid.NewGuid(), ComplexId = _complexId, CourtId = court.Id, SportId = _padelId, CustomerId = _customerId });

        // 4. Escenario E (mixto): intentar quitar Pádel Y recortar horario Lun-Sáb a 08:00-17:00 (cierra sobre turno Lunes 18-19 y partido Martes 21-22)
        // Debe rechazar atómicamente con 409 Conflict devolviendo TODOS los conflictos en una sola pasada (booking + tournament_match + legacy_recurring_rule)
        var brokenTiers = BuildWeekTiers([1, 2, 3, 4, 5, 6], new TimeOnly(8, 0), new TimeOnly(17, 0));
        var conflictRes = await _courtService.UpdateCourtAsync(court.Id, _complexId, _userId, new UpdateCourtRequest(
            "Nombre No Debe Guardarse", "Césped Sintético", false, true, 20000m, 60,
            [_futbolId], brokenTiers), CancellationToken.None);

        var conflict = Assert.IsType<Conflict<ProblemDetails>>(conflictRes.Result).Value!;
        Assert.Equal(CourtUpdateConflictCodes.MixedCourtEditConflicts, conflict.Extensions["conflictCode"]?.ToString());
        var conflictItems = Assert.IsAssignableFrom<IReadOnlyList<CourtUpdateConflictItem>>(conflict.Extensions["conflicts"]);
        Assert.Equal(3, conflictItems.Count);
        Assert.Contains(conflictItems, c => c.ConflictType == "schedule_reduction" && c.SourceType == "booking" && c.LocalDate == "2027-06-14" && c.StartTime == "18:00");
        Assert.Contains(conflictItems, c => c.ConflictType == "schedule_reduction" && c.SourceType == "tournament_match" && c.TournamentId == tournament.Id && c.TournamentName == "Copa Invierno 2027");
        Assert.Contains(conflictItems, c => c.ConflictType == "removed_sport" && c.SourceType == "legacy_recurring_rule" && c.SportId == _padelId && c.DayOfWeek == 4);

        // Verificar atomicidad: el nombre y los horarios originales NO se modificaron en DB
        var reloaded = Assert.IsType<Ok<CourtResponse>>((await _courtService.GetCourtByIdAsync(court.Id, _complexId, CancellationToken.None)).Result).Value!;
        Assert.Equal("Cancha Compromisos", reloaded.Name);
        Assert.Equal(2, reloaded.Sports.Count);

        // 5. Si el partido futuro pasa a status = 'completed' (p.ej. walkover anticipado), ya NO bloquea recortar el Martes a 20:00
        await conn.ExecuteAsync("UPDATE bookings SET status = 'completed' WHERE id = @BookingId;", new { BookingId = match.BookingId!.Value });

        var tuesdayReducedTiers = new List<CourtPricingTierDto>
        {
            new(1, new TimeOnly(8, 0), new TimeOnly(23, 0), 20000m, 60),
            new(2, new TimeOnly(8, 0), new TimeOnly(20, 0), 20000m, 60), // recorta 20-23 donde estaba el partido ya completed
            new(3, new TimeOnly(8, 0), new TimeOnly(23, 0), 20000m, 60),
            new(4, new TimeOnly(8, 0), new TimeOnly(23, 0), 20000m, 60),
            new(5, new TimeOnly(8, 0), new TimeOnly(23, 0), 20000m, 60),
            new(6, new TimeOnly(8, 0), new TimeOnly(23, 0), 20000m, 60),
        };
        var okAfterCompleted = await _courtService.UpdateCourtAsync(court.Id, _complexId, _userId, new UpdateCourtRequest(
            "Cancha Compromisos", "Césped Sintético", false, true, 20000m, 60,
            [_futbolId, _padelId], tuesdayReducedTiers), CancellationToken.None);
        Assert.IsType<Ok<CourtResponse>>(okAfterCompleted.Result);

        // 6. Turno EN CURSO (start_time_utc <= NOW < end_time_utc) debe quedar protegido contra recorte de horario actual
        var nowUtc = DateTimeOffset.UtcNow;
        var ongoingStart = nowUtc.AddMinutes(-20);
        var ongoingEnd = nowUtc.AddMinutes(40);
        var ongoingDay = (int)ComplexTimeHelper.ToComplexLocal(ongoingStart).DayOfWeek;

        await conn.ExecuteAsync(@"
            INSERT INTO bookings (
                id, complex_id, court_id, sport_id, customer_id, customer_name, customer_phone,
                start_time_utc, end_time_utc, total_price, deposit_amount, status, is_recurring, created_at, updated_at
            ) VALUES (
                @Id, @ComplexId, @CourtId, @SportId, @CustomerId, 'Turno En Curso', '+5491177770001',
                @StartUtc, @EndUtc, 20000, 20000, 'confirmed', FALSE, NOW(), NOW()
            );",
            new { Id = Guid.NewGuid(), ComplexId = _complexId, CourtId = court.Id, SportId = _futbolId, CustomerId = _customerId, StartUtc = ongoingStart, EndUtc = ongoingEnd });

        // Intentar cerrar completamente el día del turno en curso (dejando solo otro día válido para el resto)
        int[] allDays = [0, 1, 2, 3, 4, 5, 6];
        var tiersWithoutOngoingDay = BuildWeekTiers(allDays.Where(d => d != ongoingDay).ToArray(), new TimeOnly(8, 0), new TimeOnly(23, 0));
        var ongoingConflictRes = await _courtService.UpdateCourtAsync(court.Id, _complexId, _userId, new UpdateCourtRequest(
            "Cancha Compromisos", "Césped Sintético", false, true, 20000m, 60,
            [_futbolId, _padelId], tiersWithoutOngoingDay), CancellationToken.None);
        var ongoingConflict = Assert.IsType<Conflict<ProblemDetails>>(ongoingConflictRes.Result).Value!;
        var ongoingItems = Assert.IsAssignableFrom<IReadOnlyList<CourtUpdateConflictItem>>(ongoingConflict.Extensions["conflicts"]);
        Assert.Contains(ongoingItems, c => c.ReferenceLabel == "Turno En Curso" && c.ConflictType == "schedule_reduction");
    }
}
