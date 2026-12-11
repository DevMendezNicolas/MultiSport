using Dapper;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Bookings.Models.Dtos;
using MultiSport.Api.Features.Bookings.Repositories;
using MultiSport.Api.Features.Bookings.Services;
using MultiSport.Api.Features.Customers.Models.Dtos;
using MultiSport.Api.Features.Customers.Models.Entities;
using MultiSport.Api.Features.Customers.Repositories;
using MultiSport.Api.Features.Customers.Services;
using MultiSport.Api.Features.Events.Models.Dtos;
using MultiSport.Api.Features.Events.Models.Entities;
using MultiSport.Api.Features.Events.Repositories;
using MultiSport.Api.Features.Events.Services;
using MultiSport.Tests.Infrastructure;
using Xunit;

namespace MultiSport.Tests.Events;

public sealed class EventIntegrationTests : IAsyncLifetime
{
    private IDbConnectionFactory _factory = null!;
    private CustomerService _customerService = null!;
    private BookingService _bookingService = null!;
    private EventService _eventService = null!;
    private Guid _complexA;
    private Guid _complexB;
    private Guid _userId;
    private Guid _sportF5;
    private Guid _court1;
    private Guid _court2;
    private Guid _courtSport1;
    private Guid _customerId;

    private static DateTimeOffset LocalAr(int year, int month, int day, int hour, int minute) =>
        new DateTimeOffset(year, month, day, hour, minute, 0, ComplexTimeHelper.ComplexOffset).ToUniversalTime();

    public async Task InitializeAsync()
    {
        _factory = PostgresTestEnvironment.CreateConnectionFactory();
        _customerService = new CustomerService(new CustomerRepository(_factory), NullLogger<CustomerService>.Instance);
        _bookingService = new BookingService(new BookingRepository(_factory), NullLogger<BookingService>.Instance);
        _eventService = new EventService(new EventRepository(_factory), NullLogger<EventService>.Instance);

        _complexA = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, "evA");
        _complexB = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, "evB");
        _userId = Guid.NewGuid();
        _sportF5 = await PostgresTestEnvironment.EnsureSportAsync(_factory, "Fútbol 5");

        _court1 = await PostgresTestEnvironment.CreateTestCourtAsync(_factory, _complexA, "Cancha Norte");
        _court2 = await PostgresTestEnvironment.CreateTestCourtAsync(_factory, _complexA, "Cancha Sur");

        _courtSport1 = await PostgresTestEnvironment.AddCourtSportAsync(_factory, _court1, _sportF5, 24000m, 60);
        var cs2 = await PostgresTestEnvironment.AddCourtSportAsync(_factory, _court2, _sportF5, 24000m, 60);

        // Configurar horarios operativos todos los días: 09:00-13:00 ($24.000) y 16:00-23:00 ($30.000)
        for (var day = 0; day <= 6; day++)
        {
            await PostgresTestEnvironment.AddPricingRuleAsync(_factory, _courtSport1, day, new TimeOnly(9, 0), new TimeOnly(13, 0), 24000m, 60);
            await PostgresTestEnvironment.AddPricingRuleAsync(_factory, _courtSport1, day, new TimeOnly(16, 0), new TimeOnly(23, 0), 30000m, 60);

            await PostgresTestEnvironment.AddPricingRuleAsync(_factory, cs2, day, new TimeOnly(9, 0), new TimeOnly(13, 0), 24000m, 60);
            await PostgresTestEnvironment.AddPricingRuleAsync(_factory, cs2, day, new TimeOnly(16, 0), new TimeOnly(23, 0), 30000m, 60);
        }

        var cust = await _customerService.CreateAsync(
            _complexA,
            _userId,
            new CreateCustomerRequest(CustomerConstants.Organization, "Eventos Corp S.A.", "30710000001", "1144449999", "eventos@corp.com", null),
            CancellationToken.None);
        _customerId = Assert.IsType<Created<CustomerDetailResponse>>(cust.Result).Value!.Id;
    }

    public async Task DisposeAsync()
    {
        await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, _complexA);
        await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, _complexB);
    }

    [Fact]
    public async Task CreateMultiCourtEvent_OutsideOperatingHours_AndCrossingMidnight_PreservesHistoricalPricesAndGuardsBookings()
    {
        // Evento de 22:00 a 01:00 (cruza medianoche y pasa por fuera de horario 23:00-01:00) en ambas canchas
        var start = LocalAr(2026, 12, 22, 22, 0);
        var end = LocalAr(2026, 12, 23, 1, 0);

        // Por cancha: 22:00-23:00 = $30.000 + 23:00-01:00 (fuera horario, fallback $24.000/h * 2h) = $48.000 -> $78.000 c/u
        // 2 canchas = $156.000 base + 10% recargo ($15.600) = $171.600 - $11.600 desc fijo = $160.000
        var createRes = await _eventService.CreateAsync(
            _complexA,
            _userId,
            new CreateEventRequest(
                CustomerId: _customerId,
                Title: "Noche Corporativa",
                EventType: EventConstants.TypeCorporate,
                StartTimeUtc: start,
                EndTimeUtc: end,
                CourtIds: [_court1, _court2],
                EstimatedAttendees: 50,
                SurchargePercentage: 10m,
                DiscountType: EventConstants.DiscountFixed,
                DiscountValue: 11600m,
                InitialPaymentAmount: 60000m,
                InitialPaymentMethod: "transfer",
                Notes: "Incluye iluminación"),
            CancellationToken.None);

        var created = Assert.IsType<Created<EventDetailResponse>>(createRes.Result).Value!;
        Assert.Equal(156000m, created.BaseCost);
        Assert.Equal(15600m, created.SurchargeAmount);
        Assert.Equal(11600m, created.DiscountAmount);
        Assert.Equal(160000m, created.FinalPrice);
        Assert.Equal(60000m, created.PaidAmount);
        Assert.Equal(100000m, created.Balance);
        Assert.Equal(2, created.Courts.Count);
        Assert.Single(created.Payments);

        // Verificar que la grilla diaria muestra las reservas técnicas con EventId y TotalPrice = 0
        var grid = (await _bookingService.GetDailyGridAsync(_complexA, new DateOnly(2026, 12, 22), CancellationToken.None)).Result;
        var gridData = Assert.IsType<Ok<DailyGridResponse>>(grid).Value!;
        var eventBookings = gridData.Courts.SelectMany(c => c.Bookings).Where(b => b.EventId == created.Id).ToList();
        Assert.Equal(2, eventBookings.Count);
        Assert.All(eventBookings, b => Assert.Equal(0m, b.TotalPrice));

        // Verificar guardas en BookingService: no se puede cancelar, reprogramar ni cobrar un turno de evento directamente
        var techBookingId = eventBookings[0].Id;
        var badCancel = await _bookingService.CancelBookingAsync(_complexA == Guid.Empty ? Guid.Empty : techBookingId, _complexA, _userId, new CancelBookingRequest("Intento", false, null), CancellationToken.None);
        Assert.IsType<BadRequest<ProblemDetails>>(badCancel.Result);

        var badResched = await _bookingService.RescheduleBookingAsync(techBookingId, _complexA, _userId, new RescheduleBookingRequest(_court1, start.AddHours(1), end.AddHours(1)), CancellationToken.None);
        Assert.IsType<BadRequest<ProblemDetails>>(badResched.Result);

        var badPay = await _bookingService.RecordPaymentAsync(techBookingId, _complexA, _userId, new RecordPaymentRequest(1000m, "cash", "partial", null, null), CancellationToken.None);
        Assert.IsType<BadRequest<ProblemDetails>>(badPay.Result);

        // Cambiar tarifas futuras de la cancha y verificar que el precio histórico del evento permanece inmutable
        await using (var conn = await _factory.CreateConnectionAsync())
        {
            await conn.ExecuteAsync("UPDATE court_pricing_rules SET price = 99999 WHERE court_sport_id = @CsId;", new { CsId = _courtSport1 });
        }

        var reloaded = Assert.IsType<Ok<EventDetailResponse>>((await _eventService.GetDetailByIdAsync(_complexA, created.Id, CancellationToken.None)).Result).Value!;
        Assert.Equal(160000m, reloaded.FinalPrice);
        Assert.Equal(78000m, reloaded.Courts.First(c => c.CourtId == _court1).CalculatedBaseCost);

        // Aislamiento multi-tenant
        var crossDetail = await _eventService.GetDetailByIdAsync(_complexB, created.Id, CancellationToken.None);
        Assert.IsType<NotFound>(crossDetail.Result);
    }

    [Fact]
    public async Task AtomicRollback_WhenOneOfTwoCourtsConflicts_LeavesZeroRowsInserted()
    {
        // Crear reserva comercial en Cancha 2 de 18:00 a 19:00
        var start = LocalAr(2026, 12, 24, 18, 0);
        var bookingRes = await _bookingService.CreateBookingAsync(
            _complexA,
            _userId,
            new CreateBookingRequest(_court2, _sportF5, "Cliente Regular", "1122223333", null, start, start.AddHours(1), null, 0m, null, false, null),
            CancellationToken.None);
        Assert.IsType<Created<BookingResponse>>(bookingRes.Result);

        // Intentar crear evento de 17:00 a 20:00 en Cancha 1 + Cancha 2 -> debe fallar por Cancha 2 y hacer rollback completo
        var eventRes = await _eventService.CreateAsync(
            _complexA,
            _userId,
            new CreateEventRequest(_customerId, "Evento Fallido", EventConstants.TypeBirthday, start.AddHours(-1), start.AddHours(2), [_court1, _court2]),
            CancellationToken.None);
        Assert.IsType<Conflict<ProblemDetails>>(eventRes.Result);

        // Verificar que Cancha 1 quedó 100% libre y no quedó ningún evento creado
        await using var conn = await _factory.CreateConnectionAsync();
        var eventsCount = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM events WHERE complex_id = @ComplexId;", new { ComplexId = _complexA });
        var court1Bookings = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM bookings WHERE court_id = @CourtId AND deleted_at IS NULL;", new { CourtId = _court1 });
        Assert.Equal(0, eventsCount);
        Assert.Equal(0, court1Bookings);
    }

    [Fact]
    public async Task Conflicts_WithOperationalBlock_RecurringRule_TournamentAndOtherEvent_AreAllRejected()
    {
        var baseDate = LocalAr(2026, 12, 25, 10, 0); // Viernes

        // 1. Conflicto con bloqueo operativo
        var blockRes = await _bookingService.CreateBlockAsync(
            _complexA, _userId, new CreateBlockRequest(_court1, baseDate, baseDate.AddHours(1), "Pintura"), CancellationToken.None);
        Assert.IsType<Created<BookingResponse>>(blockRes.Result);

        var vsBlock = await _eventService.CreateAsync(
            _complexA, _userId, new CreateEventRequest(_customerId, "Vs Bloqueo", EventConstants.TypeOther, baseDate, baseDate.AddHours(2), [_court1]), CancellationToken.None);
        Assert.IsType<Conflict<ProblemDetails>>(vsBlock.Result);

        // 2. Conflicto con turno fijo (recurring_booking_rules en Viernes 17:00-18:00 en Cancha 2)
        var recStart = LocalAr(2026, 12, 18, 17, 0);
        var recBooking = await _bookingService.CreateBookingAsync(
            _complexA, _userId, new CreateBookingRequest(_court2, _sportF5, "Fijo Viernes", "1177778888", null, recStart, recStart.AddHours(1), null, 0m, null, true, null), CancellationToken.None);
        Assert.IsType<Created<BookingResponse>>(recBooking.Result);

        // Probar evento el viernes siguiente (2026-12-25) 16:00-19:00 en Cancha 2 -> debe rechazar con 409 mencionando turno fijo
        var vsRecurring = await _eventService.CreateAsync(
            _complexA, _userId, new CreateEventRequest(_customerId, "Vs Fijo", EventConstants.TypeCorporate, LocalAr(2026, 12, 25, 16, 0), LocalAr(2026, 12, 25, 19, 0), [_court2]), CancellationToken.None);
        var recConflict = Assert.IsType<Conflict<ProblemDetails>>(vsRecurring.Result);
        Assert.Contains("turno fijo", recConflict.Value!.Detail!, StringComparison.OrdinalIgnoreCase);

        // 3. Evento válido seguido de intento de segundo evento solapado -> 409 Conflict
        var validStart = LocalAr(2026, 12, 26, 14, 0);
        var firstEvent = await _eventService.CreateAsync(
            _complexA, _userId, new CreateEventRequest(_customerId, "Evento Primero", EventConstants.TypeBirthday, validStart, validStart.AddHours(2), [_court1]), CancellationToken.None);
        Assert.IsType<Created<EventDetailResponse>>(firstEvent.Result);

        var vsEvent = await _eventService.CreateAsync(
            _complexA, _userId, new CreateEventRequest(_customerId, "Evento Solapado", EventConstants.TypeBirthday, validStart.AddHours(1), validStart.AddHours(3), [_court1]), CancellationToken.None);
        Assert.IsType<Conflict<ProblemDetails>>(vsEvent.Result);

        // 4. Conflicto con reserva de partido de torneo (tournament_match_id no nulo)
        var tourneyStart = LocalAr(2026, 12, 26, 18, 0);
        await using (var conn = await _factory.CreateConnectionAsync())
        {
            var tournamentId = Guid.NewGuid();
            var stageId = Guid.NewGuid();
            var matchId = Guid.NewGuid();

            await conn.ExecuteAsync(@"
                INSERT INTO tournaments (id, complex_id, sport_id, name, format, scoring_mode, status, start_date, created_at, updated_at)
                VALUES (@Id, @ComplexId, @SportId, 'Torneo Test Conflicto', 'league', 'goals_points', 'in_progress', '2026-12-01', NOW(), NOW());",
                new { Id = tournamentId, ComplexId = _complexA, SportId = _sportF5 });

            await conn.ExecuteAsync(@"
                INSERT INTO tournament_stages (id, tournament_id, name, stage_type, stage_order, status, created_at, updated_at)
                VALUES (@Id, @TournamentId, 'Fase 1', 'league', 1, 'in_progress', NOW(), NOW());",
                new { Id = stageId, TournamentId = tournamentId });

            await conn.ExecuteAsync(@"
                INSERT INTO tournament_matches (id, tournament_id, stage_id, round_number, match_order, status, created_at, updated_at)
                VALUES (@Id, @TournamentId, @StageId, 1, 1, 'scheduled', NOW(), NOW());",
                new { Id = matchId, TournamentId = tournamentId, StageId = stageId });

            await conn.ExecuteAsync(@"
                INSERT INTO bookings (id, complex_id, court_id, sport_id, customer_name, customer_phone, start_time_utc, end_time_utc, total_price, deposit_amount, status, is_recurring, tournament_match_id, created_at, updated_at)
                VALUES (@Id, @ComplexId, @CourtId, @SportId, 'Partido Oficial', '0000', @StartUtc, @EndUtc, 0, 0, 'confirmed', FALSE, @MatchId, NOW(), NOW());",
                new { Id = Guid.NewGuid(), ComplexId = _complexA, CourtId = _court2, SportId = _sportF5, StartUtc = tourneyStart, EndUtc = tourneyStart.AddHours(1), MatchId = matchId });
        }

        var vsTournament = await _eventService.CreateAsync(
            _complexA, _userId, new CreateEventRequest(_customerId, "Vs Torneo", EventConstants.TypeCorporate, tourneyStart, tourneyStart.AddHours(2), [_court2]), CancellationToken.None);
        var tourneyConflict = Assert.IsType<Conflict<ProblemDetails>>(vsTournament.Result);
        Assert.Contains("torneo", tourneyConflict.Value!.Detail!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task FailedEventUpdate_PreservesOriginalReservationsIntact()
    {
        var start = LocalAr(2026, 12, 29, 10, 0);
        var end = start.AddHours(2);

        var created = Assert.IsType<Created<EventDetailResponse>>((await _eventService.CreateAsync(
            _complexA,
            _userId,
            new CreateEventRequest(_customerId, "Evento Original", EventConstants.TypeCorporate, start, end, [_court1]),
            CancellationToken.None)).Result).Value!;

        // Ocupar Cancha 2 de 18:00 a 19:00 con un turno regular
        var busyStart = LocalAr(2026, 12, 29, 18, 0);
        Assert.IsType<Created<BookingResponse>>((await _bookingService.CreateBookingAsync(
            _complexA,
            _userId,
            new CreateBookingRequest(_court2, _sportF5, "Ocupado", "1199990000", null, busyStart, busyStart.AddHours(1), null, 0m, null, false, null),
            CancellationToken.None)).Result);

        // Intentar mover el evento a Cancha 1 + Cancha 2 en 18:00-20:00 -> debe fallar por Cancha 2 y mantener Cancha 1 en 10:00-12:00
        var failedUpdate = await _eventService.UpdateAsync(
            _complexA,
            _userId,
            created.Id,
            new UpdateEventRequest(_customerId, "Evento Fallido", EventConstants.TypeCorporate, busyStart, busyStart.AddHours(2), [_court1, _court2]),
            CancellationToken.None);
        Assert.IsType<Conflict<ProblemDetails>>(failedUpdate.Result);

        // Confirmar que la reserva técnica original en Cancha 1 (10:00-12:00) sigue activa e intacta
        await using var conn = await _factory.CreateConnectionAsync();
        var activeOriginalCount = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM bookings WHERE event_id = @EventId AND court_id = @CourtId AND start_time_utc = @StartUtc AND status = 'confirmed' AND deleted_at IS NULL;",
            new { EventId = created.Id, CourtId = _court1, StartUtc = start });
        Assert.Equal(1, activeOriginalCount);
    }

    [Fact]
    public async Task ConcurrentEventCreation_OnSharedCourt_AllowsExactlyOneAndRejectsOtherWith409()
    {
        var start = LocalAr(2026, 12, 27, 13, 0);
        var end = start.AddHours(3);

        var service1 = new EventService(new EventRepository(_factory), NullLogger<EventService>.Instance);
        var service2 = new EventService(new EventRepository(_factory), NullLogger<EventService>.Instance);

        var req1 = new CreateEventRequest(_customerId, "Concurrente A", EventConstants.TypeCorporate, start, end, [_court1, _court2]);
        var req2 = new CreateEventRequest(_customerId, "Concurrente B", EventConstants.TypeCorporate, start, end, [_court2, _court1]);

        var results = await Task.WhenAll(
            service1.CreateAsync(_complexA, _userId, req1, CancellationToken.None),
            service2.CreateAsync(_complexA, _userId, req2, CancellationToken.None));

        var createdCount = results.Count(r => r.Result is Created<EventDetailResponse>);
        var conflictCount = results.Count(r => r.Result is Conflict<ProblemDetails>);

        Assert.Equal(1, createdCount);
        Assert.Equal(1, conflictCount);
    }

    [Fact]
    public async Task EditPaymentsAndCancellationWithRefund_UpdatesReservationsAtomicallyAndReleasesCourts()
    {
        var start = LocalAr(2026, 12, 28, 10, 0);
        var end = start.AddHours(2);

        var created = Assert.IsType<Created<EventDetailResponse>>((await _eventService.CreateAsync(
            _complexA,
            _userId,
            new CreateEventRequest(_customerId, "Evento Ciclo Completo", EventConstants.TypeBirthday, start, end, [_court1], InitialPaymentAmount: 10000m, InitialPaymentMethod: "cash"),
            CancellationToken.None)).Result).Value!;

        // Pago parcial adicional
        var payRes = await _eventService.RecordPaymentAsync(
            _complexA,
            _userId,
            created.Id,
            new RecordEventPaymentRequest(15000m, "transfer", EventConstants.PaymentPartial, null, "Segunda cuota"),
            CancellationToken.None);
        Assert.IsType<Ok<EventPaymentResponse>>(payRes.Result);

        // Rechazar pago mayor al saldo pendiente
        var overPay = await _eventService.RecordPaymentAsync(
            _complexA,
            _userId,
            created.Id,
            new RecordEventPaymentRequest(999999m, "cash", EventConstants.PaymentFull, null, null),
            CancellationToken.None);
        Assert.IsType<BadRequest<ProblemDetails>>(overPay.Result);

        // Editar evento: mover horario a 14:00-16:00 y agregar Cancha 2
        var newStart = LocalAr(2026, 12, 28, 14, 0);
        var editRes = await _eventService.UpdateAsync(
            _complexA,
            _userId,
            created.Id,
            new UpdateEventRequest(_customerId, "Evento Editado", EventConstants.TypePrivateSports, newStart, newStart.AddHours(2), [_court1, _court2], 30, 0m, null, 0m, "Ampliado"),
            CancellationToken.None);
        var edited = Assert.IsType<Ok<EventDetailResponse>>(editRes.Result).Value!;
        Assert.Equal(2, edited.Courts.Count);
        Assert.Equal(25000m, edited.PaidAmount);

        // Cancelar evento con reembolso negativo y verificar liberación de ambas canchas
        var cancelRes = await _eventService.CancelAsync(
            _complexA,
            _userId,
            created.Id,
            new CancelEventRequest("Lluvia intensa", RefundPaidAmount: true, RefundMethod: "transfer"),
            CancellationToken.None);
        Assert.IsType<NoContent>(cancelRes.Result);

        var afterCancel = Assert.IsType<Ok<EventDetailResponse>>((await _eventService.GetDetailByIdAsync(_complexA, created.Id, CancellationToken.None)).Result).Value!;
        Assert.Equal(EventConstants.StatusCancelled, afterCancel.Status);
        Assert.Equal(0m, afterCancel.PaidAmount);
        Assert.Contains(afterCancel.Payments, p => p.PaymentType == EventConstants.PaymentRefund && p.Amount == -25000m);

        // Ambas canchas quedaron liberadas: un nuevo evento en el mismo horario debe permitirse
        var reuseSlot = await _eventService.CreateAsync(
            _complexA,
            _userId,
            new CreateEventRequest(_customerId, "Nuevo Evento en Horario Liberado", EventConstants.TypeOther, newStart, newStart.AddHours(2), [_court1, _court2]),
            CancellationToken.None);
        Assert.IsType<Created<EventDetailResponse>>(reuseSlot.Result);
    }
}
