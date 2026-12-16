using Dapper;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MultiSport.Api.Common;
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

public sealed class EventAutoCompletionIntegrationTests : IAsyncLifetime
{
    private IDbConnectionFactory _factory = null!;
    private CustomerService _customerService = null!;
    private EventService _eventService = null!;
    private EventCompletionBackgroundService _backgroundService = null!;
    private ServiceProvider _serviceProvider = null!;

    private Guid _complexA;
    private Guid _complexB;
    private Guid _userId;
    private Guid _sportId;
    private Guid _courtA;
    private Guid _courtB;
    private Guid _customerA;
    private Guid _customerB;

    private static DateTimeOffset LocalAr(int year, int month, int day, int hour, int minute) =>
        new DateTimeOffset(year, month, day, hour, minute, 0, ComplexTimeHelper.ComplexOffset).ToUniversalTime();

    public async Task InitializeAsync()
    {
        _factory = PostgresTestEnvironment.CreateConnectionFactory();
        _customerService = new CustomerService(new CustomerRepository(_factory), NullLogger<CustomerService>.Instance);
        _eventService = new EventService(new EventRepository(_factory), NullLogger<EventService>.Instance);

        var services = new ServiceCollection();
        services.AddSingleton(_factory);
        services.AddScoped<IEventRepository, EventRepository>();
        services.AddScoped<IEventService, EventService>();
        services.AddLogging();
        _serviceProvider = services.BuildServiceProvider();
        _backgroundService = new EventCompletionBackgroundService(
            _serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<EventCompletionBackgroundService>.Instance);

        _complexA = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, "autoCompA");
        _complexB = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, "autoCompB");
        _userId = Guid.NewGuid();
        _sportId = await PostgresTestEnvironment.EnsureSportAsync(_factory, "Futbol 5");

        _courtA = await PostgresTestEnvironment.CreateTestCourtAsync(_factory, _complexA, "Cancha Auto A");
        _courtB = await PostgresTestEnvironment.CreateTestCourtAsync(_factory, _complexB, "Cancha Auto B");
        await PostgresTestEnvironment.AddCourtSportAsync(_factory, _courtA, _sportId, 20000m, 60);
        await PostgresTestEnvironment.AddCourtSportAsync(_factory, _courtB, _sportId, 25000m, 60);

        var custARes = await _customerService.CreateAsync(
            _complexA, _userId, new CreateCustomerRequest(CustomerConstants.Individual, "Cliente Auto A", null, "1100001001", null, null), CancellationToken.None);
        _customerA = Assert.IsType<Created<CustomerDetailResponse>>(custARes.Result).Value!.Id;

        var custBRes = await _customerService.CreateAsync(
            _complexB, _userId, new CreateCustomerRequest(CustomerConstants.Individual, "Cliente Auto B", null, "1100001002", null, null), CancellationToken.None);
        _customerB = Assert.IsType<Created<CustomerDetailResponse>>(custBRes.Result).Value!.Id;
    }

    public async Task DisposeAsync()
    {
        await _serviceProvider.DisposeAsync();
        await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, _complexA);
        await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, _complexB);
    }

    [Fact]
    public async Task AutoCompletion_RespectsFutureOngoingExpiredCancelledCompletedAndIdempotency()
    {
        // Instante de referencia: 2026-12-20 15:00 hora local AR (18:00 UTC)
        var referenceUtc = LocalAr(2026, 12, 20, 15, 0);

        // 1. Evento expirado (10:00 - 12:00) -> debe pasar a completed
        var expiredEvent = Assert.IsType<Created<EventDetailResponse>>((await _eventService.CreateAsync(
            _complexA, _userId,
            new CreateEventRequest(_customerA, "Evento Expirado", EventConstants.TypeBirthday,
                LocalAr(2026, 12, 20, 10, 0), LocalAr(2026, 12, 20, 12, 0), [_courtA], 50000m,
                InitialPaymentAmount: 15000m, InitialPaymentMethod: "cash"),
            CancellationToken.None)).Result).Value!;

        // 2. Evento en curso (14:00 - 16:00) -> debe permanecer confirmed
        var ongoingEvent = Assert.IsType<Created<EventDetailResponse>>((await _eventService.CreateAsync(
            _complexA, _userId,
            new CreateEventRequest(_customerA, "Evento En Curso", EventConstants.TypeCorporate,
                LocalAr(2026, 12, 20, 14, 0), LocalAr(2026, 12, 20, 16, 0), [_courtA], 50000m),
            CancellationToken.None)).Result).Value!;

        // 3. Evento futuro (18:00 - 20:00) -> debe permanecer confirmed
        var futureEvent = Assert.IsType<Created<EventDetailResponse>>((await _eventService.CreateAsync(
            _complexA, _userId,
            new CreateEventRequest(_customerA, "Evento Futuro", EventConstants.TypePrivateSports,
                LocalAr(2026, 12, 20, 18, 0), LocalAr(2026, 12, 20, 20, 0), [_courtA], 50000m),
            CancellationToken.None)).Result).Value!;

        // 4. Evento expirado pero cancelado (07:00 - 09:00) -> debe permanecer cancelled
        var cancelledExpiredEvent = Assert.IsType<Created<EventDetailResponse>>((await _eventService.CreateAsync(
            _complexA, _userId,
            new CreateEventRequest(_customerA, "Evento Cancelado Pasado", EventConstants.TypeOther,
                LocalAr(2026, 12, 20, 7, 0), LocalAr(2026, 12, 20, 9, 0), [_courtA], 50000m),
            CancellationToken.None)).Result).Value!;
        Assert.IsType<NoContent>((await _eventService.CancelAsync(
            _complexA, _userId, cancelledExpiredEvent.Id, new CancelEventRequest("Cancelado antes del cierre", false, null), CancellationToken.None)).Result);

        // Ejecutar barrido automático por primera vez
        var firstSweepCount = await _backgroundService.ExecuteSweepAtAsync(referenceUtc, CancellationToken.None);
        Assert.True(firstSweepCount >= 1);

        var expiredAfter = Assert.IsType<Ok<EventDetailResponse>>((await _eventService.GetDetailByIdAsync(_complexA, expiredEvent.Id, CancellationToken.None)).Result).Value!;
        var ongoingAfter = Assert.IsType<Ok<EventDetailResponse>>((await _eventService.GetDetailByIdAsync(_complexA, ongoingEvent.Id, CancellationToken.None)).Result).Value!;
        var futureAfter = Assert.IsType<Ok<EventDetailResponse>>((await _eventService.GetDetailByIdAsync(_complexA, futureEvent.Id, CancellationToken.None)).Result).Value!;
        var cancelledAfter = Assert.IsType<Ok<EventDetailResponse>>((await _eventService.GetDetailByIdAsync(_complexA, cancelledExpiredEvent.Id, CancellationToken.None)).Result).Value!;

        Assert.Equal(EventConstants.StatusCompleted, expiredAfter.Status);
        Assert.Equal(EventConstants.StatusConfirmed, ongoingAfter.Status);
        Assert.Equal(EventConstants.StatusConfirmed, futureAfter.Status);
        Assert.Equal(EventConstants.StatusCancelled, cancelledAfter.Status);

        // Verificar que snapshots financieros, pagos y reservas técnicas del evento completado permanecen intactos
        Assert.Equal(expiredEvent.FinalPrice, expiredAfter.FinalPrice);
        Assert.Equal(expiredEvent.PaidAmount, expiredAfter.PaidAmount);
        Assert.Single(expiredAfter.Payments);

        await using (var conn = await _factory.CreateConnectionAsync())
        {
            var bookingStatus = await conn.ExecuteScalarAsync<string>(
                "SELECT status FROM bookings WHERE event_id = @EventId AND deleted_at IS NULL LIMIT 1;",
                new { EventId = expiredEvent.Id });
            Assert.Equal("confirmed", bookingStatus);
        }

        // 5 y 6. Idempotencia: segunda ejecución posterior no vuelve a modificar eventos ya completados
        var completedUpdatedAtFirstRun = expiredAfter.UpdatedAt;
        var secondSweepCount = await _backgroundService.ExecuteSweepAtAsync(referenceUtc.AddMinutes(5), CancellationToken.None);
        Assert.Equal(0, secondSweepCount);

        var expiredAfterSecondRun = Assert.IsType<Ok<EventDetailResponse>>((await _eventService.GetDetailByIdAsync(_complexA, expiredEvent.Id, CancellationToken.None)).Result).Value!;
        Assert.Equal(EventConstants.StatusCompleted, expiredAfterSecondRun.Status);
        Assert.Equal(completedUpdatedAtFirstRun, expiredAfterSecondRun.UpdatedAt);
    }

    [Fact]
    public async Task AutoCompletion_RespectsUtcMinus3InstantComparison_AcrossUtcMidnightBoundary()
    {
        // Evento en hora local AR: 2026-12-21 21:00 a 23:30 UTC-3
        // En UTC equivale a: 2026-12-22 00:00 UTC a 2026-12-22 02:30 UTC
        var created = Assert.IsType<Created<EventDetailResponse>>((await _eventService.CreateAsync(
            _complexA, _userId,
            new CreateEventRequest(_customerA, "Evento Nocturno AR", EventConstants.TypeCorporate,
                LocalAr(2026, 12, 21, 21, 0), LocalAr(2026, 12, 21, 23, 30), [_courtA], 60000m),
            CancellationToken.None)).Result).Value!;

        // A las 23:15 local AR (02:15 UTC del día siguiente) ya cambió la fecha UTC, pero el evento sigue en curso
        var beforeEndUtc = LocalAr(2026, 12, 21, 23, 15);
        await _backgroundService.ExecuteSweepAtAsync(beforeEndUtc, CancellationToken.None);

        var stillRunning = Assert.IsType<Ok<EventDetailResponse>>((await _eventService.GetDetailByIdAsync(_complexA, created.Id, CancellationToken.None)).Result).Value!;
        Assert.Equal(EventConstants.StatusConfirmed, stillRunning.Status);

        // Exactamente a las 23:30 local AR (02:30 UTC) ya finalizó -> debe pasar a completed
        var atEndUtc = LocalAr(2026, 12, 21, 23, 30);
        await _backgroundService.ExecuteSweepAtAsync(atEndUtc, CancellationToken.None);

        var finished = Assert.IsType<Ok<EventDetailResponse>>((await _eventService.GetDetailByIdAsync(_complexA, created.Id, CancellationToken.None)).Result).Value!;
        Assert.Equal(EventConstants.StatusCompleted, finished.Status);
    }

    [Fact]
    public async Task AutoCompletion_PreservesMultiTenantIsolationAcrossComplexes()
    {
        var referenceUtc = LocalAr(2026, 12, 22, 13, 0);

        // Complejo A: evento ya terminado (10:00 - 12:00)
        var eventA = Assert.IsType<Created<EventDetailResponse>>((await _eventService.CreateAsync(
            _complexA, _userId,
            new CreateEventRequest(_customerA, "Evento Complejo A", EventConstants.TypeBirthday,
                LocalAr(2026, 12, 22, 10, 0), LocalAr(2026, 12, 22, 12, 0), [_courtA], 50000m),
            CancellationToken.None)).Result).Value!;

        // Complejo B: evento futuro (15:00 - 17:00)
        var eventB = Assert.IsType<Created<EventDetailResponse>>((await _eventService.CreateAsync(
            _complexB, _userId,
            new CreateEventRequest(_customerB, "Evento Complejo B", EventConstants.TypeBirthday,
                LocalAr(2026, 12, 22, 15, 0), LocalAr(2026, 12, 22, 17, 0), [_courtB], 50000m),
            CancellationToken.None)).Result).Value!;

        await _backgroundService.ExecuteSweepAtAsync(referenceUtc, CancellationToken.None);

        var detailA = Assert.IsType<Ok<EventDetailResponse>>((await _eventService.GetDetailByIdAsync(_complexA, eventA.Id, CancellationToken.None)).Result).Value!;
        var detailB = Assert.IsType<Ok<EventDetailResponse>>((await _eventService.GetDetailByIdAsync(_complexB, eventB.Id, CancellationToken.None)).Result).Value!;

        Assert.Equal(EventConstants.StatusCompleted, detailA.Status);
        Assert.Equal(EventConstants.StatusConfirmed, detailB.Status);
        Assert.IsType<NotFound>((await _eventService.GetDetailByIdAsync(_complexB, eventA.Id, CancellationToken.None)).Result);
        Assert.IsType<NotFound>((await _eventService.GetDetailByIdAsync(_complexA, eventB.Id, CancellationToken.None)).Result);
    }

    [Fact]
    public async Task ConcurrentCancellation_IsNeverOverwrittenByAutoCompletion()
    {
        var created = Assert.IsType<Created<EventDetailResponse>>((await _eventService.CreateAsync(
            _complexA, _userId,
            new CreateEventRequest(_customerA, "Evento Carrera Cancelación", EventConstants.TypeCorporate,
                LocalAr(2026, 12, 23, 10, 0), LocalAr(2026, 12, 23, 12, 0), [_courtA], 50000m),
            CancellationToken.None)).Result).Value!;

        var sweepUtc = LocalAr(2026, 12, 23, 12, 5);

        // Simular contención real de fila en PostgreSQL:
        // Transacción 1 toma el bloqueo de la fila al cancelar; mientras mantiene el bloqueo abierto,
        // el barrido automático intenta completar el mismo evento en paralelo.
        await using var cancelConn = await _factory.CreateConnectionAsync();
        await using var cancelTx = await cancelConn.BeginTransactionAsync();

        await cancelConn.ExecuteAsync(
            @"UPDATE events
              SET status = 'cancelled', cancellation_reason = 'Cancelación concurrente', updated_at = @Now
              WHERE id = @EventId AND complex_id = @ComplexId AND status = 'confirmed';",
            new { EventId = created.Id, ComplexId = _complexA, Now = sweepUtc },
            transaction: cancelTx);

        // Lanzar el barrido automático mientras la cancelación todavía no hizo commit (bloqueado a nivel fila)
        var sweepTask = _backgroundService.ExecuteSweepAtAsync(sweepUtc, CancellationToken.None);

        // Dar margen para que PostgreSQL encole el UPDATE del barrido esperando el lock de la fila
        await Task.Delay(150);

        // Confirmar la cancelación -> PostgreSQL re-evalúa WHERE status = 'confirmed' y debe descartar la fila
        await cancelTx.CommitAsync();
        await sweepTask;

        var finalDetail = Assert.IsType<Ok<EventDetailResponse>>((await _eventService.GetDetailByIdAsync(_complexA, created.Id, CancellationToken.None)).Result).Value!;
        Assert.Equal(EventConstants.StatusCancelled, finalDetail.Status);
    }
}
