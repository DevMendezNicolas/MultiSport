using Dapper;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Bookings.Models.Dtos;
using MultiSport.Api.Features.Bookings.Repositories;
using MultiSport.Api.Features.Bookings.Services;
using MultiSport.Api.Features.Coupons.Models.Dtos;
using MultiSport.Api.Features.Coupons.Repositories;
using MultiSport.Api.Features.Coupons.Services;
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
using MultiSport.Api.Features.Statistics.Models.Dtos;
using MultiSport.Api.Features.Statistics.Repositories;
using MultiSport.Api.Features.Statistics.Services;
using MultiSport.Api.Features.Tournaments.Models.Dtos;
using MultiSport.Api.Features.Tournaments.Repositories;
using MultiSport.Api.Features.Tournaments.Services;
using MultiSport.Tests.Infrastructure;
using Xunit;

namespace MultiSport.Tests.Statistics;

public sealed class StatisticsIntegrationTests : IAsyncLifetime
{
    private IDbConnectionFactory _factory = null!;
    private IStatisticsService _statisticsService = null!;
    private ICourtService _courtService = null!;
    private IBookingService _bookingService = null!;
    private IEventService _eventService = null!;
    private ITournamentService _tournamentService = null!;
    private ICustomerService _customerService = null!;
    private ICouponService _couponService = null!;

    private Guid _complexA;
    private Guid _complexB;
    private Guid _futbolId;
    private Guid _padelId;
    private readonly Guid _userId = Guid.NewGuid();

    public async Task InitializeAsync()
    {
        _factory = PostgresTestEnvironment.CreateConnectionFactory();
        var courtRepo = new CourtRepository(_factory);
        var couponRepo = new CouponRepository(_factory);
        var bookingRepo = new BookingRepository(_factory, couponRepo);
        var eventRepo = new EventRepository(_factory);
        var tournamentRepo = new TournamentRepository(_factory);
        var customerRepo = new CustomerRepository(_factory);
        var statsRepo = new StatisticsRepository(_factory);

        _courtService = new CourtService(courtRepo, NullLogger<CourtService>.Instance);
        _couponService = new CouponService(couponRepo, NullLogger<CouponService>.Instance);
        _bookingService = new BookingService(bookingRepo, NullLogger<BookingService>.Instance);
        _eventService = new EventService(eventRepo, NullLogger<EventService>.Instance);
        _tournamentService = new TournamentService(tournamentRepo, NullLogger<TournamentService>.Instance);
        _customerService = new CustomerService(customerRepo, NullLogger<CustomerService>.Instance);
        _statisticsService = new StatisticsService(statsRepo);

        _futbolId = await PostgresTestEnvironment.EnsureSportAsync(_factory, "Futbol 5");
        _padelId = await PostgresTestEnvironment.EnsureSportAsync(_factory, "Padel");
        _complexA = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, $"StatsA-{Guid.NewGuid():N}");
        _complexB = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, $"StatsB-{Guid.NewGuid():N}");
    }

    public async Task DisposeAsync()
    {
        if (_complexA != Guid.Empty) await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, _complexA);
        if (_complexB != Guid.Empty) await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, _complexB);
    }

    private static DateTimeOffset LocalAr(int year, int month, int day, int hour, int minute) =>
        new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.FromHours(-3)).ToUniversalTime();

    private static List<CourtPricingTierDto> FullWeekTiers(decimal price = 20000m) =>
        Enumerable.Range(0, 7)
            .Select(d => new CourtPricingTierDto(d, new TimeOnly(8, 0), new TimeOnly(0, 0), price, 60))
            .ToList();

    private static CreateTournamentRequest NewLeagueTournamentRequest(
        Guid sportId,
        string name,
        DateOnly startDate,
        DateOnly endDate,
        decimal regFee,
        decimal matchFee) =>
        new(
            sportId, name, null, "league", startDate, endDate,
            60, false, false, null, null, 0, null, false, "penalties",
            1, 10, 3, 1, 0, null, 3, false, regFee, matchFee, "random");

    private int _dniCounter = 41000000;

    private CreateTournamentTeamRequest NewTeamRequest(string name, string captain, string phone)
    {
        var dni = Interlocked.Increment(ref _dniCounter).ToString();
        return new(name, captain, phone, null, null, null, null, null,
            [new CreateTournamentPlayerRequest(captain, dni, phone, 10, true)], null);
    }

    private static void AssertCanonicalInvariants(
        decimal validValue,
        decimal validGross,
        decimal validRefunds,
        decimal validServiceRefund,
        decimal validOverpaymentRefund,
        decimal validExcessRefund,
        decimal validNetApplied,
        decimal validNetCollected,
        decimal validOutstandingDebt,
        decimal validOverpayment,
        decimal cancelledGross,
        decimal cancelledRefunds,
        decimal cancelledNetRetained,
        decimal totalGross,
        decimal totalRefunds,
        decimal totalNetCollected)
    {
        Assert.True(validServiceRefund >= 0m);
        Assert.True(validOverpaymentRefund >= 0m);
        Assert.True(validExcessRefund >= 0m);
        Assert.True(validNetApplied >= 0m);
        Assert.True(validOutstandingDebt >= 0m);
        Assert.True(validOverpayment >= 0m);

        Assert.Equal(validRefunds, validServiceRefund + validOverpaymentRefund + validExcessRefund);
        Assert.Equal(validValue, validNetApplied + validServiceRefund + validOutstandingDebt);
        Assert.Equal(validNetCollected, validNetApplied + validOverpayment - validExcessRefund);
        Assert.Equal(validNetCollected, validGross - validRefunds);
        Assert.Equal(cancelledNetRetained, cancelledGross - cancelledRefunds);
        Assert.Equal(totalGross, validGross + cancelledGross);
        Assert.Equal(totalRefunds, validRefunds + cancelledRefunds);
        Assert.Equal(totalNetCollected, validNetCollected + cancelledNetRetained);
        Assert.Equal(totalNetCollected, totalGross - totalRefunds);
    }

    [Fact]
    public async Task Statistics_CanonicalFinancialModel_ValidVsCancelled_Reconciliation_TimezoneAndTenantIsolation()
    {
        // Canchas Complejo A: Court1 (Fútbol 5 + Pádel), Court2 (Pádel)
        var court1 = Assert.IsType<Created<CourtResponse>>((await _courtService.CreateCourtAsync(_complexA, _userId,
            new CreateCourtRequest("Cancha 1 Multi", "Césped Sintético", false, true, 20000m, 60, [_futbolId, _padelId], FullWeekTiers(20000m)),
            CancellationToken.None)).Result).Value!;
        var court2 = Assert.IsType<Created<CourtResponse>>((await _courtService.CreateCourtAsync(_complexA, _userId,
            new CreateCourtRequest("Cancha 2 Padel", "Cristal / Blindex", true, true, 20000m, 60, [_padelId], FullWeekTiers(20000m)),
            CancellationToken.None)).Result).Value!;

        // Cancha Complejo B (aislamiento multi-tenant)
        var courtB = Assert.IsType<Created<CourtResponse>>((await _courtService.CreateCourtAsync(_complexB, _userId,
            new CreateCourtRequest("Cancha Ajena B", "Césped Sintético", false, true, 50000m, 60, [_futbolId], FullWeekTiers(50000m)),
            CancellationToken.None)).Result).Value!;

        var cust1 = Assert.IsType<Created<CustomerDetailResponse>>((await _customerService.CreateAsync(_complexA, _userId,
            new CreateCustomerRequest("individual", "Lucia Frecuente", "+5491188880001", "lucia@test.local", "35111222", null),
            CancellationToken.None)).Result).Value!;
        var cust2 = Assert.IsType<Created<CustomerDetailResponse>>((await _customerService.CreateAsync(_complexA, _userId,
            new CreateCustomerRequest("organization", "Empresa Eventos SA", "+5491188880002", "corp@test.local", "30711112229", null),
            CancellationToken.None)).Result).Value!;
        var custOnlyCancelled = Assert.IsType<Created<CustomerDetailResponse>>((await _customerService.CreateAsync(_complexA, _userId,
            new CreateCustomerRequest("individual", "Cliente Solo Cancelado", "+5491188880003", "cancel@test.local", "35111999", null),
            CancellationToken.None)).Result).Value!;
        var custB = Assert.IsType<Created<CustomerDetailResponse>>((await _customerService.CreateAsync(_complexB, _userId,
            new CreateCustomerRequest("individual", "Cliente Complejo B", "+5491199990001", "complexb@test.local", "38111222", null),
            CancellationToken.None)).Result).Value!;

        // Cupón 100%
        await _couponService.CreateAsync(_complexA, _userId, new CreateCouponRequest(
            "FREE100", "Cortesía Total", null, "percentage", 100m,
            DateTimeOffset.UtcNow.AddDays(-1), LocalAr(2027, 12, 31, 23, 0),
            false, false, null, false, null, 10, 5), CancellationToken.None);

        // ============================================================
        // TURNOS COMPLEJO A (Julio 2027)
        // ============================================================
        // B1: Turno pending SIN pago ($20.000) -> Decisión 1: vigente con deuda $20.000
        var b1 = Assert.IsType<Created<BookingResponse>>((await _bookingService.CreateBookingAsync(_complexA, _userId, new CreateBookingRequest(
            court1.Id, _futbolId, cust1.Name, cust1.Phone, null,
            LocalAr(2027, 7, 1, 18, 0), LocalAr(2027, 7, 1, 19, 0),
            20000m, 0m, null, false, null, cust1.Id), CancellationToken.None)).Result).Value!;

        // B2: Turno en Julio ($30.000) con seña $10.000 en JUNIO + pago $15.000 en AGOSTO -> Base Actividad incluye ambos ($25.000 cobrado, $5.000 pendiente)
        var b2 = Assert.IsType<Created<BookingResponse>>((await _bookingService.CreateBookingAsync(_complexA, _userId, new CreateBookingRequest(
            court1.Id, _padelId, cust1.Name, cust1.Phone, null,
            LocalAr(2027, 7, 6, 19, 0), LocalAr(2027, 7, 6, 20, 0),
            30000m, 10000m, "transfer", false, null, cust1.Id), CancellationToken.None)).Result).Value!;
        var b2Pay2 = Assert.IsType<Ok<PaymentResponse>>((await _bookingService.RecordPaymentAsync(b2.Id, _complexA, _userId,
            new RecordPaymentRequest(15000m, "cash", "partial", null, "Saldo abonado en agosto"), CancellationToken.None)).Result).Value!;

        // B3: Turno confirmado pagado completo ($20.000)
        var b3 = Assert.IsType<Created<BookingResponse>>((await _bookingService.CreateBookingAsync(_complexA, _userId, new CreateBookingRequest(
            court1.Id, _futbolId, cust1.Name, cust1.Phone, null,
            LocalAr(2027, 7, 5, 18, 0), LocalAr(2027, 7, 5, 19, 0),
            20000m, 20000m, "cash", false, null, cust1.Id), CancellationToken.None)).Result).Value!;

        // B4: Turno completado ($100.000) pagado completo ($100.000) + reembolso comercial parcial (-$5.000)
        //     -> ValidValue=$100k, G=$100k, R=$5k, ServiceRefund=$5k, NetApplied=$95k, NetCollected=$95k, OutstandingDebt=$0 (NO inventa deuda!)
        var b4 = Assert.IsType<Created<BookingResponse>>((await _bookingService.CreateBookingAsync(_complexA, _userId, new CreateBookingRequest(
            court1.Id, _futbolId, cust1.Name, cust1.Phone, null,
            LocalAr(2027, 7, 4, 18, 0), LocalAr(2027, 7, 4, 19, 0),
            100000m, 100000m, "transfer", false, null, cust1.Id), CancellationToken.None)).Result).Value!;

        // B5: Turno cancelado con seña RETENIDA sin reembolso ($25.000 valor orig., seña $10.000 -> Retenido $10.000, Deuda $0)
        var b5 = Assert.IsType<Created<BookingResponse>>((await _bookingService.CreateBookingAsync(_complexA, _userId, new CreateBookingRequest(
            court2.Id, _padelId, cust1.Name, cust1.Phone, null,
            LocalAr(2027, 7, 7, 17, 0), LocalAr(2027, 7, 7, 18, 0),
            25000m, 10000m, "cash", false, null, cust1.Id), CancellationToken.None)).Result).Value!;
        Assert.IsType<NoContent>((await _bookingService.CancelBookingAsync(b5.Id, _complexA, _userId,
            new CancelBookingRequest("No se presentó", RefundDeposit: false, RefundMethod: null), CancellationToken.None)).Result);

        // B6: Turno cancelado con reembolso PARCIAL ($25.000, seña $15.000, reembolso -$5.000 -> Retenido $10.000)
        var b6 = Assert.IsType<Created<BookingResponse>>((await _bookingService.CreateBookingAsync(_complexA, _userId, new CreateBookingRequest(
            court2.Id, _padelId, cust1.Name, cust1.Phone, null,
            LocalAr(2027, 7, 7, 18, 0), LocalAr(2027, 7, 7, 19, 0),
            25000m, 15000m, "cash", false, null, cust1.Id), CancellationToken.None)).Result).Value!;
        Assert.IsType<NoContent>((await _bookingService.CancelBookingAsync(b6.Id, _complexA, _userId,
            new CancelBookingRequest("Cancelación tardía", RefundDeposit: false, RefundMethod: null), CancellationToken.None)).Result);

        // B7: Turno cancelado con reembolso TOTAL ($25.000, seña $15.000, reembolso -$15.000 -> Retenido $0)
        var b7 = Assert.IsType<Created<BookingResponse>>((await _bookingService.CreateBookingAsync(_complexA, _userId, new CreateBookingRequest(
            court2.Id, _padelId, cust1.Name, cust1.Phone, null,
            LocalAr(2027, 7, 7, 19, 0), LocalAr(2027, 7, 7, 20, 0),
            25000m, 15000m, "cash", false, null, cust1.Id), CancellationToken.None)).Result).Value!;
        Assert.IsType<NoContent>((await _bookingService.CancelBookingAsync(b7.Id, _complexA, _userId,
            new CancelBookingRequest("Lluvia", RefundDeposit: true, RefundMethod: "cash"), CancellationToken.None)).Result);

        // B8: Turno bonificado 100% con cupón FREE100 ($20.000 -> $0, 0 pagos)
        var b8 = Assert.IsType<Created<BookingResponse>>((await _bookingService.CreateBookingAsync(_complexA, _userId, new CreateBookingRequest(
            court1.Id, _futbolId, cust1.Name, cust1.Phone, null,
            LocalAr(2027, 7, 8, 20, 0), LocalAr(2027, 7, 8, 21, 0),
            20000m, 0m, null, false, null, cust1.Id, CouponCode: "FREE100"), CancellationToken.None)).Result).Value!;

        // B9: Borde medianoche Argentina: 2027-07-10 23:00 -03:00 (2027-07-11 02:00 UTC) -> debe atribuirse al 2027-07-10!
        var b9 = Assert.IsType<Created<BookingResponse>>((await _bookingService.CreateBookingAsync(_complexA, _userId, new CreateBookingRequest(
            court2.Id, _padelId, cust1.Name, cust1.Phone, null,
            LocalAr(2027, 7, 10, 23, 0), LocalAr(2027, 7, 11, 0, 0),
            20000m, 20000m, "cash", false, null, cust1.Id), CancellationToken.None)).Result).Value!;

        // B10: Tanda semanal materializada 4 semanas en Julio (2, 9, 16, 23 -> $80.000, seña $20.000 en 1ra, semanas 2..4 pending -> $60.000 deuda)
        var b10 = Assert.IsType<Created<BookingResponse>>((await _bookingService.CreateBookingAsync(_complexA, _userId, new CreateBookingRequest(
            court2.Id, _padelId, cust1.Name, cust1.Phone, null,
            LocalAr(2027, 7, 2, 17, 0), LocalAr(2027, 7, 2, 18, 0),
            20000m, 20000m, "card", true, null, cust1.Id, RecurringWeeks: 4), CancellationToken.None)).Result).Value!;

        // ============================================================
        // EVENTOS COMPLEJO A (Julio 2027)
        // ============================================================
        // E1: 1 cancha vigente ($100k - $10k desc = $90k, cobrado $90k)
        var e1 = Assert.IsType<Created<EventDetailResponse>>((await _eventService.CreateAsync(_complexA, _userId, new CreateEventRequest(
            cust2.Id, "Cumple Cancha 1", EventConstants.TypeBirthday,
            LocalAr(2027, 7, 12, 10, 0), LocalAr(2027, 7, 12, 14, 0),
            [court1.Id], CustomBasePrice: 100000m, DiscountType: EventConstants.DiscountFixed, DiscountValue: 10000m,
            InitialPaymentAmount: 90000m, InitialPaymentMethod: "transfer"), CancellationToken.None)).Result).Value!;

        // E2: Multicancha (Court1 + Court2) vigente ($200k, cobrado $150k, pendiente $50k)
        var e2 = Assert.IsType<Created<EventDetailResponse>>((await _eventService.CreateAsync(_complexA, _userId, new CreateEventRequest(
            cust2.Id, "Corporativo Full", EventConstants.TypeCorporate,
            LocalAr(2027, 7, 13, 10, 0), LocalAr(2027, 7, 13, 14, 0),
            [court1.Id, court2.Id], CustomBasePrice: 200000m,
            InitialPaymentAmount: 150000m, InitialPaymentMethod: "mercadopago"), CancellationToken.None)).Result).Value!;

        // E3: Multicancha CANCELADO con seña RETENIDA ($300k precio orig., seña $200k sin reembolso) — cliente solo cancelado!
        var e3 = Assert.IsType<Created<EventDetailResponse>>((await _eventService.CreateAsync(_complexA, _userId, new CreateEventRequest(
            custOnlyCancelled.Id, "Evento Cancelado Con Seña", EventConstants.TypeBirthday,
            LocalAr(2027, 7, 14, 10, 0), LocalAr(2027, 7, 14, 14, 0),
            [court1.Id, court2.Id], CustomBasePrice: 300000m,
            InitialPaymentAmount: 200000m, InitialPaymentMethod: "transfer"), CancellationToken.None)).Result).Value!;
        Assert.IsType<NoContent>((await _eventService.CancelAsync(_complexA, _userId, e3.Id,
            new CancelEventRequest("Cancelación del cliente", RefundPaidAmount: false, RefundMethod: null), CancellationToken.None)).Result);

        // ============================================================
        // TORNEOS COMPLEJO A (Julio 2027 + torneo iniciado en Junio + cancelado + drafts)
        // ============================================================
        // T1: Torneo en Julio (2 equipos × $50k = $100k reg, 1 partido $15k/eq = $30k).
        //     Team1 paga $50k reg + $15k match. Team2 paga $50k reg + reembolso comercial -$10k reg + $15k match.
        //     -> ValidValue=$130k, G=$130k, R=$10k, ServiceRefund=$10k, NetApplied=$120k, NetCollected=$120k, OutstandingDebt=$0!
        var t1 = Assert.IsType<Created<TournamentDetailResponse>>((await _tournamentService.CreateAsync(_complexA, _userId,
            NewLeagueTournamentRequest(_futbolId, "Copa Julio F5", new DateOnly(2027, 7, 15), new DateOnly(2027, 7, 30), 50000m, 15000m), CancellationToken.None)).Result).Value!;
        var t1Team1 = Assert.IsType<Created<TournamentTeamResponse>>((await _tournamentService.CreateTeamAsync(t1.Id, _complexA, _userId,
            NewTeamRequest("Equipo Uno", "Cap Uno", "111"), CancellationToken.None)).Result).Value!;
        var t1Team2 = Assert.IsType<Created<TournamentTeamResponse>>((await _tournamentService.CreateTeamAsync(t1.Id, _complexA, _userId,
            NewTeamRequest("Equipo Dos", "Cap Dos", "222"), CancellationToken.None)).Result).Value!;
        var t1Fix = Assert.IsType<Ok<TournamentFixtureResponse>>((await _tournamentService.GenerateFixtureAsync(t1.Id, _complexA, _userId,
            new GenerateFixtureRequest("random", false, false, null), CancellationToken.None)).Result).Value!;
        var t1Match = t1Fix.Matches.First();
        Assert.IsType<Ok<TournamentMatchResponse>>((await _tournamentService.ScheduleMatchAsync(t1.Id, t1Match.Id, _complexA, _userId,
            new ScheduleTournamentMatchRequest(court1.Id, LocalAr(2027, 7, 16, 18, 0), 60, null), CancellationToken.None)).Result);

        await _tournamentService.RecordPaymentAsync(t1.Id, t1Team1.Id, _complexA, _userId,
            new RecordTournamentPaymentRequest(null, "registration", "payment", "transfer", 50000m, null, null), CancellationToken.None);
        await _tournamentService.RecordPaymentAsync(t1.Id, t1Team2.Id, _complexA, _userId,
            new RecordTournamentPaymentRequest(null, "registration", "payment", "transfer", 50000m, null, null), CancellationToken.None);
        await _tournamentService.RecordPaymentAsync(t1.Id, t1Team2.Id, _complexA, _userId,
            new RecordTournamentPaymentRequest(null, "registration", "refund", "transfer", -10000m, null, "Bonificación comercial"), CancellationToken.None);
        await _tournamentService.RecordPaymentAsync(t1.Id, t1Team1.Id, _complexA, _userId,
            new RecordTournamentPaymentRequest(t1Match.Id, "match_fee", "payment", "cash", 15000m, null, null), CancellationToken.None);
        await _tournamentService.RecordPaymentAsync(t1.Id, t1Team2.Id, _complexA, _userId,
            new RecordTournamentPaymentRequest(t1Match.Id, "match_fee", "payment", "cash", 15000m, null, null), CancellationToken.None);

        // T2: Torneo iniciado en JUNIO (2027-06-10) con 1 partido jugado en JULIO (2027-07-18, $20k/eq = $40k, pagó $20k Equipo A).
        //     -> En Julio solo debe computar el partido ($40k valor, $20k cobrado, $20k pendiente) y $0 de inscripción!
        var t2 = Assert.IsType<Created<TournamentDetailResponse>>((await _tournamentService.CreateAsync(_complexA, _userId,
            NewLeagueTournamentRequest(_futbolId, "Liga Junio Cruzada", new DateOnly(2027, 6, 10), new DateOnly(2027, 7, 25), 40000m, 20000m), CancellationToken.None)).Result).Value!;
        var t2Team1 = Assert.IsType<Created<TournamentTeamResponse>>((await _tournamentService.CreateTeamAsync(t2.Id, _complexA, _userId,
            NewTeamRequest("Junio A", "Cap A", "333"), CancellationToken.None)).Result).Value!;
        var t2Team2 = Assert.IsType<Created<TournamentTeamResponse>>((await _tournamentService.CreateTeamAsync(t2.Id, _complexA, _userId,
            NewTeamRequest("Junio B", "Cap B", "444"), CancellationToken.None)).Result).Value!;
        var t2Fix = Assert.IsType<Ok<TournamentFixtureResponse>>((await _tournamentService.GenerateFixtureAsync(t2.Id, _complexA, _userId,
            new GenerateFixtureRequest("random", false, false, null), CancellationToken.None)).Result).Value!;
        var t2Match = t2Fix.Matches.First();
        Assert.IsType<Ok<TournamentMatchResponse>>((await _tournamentService.ScheduleMatchAsync(t2.Id, t2Match.Id, _complexA, _userId,
            new ScheduleTournamentMatchRequest(court1.Id, LocalAr(2027, 7, 18, 18, 0), 60, null), CancellationToken.None)).Result);
        await _tournamentService.RecordPaymentAsync(t2.Id, t2Team1.Id, _complexA, _userId,
            new RecordTournamentPaymentRequest(null, "registration", "payment", "cash", 40000m, null, "Pago inscripción junio"), CancellationToken.None);
        await _tournamentService.RecordPaymentAsync(t2.Id, t2Team1.Id, _complexA, _userId,
            new RecordTournamentPaymentRequest(t2Match.Id, "match_fee", "payment", "cash", 20000m, null, "Canon partido julio"), CancellationToken.None);

        // T3: Torneo CANCELADO en Julio con cobro $40.000 y reembolso parcial -$15.000 -> Retenido $25.000
        var t3 = Assert.IsType<Created<TournamentDetailResponse>>((await _tournamentService.CreateAsync(_complexA, _userId,
            NewLeagueTournamentRequest(_futbolId, "Copa Cancelada Julio", new DateOnly(2027, 7, 20), new DateOnly(2027, 7, 30), 40000m, 10000m), CancellationToken.None)).Result).Value!;
        var t3Team1 = Assert.IsType<Created<TournamentTeamResponse>>((await _tournamentService.CreateTeamAsync(t3.Id, _complexA, _userId,
            NewTeamRequest("Cancelado FC", "Cap C", "555"), CancellationToken.None)).Result).Value!;
        await _tournamentService.RecordPaymentAsync(t3.Id, t3Team1.Id, _complexA, _userId,
            new RecordTournamentPaymentRequest(null, "registration", "payment", "transfer", 40000m, null, null), CancellationToken.None);
        await _tournamentService.RecordPaymentAsync(t3.Id, t3Team1.Id, _complexA, _userId,
            new RecordTournamentPaymentRequest(null, "registration", "refund", "transfer", -15000m, null, "Devolución parcial"), CancellationToken.None);
        Assert.IsType<NoContent>((await _tournamentService.CancelAsync(t3.Id, _complexA, _userId,
            new CancelTournamentRequest("Falta de cupo"), CancellationToken.None)).Result);

        // T4: Torneo DRAFT VACÍO (0 equipos, 0 pagos) -> Decisión 2: EXCLUIDO completamente
        var t4DraftEmpty = Assert.IsType<Created<TournamentDetailResponse>>((await _tournamentService.CreateAsync(_complexA, _userId,
            NewLeagueTournamentRequest(_padelId, "Borrador Vacío Excluido", new DateOnly(2027, 7, 22), new DateOnly(2027, 7, 30), 30000m, 10000m), CancellationToken.None)).Result).Value!;

        // T5: Torneo DRAFT CON 1 EQUIPO ACTIVO ($50.000 reg, sin pagos) -> Decisión 2: INCLUIDO ($50k valor, $50k deuda)
        var t5DraftWithTeam = Assert.IsType<Created<TournamentDetailResponse>>((await _tournamentService.CreateAsync(_complexA, _userId,
            NewLeagueTournamentRequest(_padelId, "Borrador Con Equipo", new DateOnly(2027, 7, 23), new DateOnly(2027, 7, 30), 50000m, 10000m), CancellationToken.None)).Result).Value!;
        await _tournamentService.CreateTeamAsync(t5DraftWithTeam.Id, _complexA, _userId,
            NewTeamRequest("Draft Team", "Cap D", "666"), CancellationToken.None);

        // Actividad en Complejo B (no debe contaminar Complejo A)
        await _bookingService.CreateBookingAsync(_complexB, _userId, new CreateBookingRequest(
            courtB.Id, _futbolId, custB.Name, custB.Phone, null,
            LocalAr(2027, 7, 15, 19, 0), LocalAr(2027, 7, 15, 20, 0),
            50000m, 50000m, "cash", false, null, custB.Id), CancellationToken.None);

        // Ajustes directos de ledger y fechas de pago para probar:
        // - B2: pago 1 en JUNIO, pago 2 en AGOSTO (ambos deben aparecer en Julio bajo Base Actividad!)
        // - B4: marcar completed + insertar reembolso comercial parcial -$5.000
        // - B6: insertar reembolso parcial -$5.000 sobre turno cancelado
        await using (var conn = await _factory.CreateConnectionAsync())
        {
            await conn.ExecuteAsync("UPDATE payments SET created_at = @Dt WHERE booking_id = @Id AND id <> @Pay2Id;",
                new { Dt = LocalAr(2027, 6, 28, 12, 0), Id = b2.Id, Pay2Id = b2Pay2.Id });
            await conn.ExecuteAsync("UPDATE payments SET created_at = @Dt WHERE id = @Pay2Id;",
                new { Dt = LocalAr(2027, 8, 3, 12, 0), Pay2Id = b2Pay2.Id });
            await conn.ExecuteAsync("UPDATE bookings SET status = 'completed' WHERE id = @Id;", new { Id = b4.Id });
            await conn.ExecuteAsync(
                @"INSERT INTO payments (id, booking_id, amount, payment_method, payment_type, status, notes, created_at, created_by)
                  VALUES (@Id, @BookingId, -5000, 'transfer', 'refund', 'approved', 'Ajuste comercial parcial', @Now, @UserId);",
                new { Id = Guid.NewGuid(), BookingId = b4.Id, Now = LocalAr(2027, 7, 5, 10, 0), UserId = _userId });
            await conn.ExecuteAsync(
                @"INSERT INTO payments (id, booking_id, amount, payment_method, payment_type, status, notes, created_at, created_by)
                  VALUES (@Id, @BookingId, -5000, 'cash', 'refund', 'approved', 'Reembolso parcial cancelación', @Now, @UserId);",
                new { Id = Guid.NewGuid(), BookingId = b6.Id, Now = LocalAr(2027, 7, 7, 15, 0), UserId = _userId });
        }

        var julyStart = new DateOnly(2027, 7, 1);
        var julyEnd = new DateOnly(2027, 7, 31);
        var query = new StatisticsQueryRequest(julyStart, julyEnd, null, null, "all");

        // ============================================================
        // 1. OVERVIEW — Verificación exacta al centavo e invariantes
        // ============================================================
        var overview = Assert.IsType<Ok<StatisticsOverviewResponse>>(
            (await _statisticsService.GetOverviewAsync(_complexA, query, CancellationToken.None)).Result).Value!;

        // Turnos vigentes: B1(20k) + B2(30k) + B3(20k) + B4(100k) + B8(0) + B9(20k) + B10(4x20k=80k) = 270.000
        //   G = 0 + 25k + 20k + 100k + 0 + 20k + 20k = 185.000; R = 5k (B4); N = 180.000; ServiceRefund = 5k; D = 20k + 5k + 0 + 0 + 0 + 0 + 60k = 85.000
        //   Cancelados: B5(G=10k,R=0) + B6(G=15k,R=5k) + B7(G=15k,R=15k) => K_gross=40k, K_refunds=20k, K_net=20k
        // Eventos vigentes: E1(90k, G=90k) + E2(200k, G=150k, D=50k) => V=290k, G=240k, R=0, N=240k, D=50k
        //   Cancelados: E3(G=200k, R=0, K_net=200k)
        // Torneos vigentes: T1(reg 100k + match 30k = 130k, G=130k, R=10k, ServiceRefund=10k, N=120k, D=0)
        //                 + T2(match 40k, G=20k, R=0, N=20k, D=20k)
        //                 + T5(draft con equipo: reg 50k, G=0, D=50k) => V=220k, G=150k, R=10k, ServiceRefund=10k, N=140k, D=70k
        //   Cancelados: T3(G=40k, R=15k, K_net=25k)
        // TOTALES COMPLEJO A:
        //   ValidValue = 270k + 290k + 220k = 780.000
        //   ValidGross = 185k + 240k + 150k = 575.000
        //   ValidRefunds = 5k + 0 + 10k = 15.000 (ServiceRefund = 15.000)
        //   ValidNetApplied = 560.000; ValidNetCollected = 560.000
        //   ValidOutstandingDebt = 85k + 50k + 70k = 205.000  --> 560k + 15k + 205k == 780k!
        //   CancelledGross = 40k + 200k + 40k = 280.000; CancelledRefunds = 20k + 0 + 15k = 35.000; CancelledNetRetained = 245.000
        //   TotalGross = 855.000; TotalRefunds = 50.000; TotalNetCollected = 560k + 245k = 805.000!
        var k = overview.Kpis;
        Assert.Equal(780000m, k.ValidValueAmount);
        Assert.Equal(30000m, k.ValidDiscountsAmount); // B8(20k) + E1(10k)
        Assert.Equal(810000m, k.ValidGrossValueAmount);
        Assert.Equal(575000m, k.ValidGrossCollectedAmount);
        Assert.Equal(15000m, k.ValidRefundsAmount);
        Assert.Equal(15000m, k.ValidServiceRefundAmount);
        Assert.Equal(0m, k.ValidOverpaymentRefundAmount);
        Assert.Equal(0m, k.ValidExcessRefundAmount);
        Assert.Equal(560000m, k.ValidNetAppliedAmount);
        Assert.Equal(560000m, k.ValidNetCollectedAmount);
        Assert.Equal(205000m, k.ValidOutstandingDebtAmount);
        Assert.Equal(0m, k.ValidOverpaymentAmount);
        Assert.Equal(280000m, k.CancelledGrossCollectedAmount);
        Assert.Equal(35000m, k.CancelledRefundsAmount);
        Assert.Equal(245000m, k.CancelledNetRetainedAmount);
        Assert.Equal(855000m, k.TotalGrossCollectedAmount);
        Assert.Equal(50000m, k.TotalRefundsAmount);
        Assert.Equal(805000m, k.TotalNetCollectedAmount);
        Assert.Equal(1, k.FullyBonifiedBookingsCount);

        AssertCanonicalInvariants(
            k.ValidValueAmount, k.ValidGrossCollectedAmount, k.ValidRefundsAmount,
            k.ValidServiceRefundAmount, k.ValidOverpaymentRefundAmount, k.ValidExcessRefundAmount,
            k.ValidNetAppliedAmount, k.ValidNetCollectedAmount, k.ValidOutstandingDebtAmount, k.ValidOverpaymentAmount,
            k.CancelledGrossCollectedAmount, k.CancelledRefundsAmount, k.CancelledNetRetainedAmount,
            k.TotalGrossCollectedAmount, k.TotalRefundsAmount, k.TotalNetCollectedAmount);

        // Medios de pago suman exactamente TotalNetCollectedAmount
        Assert.Equal(k.TotalNetCollectedAmount, overview.PaymentMethodBreakdown.Sum(m => m.NetCollectedAmount));
        Assert.Equal(k.TotalGrossCollectedAmount, overview.PaymentMethodBreakdown.Sum(m => m.GrossCollectedAmount));
        Assert.Equal(k.TotalRefundsAmount, overview.PaymentMethodBreakdown.Sum(m => m.RefundsAmount));

        // Serie temporal reconcilia con ValidValue y ValidNetCollected, y respeta borde medianoche Argentina (2027-07-10)
        Assert.Equal(k.ValidValueAmount, overview.RevenueSeries.Sum(p => p.TotalValueAmount));
        Assert.Equal(k.ValidNetCollectedAmount, overview.RevenueSeries.Sum(p => p.TotalCollectedAmount));
        var day10 = overview.RevenueSeries.Single(p => p.BucketKey == "2027-07-10");
        var day11 = overview.RevenueSeries.Single(p => p.BucketKey == "2027-07-11");
        Assert.Equal(20000m, day10.BookingsValueAmount);
        Assert.Equal(20000m, day10.BookingsCollectedAmount);
        Assert.Equal(0m, day11.BookingsValueAmount);

        // ============================================================
        // 2. COURTS & SPORTS — Conciliación exacta y columna única Eventos
        // ============================================================
        var cs = Assert.IsType<Ok<StatisticsCourtsSportsResponse>>(
            (await _statisticsService.GetCourtsSportsAsync(_complexA, query, CancellationToken.None)).Result).Value!;

        // Court1 participó en E1 (1 cancha) y E2 (multicancha) => EventsCount = 2; Court2 solo en E2 => EventsCount = 1 (E3 cancelado excluido)
        var c1Row = cs.Courts.Single(c => c.CourtId == court1.Id);
        var c2Row = cs.Courts.Single(c => c.CourtId == court2.Id);
        Assert.Equal(2, c1Row.EventsCount);
        Assert.Equal(1, c2Row.EventsCount);

        var rec = cs.CourtReconciliation;
        Assert.Equal(4, rec.Sources.Count);
        Assert.Equal(k.ValidValueAmount, rec.TotalComplexValidValueAmount);
        Assert.Equal(k.ValidNetCollectedAmount, rec.TotalComplexValidNetCollectedAmount);
        Assert.Equal(k.ValidOutstandingDebtAmount, rec.TotalComplexValidOutstandingDebtAmount);
        Assert.Equal(k.CancelledNetRetainedAmount, rec.TotalComplexCancelledNetRetainedAmount);
        Assert.Equal(k.TotalNetCollectedAmount, rec.TotalComplexTotalNetCollectedAmount);
        // Conciliación directa tabla de canchas + ítems a nivel complejo == total complejo
        Assert.Equal(
            rec.TotalComplexValidValueAmount,
            rec.DirectCourtsValidValueAmount + rec.MultiCourtEventsValidValueAmount + rec.UnassignedMatchesValidValueAmount + rec.TournamentRegistrationsValidValueAmount);
        Assert.Equal(
            rec.TotalComplexTotalNetCollectedAmount,
            rec.DirectCourtsTotalNetCollectedAmount
            + rec.MultiCourtEventsValidNetCollectedAmount + rec.MultiCourtEventsCancelledNetRetainedAmount
            + rec.UnassignedMatchesValidNetCollectedAmount + rec.UnassignedMatchesCancelledNetRetainedAmount
            + rec.TournamentRegistrationsValidNetCollectedAmount + rec.TournamentRegistrationsCancelledNetRetainedAmount);

        // Deportes reconcilian 100% con Overview
        Assert.Equal(k.ValidValueAmount, cs.Sports.Sum(s => s.ValidValueAmount));
        Assert.Equal(k.ValidNetCollectedAmount, cs.Sports.Sum(s => s.ValidNetCollectedAmount));
        Assert.Equal(k.ValidOutstandingDebtAmount, cs.Sports.Sum(s => s.ValidOutstandingDebtAmount));
        Assert.Equal(k.CancelledNetRetainedAmount, cs.Sports.Sum(s => s.CancelledNetRetainedAmount));
        Assert.Equal(k.TotalNetCollectedAmount, cs.Sports.Sum(s => s.TotalNetCollectedAmount));
        Assert.Contains(cs.DemandHeatmap, h => h.DayOfWeek == 6 && h.Hour == 23 && h.ActivitiesCount >= 1);

        // ============================================================
        // 3. TOURNAMENTS & EVENTS — Conciliación fila por fila y drafts/cancelados
        // ============================================================
        var te = Assert.IsType<Ok<StatisticsTournamentsEventsResponse>>(
            (await _statisticsService.GetTournamentsEventsAsync(_complexA, query, CancellationToken.None)).Result).Value!;

        // T4 (draft vacío) NO aparece; T5 (draft con equipo) SÍ aparece
        Assert.DoesNotContain(te.Tournaments, t => t.TournamentId == t4DraftEmpty.Id);
        var t5Row = Assert.Single(te.Tournaments, t => t.TournamentId == t5DraftWithTeam.Id);
        Assert.Equal(50000m, t5Row.ValidValueAmount);
        Assert.Equal(50000m, t5Row.ValidOutstandingDebtAmount);

        // T2 (iniciado en junio con partido en julio): $0 reg, $40k match, $20k cobrado, $20k pendiente
        var t2Row = Assert.Single(te.Tournaments, t => t.TournamentId == t2.Id);
        Assert.Equal(0m, t2Row.RegistrationValidValueAmount);
        Assert.Equal(40000m, t2Row.MatchFeesValidValueAmount);
        Assert.Equal(40000m, t2Row.ValidValueAmount);
        Assert.Equal(20000m, t2Row.ValidNetCollectedAmount);
        Assert.Equal(20000m, t2Row.ValidOutstandingDebtAmount);

        // T1 (con reembolso comercial -$10k en reg): $130k valor, $120k neto, $10k ServiceRefund, $0 deuda!
        var t1Row = Assert.Single(te.Tournaments, t => t.TournamentId == t1.Id);
        Assert.Equal(130000m, t1Row.ValidValueAmount);
        Assert.Equal(120000m, t1Row.ValidNetCollectedAmount);
        Assert.Equal(10000m, t1Row.ValidServiceRefundAmount);
        Assert.Equal(0m, t1Row.ValidOutstandingDebtAmount);

        // T3 (cancelado): $0 valor vigente, $0 deuda, $25k retenido ($40k - $15k)
        var t3Row = Assert.Single(te.Tournaments, t => t.TournamentId == t3.Id);
        Assert.True(t3Row.IsCancelled);
        Assert.Equal(0m, t3Row.ValidValueAmount);
        Assert.Equal(0m, t3Row.ValidOutstandingDebtAmount);
        Assert.Equal(25000m, t3Row.CancelledNetRetainedAmount);

        // Resumen Torneos == fila "tournaments" de Overview
        var overviewTour = overview.ActivityBreakdown.Single(a => a.ActivityType == "tournaments");
        Assert.Equal(overviewTour.ValidValueAmount, te.TournamentsSummary.ValidValueAmount);
        Assert.Equal(overviewTour.ValidNetCollectedAmount, te.TournamentsSummary.ValidNetCollectedAmount);
        Assert.Equal(overviewTour.ValidOutstandingDebtAmount, te.TournamentsSummary.ValidOutstandingDebtAmount);
        Assert.Equal(overviewTour.CancelledNetRetainedAmount, te.TournamentsSummary.CancelledNetRetainedAmount);
        Assert.Equal(overviewTour.TotalNetCollectedAmount, te.TournamentsSummary.TotalNetCollectedAmount);

        // Eventos: E3 cancelado preserva OriginalFinalPrice=$300k, ValidValue=$0, RetainedAmount=$200k; EventsByType == ValidNetCollected
        var e3Row = Assert.Single(te.Events, e => e.EventId == e3.Id);
        Assert.Equal("cancelled", e3Row.Status);
        Assert.Equal(300000m, e3Row.OriginalFinalPrice);
        Assert.Equal(0m, e3Row.ValidValueAmount);
        Assert.Equal(0m, e3Row.OutstandingDebtAmount);
        Assert.Equal(200000m, e3Row.RetainedAmount);
        Assert.Equal(te.EventsSummary.ValidNetCollectedAmount, te.EventsByType.Sum(x => x.ValidNetCollectedAmount));
        Assert.Equal(200000m, te.EventsSummary.CancelledNetRetainedAmount);
        Assert.Equal(440000m, te.EventsSummary.TotalNetCollectedAmount);

        // ============================================================
        // 4. CUSTOMERS & COUPONS — Cliente con solo cancelación excluido de vigentes
        // ============================================================
        var cc = Assert.IsType<Ok<StatisticsCustomersCouponsResponse>>(
            (await _statisticsService.GetCustomersCouponsAsync(_complexA, query, CancellationToken.None)).Result).Value!;

        Assert.Equal(2, cc.CustomersSummary.ActiveCustomersInPeriodCount); // cust1 y cust2; custOnlyCancelled NO infla activos!
        Assert.DoesNotContain(cc.TopCustomers, c => c.CustomerId == custOnlyCancelled.Id);
        Assert.Equal(1, cc.CouponsSummary.ActiveRedemptionsCount);
        Assert.Equal(1, cc.CouponsSummary.FullyBonifiedBookingsCount);

        // ============================================================
        // 5. PERÍODO VACÍO Y VALIDACIÓN 400
        // ============================================================
        var empty = Assert.IsType<Ok<StatisticsOverviewResponse>>(
            (await _statisticsService.GetOverviewAsync(_complexA,
                new StatisticsQueryRequest(new DateOnly(2029, 1, 1), new DateOnly(2029, 1, 31), null, null, "all"),
                CancellationToken.None)).Result).Value!;
        Assert.Equal(0m, empty.Kpis.ValidValueAmount);
        Assert.Equal(0m, empty.Kpis.CancelledNetRetainedAmount);
        Assert.Equal(0m, empty.Kpis.TotalNetCollectedAmount);
        Assert.Equal(31, empty.RevenueSeries.Count);

        var badRes = await _statisticsService.GetOverviewAsync(_complexA,
            new StatisticsQueryRequest(new DateOnly(2027, 8, 1), new DateOnly(2027, 7, 1), null, null, "all"),
            CancellationToken.None);
        Assert.IsType<BadRequest<ProblemDetails>>(badRes.Result);
    }

    [Fact]
    public async Task Statistics_Overpayments_ReturnedOverpayments_ExcessRefunds_AndPerTeamIsolation_SatisfyAllAlgebraicInvariants()
    {
        // Torneo con 4 equipos ($50.000 inscripción c/u = $200.000) probando todos los casos borde de la descomposición de reembolsos y aislamiento por equipo:
        // - Team 1 (Sobrepago sin devolver): V=50k, G=70k, R=0   => N=70k,  M=50k, D=0,   O=20k, R_serv=0,   R_exc=0,   R_neg=0
        // - Team 2 (Pago parcial aislado):   V=50k, G=10k, R=0   => N=10k,  M=10k, D=40k, O=0,   R_serv=0,   R_exc=0,   R_neg=0 (sobrepago de Team 1 NO tapa deuda de Team 2!)
        // - Team 3 (Sobrepago devuelto):     V=50k, G=65k, R=15k => N=50k,  M=50k, D=0,   O=0,   R_serv=0,   R_exc=15k, R_neg=0
        // - Team 4 (Reembolso > cobrado):    V=50k, G=20k, R=30k => N=-10k, M=0,   D=30k, O=0,   R_serv=20k, R_exc=0,   R_neg=10k
        // Totales esperados:
        //   V = 200k, G = 165k, R = 45k, N = 120k
        //   M = 110k, D = 70k, O = 20k, R_serv = 20k, R_exc = 15k, R_neg = 10k
        //   Chequeos: R_serv+R_exc+R_neg = 20+15+10 = 45 == R; M+R_serv+D = 110+20+70 = 200 == V; M+O-R_neg = 110+20-10 = 120 == N!
        var tour = Assert.IsType<Created<TournamentDetailResponse>>((await _tournamentService.CreateAsync(_complexA, _userId,
            NewLeagueTournamentRequest(_futbolId, "Torneo Casos Borde Financieros", new DateOnly(2027, 9, 10), new DateOnly(2027, 9, 30), 50000m, 10000m), CancellationToken.None)).Result).Value!;

        var team1 = Assert.IsType<Created<TournamentTeamResponse>>((await _tournamentService.CreateTeamAsync(tour.Id, _complexA, _userId,
            NewTeamRequest("Team Overpay", "C1", "111"), CancellationToken.None)).Result).Value!;
        var team2 = Assert.IsType<Created<TournamentTeamResponse>>((await _tournamentService.CreateTeamAsync(tour.Id, _complexA, _userId,
            NewTeamRequest("Team Partial", "C2", "222"), CancellationToken.None)).Result).Value!;
        var team3 = Assert.IsType<Created<TournamentTeamResponse>>((await _tournamentService.CreateTeamAsync(tour.Id, _complexA, _userId,
            NewTeamRequest("Team Returned", "C3", "333"), CancellationToken.None)).Result).Value!;
        var team4 = Assert.IsType<Created<TournamentTeamResponse>>((await _tournamentService.CreateTeamAsync(tour.Id, _complexA, _userId,
            NewTeamRequest("Team ExcessRefund", "C4", "444"), CancellationToken.None)).Result).Value!;

        // Team 1: +70k
        await _tournamentService.RecordPaymentAsync(tour.Id, team1.Id, _complexA, _userId,
            new RecordTournamentPaymentRequest(null, "registration", "payment", "transfer", 70000m, null, null), CancellationToken.None);
        // Team 2: +10k
        await _tournamentService.RecordPaymentAsync(tour.Id, team2.Id, _complexA, _userId,
            new RecordTournamentPaymentRequest(null, "registration", "payment", "cash", 10000m, null, null), CancellationToken.None);
        // Team 3: +65k, -15k
        await _tournamentService.RecordPaymentAsync(tour.Id, team3.Id, _complexA, _userId,
            new RecordTournamentPaymentRequest(null, "registration", "payment", "transfer", 65000m, null, null), CancellationToken.None);
        await _tournamentService.RecordPaymentAsync(tour.Id, team3.Id, _complexA, _userId,
            new RecordTournamentPaymentRequest(null, "registration", "refund", "transfer", -15000m, null, "Vuelto sobrepago"), CancellationToken.None);
        // Team 4: +20k, -30k
        await _tournamentService.RecordPaymentAsync(tour.Id, team4.Id, _complexA, _userId,
            new RecordTournamentPaymentRequest(null, "registration", "payment", "cash", 20000m, null, null), CancellationToken.None);
        await _tournamentService.RecordPaymentAsync(tour.Id, team4.Id, _complexA, _userId,
            new RecordTournamentPaymentRequest(null, "registration", "refund", "cash", -30000m, null, "Reembolso excedente"), CancellationToken.None);

        var query = new StatisticsQueryRequest(new DateOnly(2027, 9, 1), new DateOnly(2027, 9, 30), null, null, "all");

        var overview = Assert.IsType<Ok<StatisticsOverviewResponse>>(
            (await _statisticsService.GetOverviewAsync(_complexA, query, CancellationToken.None)).Result).Value!;
        var te = Assert.IsType<Ok<StatisticsTournamentsEventsResponse>>(
            (await _statisticsService.GetTournamentsEventsAsync(_complexA, query, CancellationToken.None)).Result).Value!;
        var cs = Assert.IsType<Ok<StatisticsCourtsSportsResponse>>(
            (await _statisticsService.GetCourtsSportsAsync(_complexA, query, CancellationToken.None)).Result).Value!;

        var k = overview.Kpis;
        Assert.Equal(200000m, k.ValidValueAmount);
        Assert.Equal(165000m, k.ValidGrossCollectedAmount);
        Assert.Equal(45000m, k.ValidRefundsAmount);
        Assert.Equal(20000m, k.ValidServiceRefundAmount);
        Assert.Equal(15000m, k.ValidOverpaymentRefundAmount);
        Assert.Equal(10000m, k.ValidExcessRefundAmount);
        Assert.Equal(110000m, k.ValidNetAppliedAmount);
        Assert.Equal(120000m, k.ValidNetCollectedAmount);
        Assert.Equal(70000m, k.ValidOutstandingDebtAmount);
        Assert.Equal(20000m, k.ValidOverpaymentAmount);

        AssertCanonicalInvariants(
            k.ValidValueAmount, k.ValidGrossCollectedAmount, k.ValidRefundsAmount,
            k.ValidServiceRefundAmount, k.ValidOverpaymentRefundAmount, k.ValidExcessRefundAmount,
            k.ValidNetAppliedAmount, k.ValidNetCollectedAmount, k.ValidOutstandingDebtAmount, k.ValidOverpaymentAmount,
            k.CancelledGrossCollectedAmount, k.CancelledRefundsAmount, k.CancelledNetRetainedAmount,
            k.TotalGrossCollectedAmount, k.TotalRefundsAmount, k.TotalNetCollectedAmount);

        // Coincidencia exacta entre Overview, TournamentsEvents y CourtsSports Reconciliation
        var row = Assert.Single(te.Tournaments, t => t.TournamentId == tour.Id);
        Assert.Equal(k.ValidValueAmount, row.ValidValueAmount);
        Assert.Equal(k.ValidNetAppliedAmount, row.ValidNetAppliedAmount);
        Assert.Equal(k.ValidNetCollectedAmount, row.ValidNetCollectedAmount);
        Assert.Equal(k.ValidOutstandingDebtAmount, row.ValidOutstandingDebtAmount);
        Assert.Equal(k.ValidOverpaymentAmount, row.ValidOverpaymentAmount);
        Assert.Equal(k.ValidServiceRefundAmount, row.ValidServiceRefundAmount);
        Assert.Equal(k.ValidOverpaymentRefundAmount, row.ValidOverpaymentRefundAmount);
        Assert.Equal(k.ValidExcessRefundAmount, row.ValidExcessRefundAmount);

        Assert.Equal(k.ValidValueAmount, cs.CourtReconciliation.TotalComplexValidValueAmount);
        Assert.Equal(k.ValidNetCollectedAmount, cs.CourtReconciliation.TotalComplexValidNetCollectedAmount);
        Assert.Equal(k.ValidOutstandingDebtAmount, cs.CourtReconciliation.TotalComplexValidOutstandingDebtAmount);
        Assert.Equal(k.ValidOverpaymentAmount, cs.CourtReconciliation.TotalComplexValidOverpaymentAmount);
    }
}
