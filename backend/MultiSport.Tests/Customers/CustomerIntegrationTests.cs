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

public sealed class CustomerIntegrationTests : IAsyncLifetime
{
    private IDbConnectionFactory _factory = null!;
    private CustomerService _customerService = null!;
    private BookingService _bookingService = null!;
    private EventService _eventService = null!;
    private Guid _complexA;
    private Guid _complexB;
    private Guid _userId;

    public async Task InitializeAsync()
    {
        _factory = PostgresTestEnvironment.CreateConnectionFactory();
        _customerService = new CustomerService(new CustomerRepository(_factory), NullLogger<CustomerService>.Instance);
        _bookingService = new BookingService(new BookingRepository(_factory), NullLogger<BookingService>.Instance);
        _eventService = new EventService(new EventRepository(_factory), NullLogger<EventService>.Instance);

        _complexA = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, "custA");
        _complexB = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, "custB");
        _userId = Guid.NewGuid();
    }

    public async Task DisposeAsync()
    {
        await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, _complexA);
        await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, _complexB);
    }

    [Fact]
    public async Task CreateUpdateSearchStatus_AndDocumentUniquenessPerComplex_WorksCorrectly()
    {
        // Crear persona con DNI formateado y organización con CUIT
        var personRes = await _customerService.CreateAsync(
            _complexA,
            _userId,
            new CreateCustomerRequest(CustomerConstants.Individual, "Juan Pérez", "35.123.456", "+5491110001111", "juan@test.com", "VIP"),
            CancellationToken.None);

        var personCreated = Assert.IsType<Created<CustomerDetailResponse>>(personRes.Result).Value!;
        Assert.Equal("35123456", personCreated.DocumentNumber);
        Assert.Equal(CustomerConstants.Individual, personCreated.CustomerType);
        Assert.True(personCreated.IsActive);

        // Duplicado en el mismo complejo -> 409 Conflict
        var dupSameComplex = await _customerService.CreateAsync(
            _complexA,
            _userId,
            new CreateCustomerRequest(CustomerConstants.Individual, "Otro Juan", "35123456", "+5491110002222", null, null),
            CancellationToken.None);
        Assert.IsType<Conflict<ProblemDetails>>(dupSameComplex.Result);

        // Mismo documento en otro complejo -> 201 Created (aislamiento multi-tenant)
        var sameDocOtherComplex = await _customerService.CreateAsync(
            _complexB,
            _userId,
            new CreateCustomerRequest(CustomerConstants.Individual, "Juan Complejo B", "35.123.456", "+5491110003333", null, null),
            CancellationToken.None);
        Assert.IsType<Created<CustomerDetailResponse>>(sameDocOtherComplex.Result);

        // Clientes sin documento (opcional) no colisionan entre sí
        var noDoc1 = await _customerService.CreateAsync(
            _complexA,
            _userId,
            new CreateCustomerRequest(CustomerConstants.Organization, "Acme Corp", null, "+5491110004444", "corp@acme.com", null),
            CancellationToken.None);
        var noDoc2 = await _customerService.CreateAsync(
            _complexA,
            _userId,
            new CreateCustomerRequest(CustomerConstants.Individual, "Ana Sin Doc", "", "+5491110005555", null, null),
            CancellationToken.None);
        Assert.IsType<Created<CustomerDetailResponse>>(noDoc1.Result);
        Assert.IsType<Created<CustomerDetailResponse>>(noDoc2.Result);

        // Búsqueda y paginación
        var pagedRes = await _customerService.GetPagedAsync(_complexA, "Acme", CustomerConstants.Organization, true, 1, 10, null, null, CancellationToken.None);
        var paged = Assert.IsType<Ok<PagedCustomersResponse>>(pagedRes.Result);
        Assert.Equal(1, paged.Value!.TotalCount);
        Assert.Equal("Acme Corp", paged.Value.Items[0].Name);

        // Actualización
        var updatedRes = await _customerService.UpdateAsync(
            _complexA,
            _userId,
            personCreated.Id,
            new UpdateCustomerRequest(CustomerConstants.Individual, "Juan Carlos Pérez", "35123456", "+5491110001111", "juanc@test.com", "Actualizado"),
            CancellationToken.None);
        var updated = Assert.IsType<Ok<CustomerDetailResponse>>(updatedRes.Result).Value!;
        Assert.Equal("Juan Carlos Pérez", updated.Name);

        // Aislamiento multi-tenant: complejo B no puede ver ni modificar cliente de complejo A
        var crossGet = await _customerService.GetDetailByIdAsync(_complexB, personCreated.Id, CancellationToken.None);
        Assert.IsType<NotFound>(crossGet.Result);

        var crossStatus = await _customerService.UpdateStatusAsync(_complexB, _userId, personCreated.Id, new UpdateCustomerStatusRequest(false), CancellationToken.None);
        Assert.IsType<NotFound>(crossStatus.Result);

        // Desactivar y reactivar cliente en complejo A
        var deactivated = await _customerService.UpdateStatusAsync(_complexA, _userId, personCreated.Id, new UpdateCustomerStatusRequest(false), CancellationToken.None);
        Assert.False(Assert.IsType<Ok<CustomerDetailResponse>>(deactivated.Result).Value!.IsActive);
    }

    [Fact]
    public async Task BookingWithSamePhone_DoesNotOverwriteMasterCustomerName_AndAppearsInHistoryWithEvents()
    {
        var sportId = await PostgresTestEnvironment.EnsureSportAsync(_factory, "Futbol 5");
        var courtId = await PostgresTestEnvironment.CreateTestCourtAsync(_factory, _complexA, "Cancha Historial");
        var csId = await PostgresTestEnvironment.AddCourtSportAsync(_factory, courtId, sportId, 20000m, 60);
        // Lunes (1) 09:00 a 23:00
        await PostgresTestEnvironment.AddPricingRuleAsync(_factory, csId, 1, new TimeOnly(9, 0), new TimeOnly(23, 0), 20000m, 60);

        var custRes = await _customerService.CreateAsync(
            _complexA,
            _userId,
            new CreateCustomerRequest(CustomerConstants.Individual, "Nombre Oficial Maestro", "30111222", "1155550001", null, null),
            CancellationToken.None);
        var customer = Assert.IsType<Created<CustomerDetailResponse>>(custRes.Result).Value!;

        // 1. Crear turno usando el MISMO teléfono pero escribiendo un apodo distinto -> NO debe sobrescribir nombre maestro
        var bookingStart = new DateTimeOffset(2026, 12, 21, 10, 0, 0, ComplexTimeHelper.ComplexOffset).ToUniversalTime();
        var bookingEnd = bookingStart.AddHours(1);

        var bookingRes = await _bookingService.CreateBookingAsync(
            _complexA,
            _userId,
            new CreateBookingRequest(
                CourtId: courtId,
                SportId: sportId,
                CustomerName: "Apodo Rápido",
                CustomerPhone: "1155550001",
                CustomerEmail: "nuevo@mail.com",
                StartTimeUtc: bookingStart,
                EndTimeUtc: bookingEnd,
                CustomPrice: null,
                DepositAmount: 5000m,
                PaymentMethod: "cash",
                IsRecurring: true,
                Notes: "Turno fijo lunes"),
            CancellationToken.None);
        var bookingCreated = Assert.IsType<Created<BookingResponse>>(bookingRes.Result).Value!;
        Assert.Equal(customer.Id, bookingCreated.CustomerId);

        var customerAfterBooking = (await _customerService.GetDetailByIdAsync(_complexA, customer.Id, CancellationToken.None)).Result;
        var detail = Assert.IsType<Ok<CustomerDetailResponse>>(customerAfterBooking).Value!;
        Assert.Equal("Nombre Oficial Maestro", detail.Name);
        Assert.Equal("nuevo@mail.com", detail.Email);

        // 2. Crear un evento para el mismo cliente en otro horario
        var eventStart = new DateTimeOffset(2026, 12, 21, 15, 0, 0, ComplexTimeHelper.ComplexOffset).ToUniversalTime();
        var eventRes = await _eventService.CreateAsync(
            _complexA,
            _userId,
            new CreateEventRequest(
                CustomerId: customer.Id,
                Title: "Cumpleaños Maestro",
                EventType: EventConstants.TypeBirthday,
                StartTimeUtc: eventStart,
                EndTimeUtc: eventStart.AddHours(2),
                CourtIds: [courtId],
                CustomBasePrice: 80000m),
            CancellationToken.None);
        Assert.IsType<Created<EventDetailResponse>>(eventRes.Result);

        // 3. Verificar historial cronológico unificado (booking + recurring_rule + event)
        var historyRes = await _customerService.GetHistoryAsync(_complexA, customer.Id, null, CancellationToken.None);
        var history = Assert.IsType<Ok<CustomerHistoryResponse>>(historyRes.Result).Value!;

        Assert.Contains(history.Items, i => i.ActivityType == "booking" && i.Id == bookingCreated.Id);
        Assert.Contains(history.Items, i => i.ActivityType == "recurring_rule");
        Assert.Contains(history.Items, i => i.ActivityType == "event" && i.Title == "Cumpleaños Maestro");
    }
}
