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

namespace MultiSport.Tests.Customers;

public sealed class CustomerSortingAndMetricsIntegrationTests : IAsyncLifetime
{
    private IDbConnectionFactory _factory = null!;
    private CustomerService _customerService = null!;
    private BookingService _bookingService = null!;
    private EventService _eventService = null!;

    private Guid _complexA;
    private Guid _complexB;
    private Guid _userId;
    private Guid _sportId;
    private Guid _courtA1;
    private Guid _courtA2;
    private Guid _courtB1;

    private static DateTimeOffset LocalAr(int year, int month, int day, int hour, int minute) =>
        new DateTimeOffset(year, month, day, hour, minute, 0, ComplexTimeHelper.ComplexOffset).ToUniversalTime();

    public async Task InitializeAsync()
    {
        _factory = PostgresTestEnvironment.CreateConnectionFactory();
        _customerService = new CustomerService(new CustomerRepository(_factory), NullLogger<CustomerService>.Instance);
        _bookingService = new BookingService(new BookingRepository(_factory), NullLogger<BookingService>.Instance);
        _eventService = new EventService(new EventRepository(_factory), NullLogger<EventService>.Instance);

        _complexA = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, "sortA");
        _complexB = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, "sortB");
        _userId = Guid.NewGuid();
        _sportId = await PostgresTestEnvironment.EnsureSportAsync(_factory, "Fútbol 5");

        _courtA1 = await PostgresTestEnvironment.CreateTestCourtAsync(_factory, _complexA, "Cancha Sort 1");
        _courtA2 = await PostgresTestEnvironment.CreateTestCourtAsync(_factory, _complexA, "Cancha Sort 2");
        _courtB1 = await PostgresTestEnvironment.CreateTestCourtAsync(_factory, _complexB, "Cancha Sort B1");

        var cs1 = await PostgresTestEnvironment.AddCourtSportAsync(_factory, _courtA1, _sportId, 20000m, 60);
        var cs2 = await PostgresTestEnvironment.AddCourtSportAsync(_factory, _courtA2, _sportId, 20000m, 60);
        var csB = await PostgresTestEnvironment.AddCourtSportAsync(_factory, _courtB1, _sportId, 20000m, 60);

        for (var day = 0; day <= 6; day++)
        {
            await PostgresTestEnvironment.AddPricingRuleAsync(_factory, cs1, day, new TimeOnly(8, 0), new TimeOnly(23, 0), 20000m, 60);
            await PostgresTestEnvironment.AddPricingRuleAsync(_factory, cs2, day, new TimeOnly(8, 0), new TimeOnly(23, 0), 20000m, 60);
            await PostgresTestEnvironment.AddPricingRuleAsync(_factory, csB, day, new TimeOnly(8, 0), new TimeOnly(23, 0), 20000m, 60);
        }
    }

    public async Task DisposeAsync()
    {
        await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, _complexA);
        await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, _complexB);
    }

    [Fact]
    public async Task CustomerSorting_SupportsAllCriteria_ExcludesCancelled_AvoidsDoubleCountingAndIsolatesTenants()
    {
        // Crear 4 clientes en Complejo A con fechas de alta escalonadas y perfiles de actividad bien diferenciados
        var alpha = Assert.IsType<Created<CustomerDetailResponse>>((await _customerService.CreateAsync(
            _complexA, _userId, new CreateCustomerRequest(CustomerConstants.Individual, "Alpha Sin Actividad", null, "1110000001", null, null), CancellationToken.None)).Result).Value!;
        var beta = Assert.IsType<Created<CustomerDetailResponse>>((await _customerService.CreateAsync(
            _complexA, _userId, new CreateCustomerRequest(CustomerConstants.Organization, "Beta Eventos", null, "1110000002", null, null), CancellationToken.None)).Result).Value!;
        var gamma = Assert.IsType<Created<CustomerDetailResponse>>((await _customerService.CreateAsync(
            _complexA, _userId, new CreateCustomerRequest(CustomerConstants.Individual, "Gamma Tanda Finita", null, "1110000003", null, null), CancellationToken.None)).Result).Value!;
        var delta = Assert.IsType<Created<CustomerDetailResponse>>((await _customerService.CreateAsync(
            _complexA, _userId, new CreateCustomerRequest(CustomerConstants.Individual, "Delta Fijo Legado", null, "1110000004", null, null), CancellationToken.None)).Result).Value!;

        // Cliente en Complejo B para comprobar aislamiento multi-tenant
        var tenantB = Assert.IsType<Created<CustomerDetailResponse>>((await _customerService.CreateAsync(
            _complexB, _userId, new CreateCustomerRequest(CustomerConstants.Individual, "Tenant B Cliente", null, "1110009999", null, null), CancellationToken.None)).Result).Value!;
        Assert.IsType<Created<EventDetailResponse>>((await _eventService.CreateAsync(
            _complexB, _userId, new CreateEventRequest(tenantB.Id, "Evento B", EventConstants.TypeCorporate, LocalAr(2026, 12, 20, 10, 0), LocalAr(2026, 12, 20, 12, 0), [_courtB1], 900000m, InitialPaymentAmount: 900000m, InitialPaymentMethod: "transfer"), CancellationToken.None)).Result);

        // Escalonar created_at en BD para probar created_at ASC/DESC de forma determinística
        await using (var conn = await _factory.CreateConnectionAsync())
        {
            await conn.ExecuteAsync("UPDATE customers SET created_at = @Ts WHERE id = @Id;", new { Id = alpha.Id, Ts = LocalAr(2026, 1, 1, 10, 0) });
            await conn.ExecuteAsync("UPDATE customers SET created_at = @Ts WHERE id = @Id;", new { Id = beta.Id, Ts = LocalAr(2026, 2, 1, 10, 0) });
            await conn.ExecuteAsync("UPDATE customers SET created_at = @Ts WHERE id = @Id;", new { Id = gamma.Id, Ts = LocalAr(2026, 3, 1, 10, 0) });
            await conn.ExecuteAsync("UPDATE customers SET created_at = @Ts WHERE id = @Id;", new { Id = delta.Id, Ts = LocalAr(2026, 4, 1, 10, 0) });
        }

        // ALPHA: 1 turno cancelado con reembolso + 1 evento cancelado con reembolso -> 0 actividades válidas, $0 cobrado neto, LastActivityAt = NULL
        var alphaBooking = Assert.IsType<Created<BookingResponse>>((await _bookingService.CreateBookingAsync(
            _complexA, _userId,
            new CreateBookingRequest(_courtA1, _sportId, alpha.Name, alpha.Phone, null, LocalAr(2026, 12, 20, 9, 0), LocalAr(2026, 12, 20, 10, 0), null, 10000m, "cash", false, null, alpha.Id),
            CancellationToken.None)).Result).Value!;
        Assert.IsType<NoContent>((await _bookingService.CancelBookingAsync(
            alphaBooking.Id, _complexA, _userId, new CancelBookingRequest("Cancelado", RefundDeposit: true, RefundMethod: "cash"), CancellationToken.None)).Result);

        var alphaEvent = Assert.IsType<Created<EventDetailResponse>>((await _eventService.CreateAsync(
            _complexA, _userId,
            new CreateEventRequest(alpha.Id, "Evento Cancelado Alpha", EventConstants.TypeBirthday, LocalAr(2026, 12, 20, 11, 0), LocalAr(2026, 12, 20, 13, 0), [_courtA1], 100000m, InitialPaymentAmount: 40000m, InitialPaymentMethod: "transfer"),
            CancellationToken.None)).Result).Value!;
        Assert.IsType<NoContent>((await _eventService.CancelAsync(
            _complexA, _userId, alphaEvent.Id, new CancelEventRequest("Lluvia", RefundPaidAmount: true, RefundMethod: "transfer"), CancellationToken.None)).Result);

        // BETA: 2 eventos activos (total abonado $150.000 + $100.000 = $250.000) -> 2 eventos, 0 turnos regulares (las reservas técnicas NO se cuentan!), actividad más reciente: 2026-12-28
        Assert.IsType<Created<EventDetailResponse>>((await _eventService.CreateAsync(
            _complexA, _userId,
            new CreateEventRequest(beta.Id, "Evento Beta 1", EventConstants.TypeCorporate, LocalAr(2026, 12, 22, 15, 0), LocalAr(2026, 12, 22, 17, 0), [_courtA1, _courtA2], 200000m, InitialPaymentAmount: 150000m, InitialPaymentMethod: "transfer"),
            CancellationToken.None)).Result);
        Assert.IsType<Created<EventDetailResponse>>((await _eventService.CreateAsync(
            _complexA, _userId,
            new CreateEventRequest(beta.Id, "Evento Beta 2", EventConstants.TypeCorporate, LocalAr(2026, 12, 28, 18, 0), LocalAr(2026, 12, 28, 20, 0), [_courtA1], 120000m, InitialPaymentAmount: 100000m, InitialPaymentMethod: "cash"),
            CancellationToken.None)).Result);

        // GAMMA: 1 tanda semanal finita de 4 semanas -> materializa 4 filas reales en bookings + 1 regla finite_materialized
        // Debe contar: TotalBookings = 4, TotalRecurringRules = 1, TotalActivities = 4 (NO 5! Sin doble conteo!), TotalPaidAmount = $20.000
        var gammaSeries = Assert.IsType<Created<BookingResponse>>((await _bookingService.CreateBookingAsync(
            _complexA, _userId,
            new CreateBookingRequest(_courtA2, _sportId, gamma.Name, gamma.Phone, null, LocalAr(2026, 12, 21, 10, 0), LocalAr(2026, 12, 21, 11, 0), null, 20000m, "cash", true, null, gamma.Id, RecurringWeeks: 4),
            CancellationToken.None)).Result).Value!;
        Assert.NotNull(gammaSeries.RecurringGroupId);

        // DELTA: 1 turno suelto ($15.000 abonado el 2026-12-19, actividad más antigua entre activos) + 2 reglas fijas legadas (generation_mode = 'legacy_infinite')
        // Debe contar: TotalBookings = 1, TotalRecurringRules = 2, TotalActivities = 1 + 0 + 2 = 3, TotalPaidAmount = $15.000
        Assert.IsType<Created<BookingResponse>>((await _bookingService.CreateBookingAsync(
            _complexA, _userId,
            new CreateBookingRequest(_courtA1, _sportId, delta.Name, delta.Phone, null, LocalAr(2026, 12, 19, 10, 0), LocalAr(2026, 12, 19, 11, 0), null, 15000m, "cash", false, null, delta.Id),
            CancellationToken.None)).Result);

        await using (var conn = await _factory.CreateConnectionAsync())
        {
            const string insertLegacyRuleSql = @"
                INSERT INTO recurring_booking_rules (
                    id, complex_id, court_id, sport_id, customer_id, customer_name, customer_phone,
                    day_of_week, start_time, end_time, price, is_active, generation_mode, created_at, updated_at
                ) VALUES (
                    @Id, @ComplexId, @CourtId, @SportId, @CustomerId, @Name, @Phone,
                    @Dow, @Start, @End, 20000, TRUE, 'legacy_infinite', NOW(), NOW()
                );";

            await conn.ExecuteAsync(insertLegacyRuleSql, new { Id = Guid.NewGuid(), ComplexId = _complexA, CourtId = _courtA1, SportId = _sportId, CustomerId = delta.Id, delta.Name, delta.Phone, Dow = 2, Start = new TimeOnly(14, 0), End = new TimeOnly(15, 0) });
            await conn.ExecuteAsync(insertLegacyRuleSql, new { Id = Guid.NewGuid(), ComplexId = _complexA, CourtId = _courtA1, SportId = _sportId, CustomerId = delta.Id, delta.Name, delta.Phone, Dow = 4, Start = new TimeOnly(14, 0), End = new TimeOnly(15, 0) });
        }

        // Helper para consultar ordenamiento
        async Task<PagedCustomersResponse> QuerySorted(string? sortBy, string? sortDir, int page = 1, int pageSize = 20)
        {
            var res = await _customerService.GetPagedAsync(_complexA, null, null, null, page, pageSize, sortBy, sortDir, CancellationToken.None);
            return Assert.IsType<Ok<PagedCustomersResponse>>(res.Result).Value!;
        }

        // Verificar métricas exactas por cliente
        var byNameAsc = await QuerySorted(CustomerSortConstants.SortByName, CustomerSortConstants.DirAsc);
        Assert.Equal(4, byNameAsc.TotalCount);
        Assert.Equal(["Alpha Sin Actividad", "Beta Eventos", "Delta Fijo Legado", "Gamma Tanda Finita"], byNameAsc.Items.Select(i => i.Name).ToArray());

        var alphaRow = byNameAsc.Items.Single(i => i.Id == alpha.Id);
        Assert.Equal(0, alphaRow.TotalBookings);
        Assert.Equal(0, alphaRow.TotalEvents);
        Assert.Equal(0, alphaRow.TotalActivities);
        Assert.Equal(0m, alphaRow.TotalPaidAmount);
        Assert.Null(alphaRow.LastActivityAt);

        var betaRow = byNameAsc.Items.Single(i => i.Id == beta.Id);
        Assert.Equal(0, betaRow.TotalBookings); // Reservas técnicas de eventos NO se cuentan como turnos regulares
        Assert.Equal(2, betaRow.TotalEvents);
        Assert.Equal(2, betaRow.TotalActivities);
        Assert.Equal(250000m, betaRow.TotalPaidAmount);

        var gammaRow = byNameAsc.Items.Single(i => i.Id == gamma.Id);
        Assert.Equal(4, gammaRow.TotalBookings);
        Assert.Equal(1, gammaRow.TotalRecurringRules);
        Assert.Equal(4, gammaRow.TotalActivities); // Tanda finita NO se cuenta doble!
        Assert.Equal(20000m, gammaRow.TotalPaidAmount);

        var deltaRow = byNameAsc.Items.Single(i => i.Id == delta.Id);
        Assert.Equal(1, deltaRow.TotalBookings);
        Assert.Equal(2, deltaRow.TotalRecurringRules);
        Assert.Equal(3, deltaRow.TotalActivities); // 1 booking + 2 legacy_infinite rules
        Assert.Equal(15000m, deltaRow.TotalPaidAmount);

        // 1. Nombre DESC
        var byNameDesc = await QuerySorted(CustomerSortConstants.SortByName, CustomerSortConstants.DirDesc);
        Assert.Equal(["Gamma Tanda Finita", "Delta Fijo Legado", "Beta Eventos", "Alpha Sin Actividad"], byNameDesc.Items.Select(i => i.Name).ToArray());

        // 2. TotalActivities DESC / ASC: Gamma(4), Delta(3), Beta(2), Alpha(0)
        var mostActive = await QuerySorted(CustomerSortConstants.SortByTotalActivities, CustomerSortConstants.DirDesc);
        Assert.Equal(["Gamma Tanda Finita", "Delta Fijo Legado", "Beta Eventos", "Alpha Sin Actividad"], mostActive.Items.Select(i => i.Name).ToArray());

        var leastActive = await QuerySorted(CustomerSortConstants.SortByTotalActivities, CustomerSortConstants.DirAsc);
        Assert.Equal(["Alpha Sin Actividad", "Beta Eventos", "Delta Fijo Legado", "Gamma Tanda Finita"], leastActive.Items.Select(i => i.Name).ToArray());

        // 3. TotalEvents DESC: Beta(2) primero; desempate alfabético entre 0s: Alpha, Delta, Gamma
        var byEvents = await QuerySorted(CustomerSortConstants.SortByTotalEvents, CustomerSortConstants.DirDesc);
        Assert.Equal(["Beta Eventos", "Alpha Sin Actividad", "Delta Fijo Legado", "Gamma Tanda Finita"], byEvents.Items.Select(i => i.Name).ToArray());

        // 4. TotalBookings DESC: Gamma(4), Delta(1), Alpha(0), Beta(0)
        var byBookings = await QuerySorted(CustomerSortConstants.SortByTotalBookings, CustomerSortConstants.DirDesc);
        Assert.Equal(["Gamma Tanda Finita", "Delta Fijo Legado", "Alpha Sin Actividad", "Beta Eventos"], byBookings.Items.Select(i => i.Name).ToArray());

        // 5. TotalRecurringRules DESC: Delta(2), Gamma(1), Alpha(0), Beta(0)
        var byRules = await QuerySorted(CustomerSortConstants.SortByTotalRecurringRules, CustomerSortConstants.DirDesc);
        Assert.Equal(["Delta Fijo Legado", "Gamma Tanda Finita", "Alpha Sin Actividad", "Beta Eventos"], byRules.Items.Select(i => i.Name).ToArray());

        // 6. TotalPaidAmount DESC / ASC: Beta(250k), Gamma(20k), Delta(15k), Alpha(0)
        var byPaidDesc = await QuerySorted(CustomerSortConstants.SortByTotalPaidAmount, CustomerSortConstants.DirDesc);
        Assert.Equal(["Beta Eventos", "Gamma Tanda Finita", "Delta Fijo Legado", "Alpha Sin Actividad"], byPaidDesc.Items.Select(i => i.Name).ToArray());

        var byPaidAsc = await QuerySorted(CustomerSortConstants.SortByTotalPaidAmount, CustomerSortConstants.DirAsc);
        Assert.Equal(["Alpha Sin Actividad", "Delta Fijo Legado", "Gamma Tanda Finita", "Beta Eventos"], byPaidAsc.Items.Select(i => i.Name).ToArray());

        // 7. LastActivityAt DESC y ASC con NULLS LAST obligatorio (Alpha sin actividad siempre último!)
        // Gamma tiene la tanda hasta enero 2027 (4 semanas desde 21 dic -> 11 ene 2027), Beta tiene 28 dic 2026, Delta tiene 19 dic 2026, Alpha es NULL
        var byLastDesc = await QuerySorted(CustomerSortConstants.SortByLastActivityAt, CustomerSortConstants.DirDesc);
        Assert.Equal(["Gamma Tanda Finita", "Beta Eventos", "Delta Fijo Legado", "Alpha Sin Actividad"], byLastDesc.Items.Select(i => i.Name).ToArray());

        var byLastAsc = await QuerySorted(CustomerSortConstants.SortByLastActivityAt, CustomerSortConstants.DirAsc);
        Assert.Equal(["Delta Fijo Legado", "Beta Eventos", "Gamma Tanda Finita", "Alpha Sin Actividad"], byLastAsc.Items.Select(i => i.Name).ToArray());

        // 8. CreatedAt DESC / ASC: Delta (Abr), Gamma (Mar), Beta (Feb), Alpha (Ene)
        var byCreatedDesc = await QuerySorted(CustomerSortConstants.SortByCreatedAt, CustomerSortConstants.DirDesc);
        Assert.Equal(["Delta Fijo Legado", "Gamma Tanda Finita", "Beta Eventos", "Alpha Sin Actividad"], byCreatedDesc.Items.Select(i => i.Name).ToArray());

        var byCreatedAsc = await QuerySorted(CustomerSortConstants.SortByCreatedAt, CustomerSortConstants.DirAsc);
        Assert.Equal(["Alpha Sin Actividad", "Beta Eventos", "Gamma Tanda Finita", "Delta Fijo Legado"], byCreatedAsc.Items.Select(i => i.Name).ToArray());

        // 9. Paginación determinística tras ordenamiento (pageSize = 2)
        var page1 = await QuerySorted(CustomerSortConstants.SortByTotalPaidAmount, CustomerSortConstants.DirDesc, page: 1, pageSize: 2);
        var page2 = await QuerySorted(CustomerSortConstants.SortByTotalPaidAmount, CustomerSortConstants.DirDesc, page: 2, pageSize: 2);
        Assert.Equal(["Beta Eventos", "Gamma Tanda Finita"], page1.Items.Select(i => i.Name).ToArray());
        Assert.Equal(["Delta Fijo Legado", "Alpha Sin Actividad"], page2.Items.Select(i => i.Name).ToArray());

        // 10. Rechazo seguro de sortBy / sortDir inválidos -> 400 BadRequest
        var badSortBy = await _customerService.GetPagedAsync(_complexA, null, null, null, 1, 10, "invalid_column; DROP TABLE customers;", "asc", CancellationToken.None);
        Assert.IsType<BadRequest<ProblemDetails>>(badSortBy.Result);

        var badSortDir = await _customerService.GetPagedAsync(_complexA, null, null, null, 1, 10, "name", "sideways", CancellationToken.None);
        Assert.IsType<BadRequest<ProblemDetails>>(badSortDir.Result);
    }
}
