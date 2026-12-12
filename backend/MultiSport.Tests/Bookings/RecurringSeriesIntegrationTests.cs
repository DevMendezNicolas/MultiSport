using Dapper;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Bookings.Models.Dtos;
using MultiSport.Api.Features.Bookings.Repositories;
using MultiSport.Api.Features.Bookings.Services;
using MultiSport.Api.Features.Bookings.Validators;
using MultiSport.Tests.Infrastructure;
using Xunit;

namespace MultiSport.Tests.Bookings;

public sealed class RecurringSeriesIntegrationTests : IAsyncLifetime
{
    private IDbConnectionFactory _factory = null!;
    private IBookingService _bookingService = null!;

    private Guid _complexId;
    private Guid _court1;
    private Guid _court2;
    private Guid _sportId;
    private readonly Guid _userId = Guid.NewGuid();

    public async Task InitializeAsync()
    {
        _factory = PostgresTestEnvironment.CreateConnectionFactory();
        _bookingService = new BookingService(new BookingRepository(_factory), NullLogger<BookingService>.Instance);

        _complexId = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, $"Series-{Guid.NewGuid():N}");
        _sportId = await PostgresTestEnvironment.EnsureSportAsync(_factory, "Futbol 5");

        _court1 = await PostgresTestEnvironment.CreateTestCourtAsync(_factory, _complexId, "Cancha Serie 1");
        _court2 = await PostgresTestEnvironment.CreateTestCourtAsync(_factory, _complexId, "Cancha Serie 2");

        var cs1 = await PostgresTestEnvironment.AddCourtSportAsync(_factory, _court1, _sportId, 20000m, 60);
        var cs2 = await PostgresTestEnvironment.AddCourtSportAsync(_factory, _court2, _sportId, 20000m, 60);

        for (var day = 0; day <= 6; day++)
        {
            await PostgresTestEnvironment.AddPricingRuleAsync(_factory, cs1, day, new TimeOnly(8, 0), new TimeOnly(23, 0), 20000m, 60);
            await PostgresTestEnvironment.AddPricingRuleAsync(_factory, cs2, day, new TimeOnly(8, 0), new TimeOnly(23, 0), 20000m, 60);
        }
    }

    public async Task DisposeAsync()
    {
        if (_complexId != Guid.Empty)
        {
            await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, _complexId);
        }
    }

    private static DateTimeOffset LocalAr(int year, int month, int day, int hour, int minute = 0) =>
        new DateTimeOffset(year, month, day, hour, minute, 0, ComplexTimeHelper.ComplexOffset).ToUniversalTime();

    [Theory]
    [InlineData(4, true)]
    [InlineData(8, true)]
    [InlineData(12, true)]
    [InlineData(2, false)]
    [InlineData(6, false)]
    [InlineData(16, false)]
    public void Validators_AllowOnly4_8_12Weeks(int weeks, bool expectedValid)
    {
        var createValidator = new CreateBookingRequestValidator();
        var start = LocalAr(2027, 1, 7, 20, 0);
        var createReq = new CreateBookingRequest(
            _court1, _sportId, "Juan Perez", "1155551234", null,
            start, start.AddHours(1), 20000m, 5000m, "cash",
            IsRecurring: true, Notes: null, RecurringWeeks: weeks);

        Assert.Equal(expectedValid, createValidator.Validate(createReq).IsValid);

        var extendValidator = new ExtendRecurringSeriesRequestValidator();
        Assert.Equal(expectedValid, extendValidator.Validate(new ExtendRecurringSeriesRequest(weeks)).IsValid);
    }

    [Fact]
    public async Task CreateSeries_MaterializesRealRows_AppliesDepositOnlyToFirst_AndTracksLastActiveTurn()
    {
        // Jueves 07/01/2027 20:00 -> 4 semanas (07/01, 14/01, 21/01, 28/01)
        var start = LocalAr(2027, 1, 7, 20, 0);
        var createRes = await _bookingService.CreateBookingAsync(
            _complexId,
            _userId,
            new CreateBookingRequest(
                _court1, _sportId, "Lucas Gomez", "1144440001", null,
                start, start.AddHours(1), 18000m, 9000m, "cash",
                IsRecurring: true, Notes: "Tanda jueves", RecurringWeeks: 4),
            CancellationToken.None);

        var firstBooking = Assert.IsType<Created<BookingResponse>>(createRes.Result).Value!;
        Assert.True(firstBooking.IsRecurring);
        Assert.NotNull(firstBooking.RecurringGroupId);
        Assert.NotNull(firstBooking.SeriesInfo);
        Assert.Equal(1, firstBooking.SeriesInfo!.Position);
        Assert.Equal(4, firstBooking.SeriesInfo.ActiveTotal);
        Assert.False(firstBooking.SeriesInfo.IsLastInSeries);
        Assert.Equal(9000m, firstBooking.DepositAmount);

        // Verificar grilla en semana 1, semana 4 (Último) y semana 5 (Libre, sin fantasma)
        var gridW4 = (await _bookingService.GetDailyGridAsync(_complexId, new DateOnly(2027, 1, 28), CancellationToken.None)).Result;
        var w4Booking = Assert.Single(Assert.IsType<Ok<DailyGridResponse>>(gridW4).Value!.Courts.First(c => c.CourtId == _court1).Bookings);
        Assert.Equal(4, w4Booking.SeriesPosition);
        Assert.Equal(4, w4Booking.SeriesTotal);
        Assert.True(w4Booking.IsLastInSeries);
        Assert.Equal(0m, w4Booking.DepositAmount);
        Assert.Equal(18000m, w4Booking.TotalPrice);
        Assert.Equal("pending", w4Booking.Status);

        var gridW5 = (await _bookingService.GetDailyGridAsync(_complexId, new DateOnly(2027, 2, 4), CancellationToken.None)).Result;
        Assert.Empty(Assert.IsType<Ok<DailyGridResponse>>(gridW5).Value!.Courts.First(c => c.CourtId == _court1).Bookings);

        // Cancelar el 4to turno -> el 3ro (21/01) pasa a ser 3/3 y Último automáticamente
        var cancelW4 = await _bookingService.CancelBookingAsync(
            w4Booking.Id, _complexId, _userId, new CancelBookingRequest("Viaje", false, null), CancellationToken.None);
        Assert.IsType<NoContent>(cancelW4.Result);

        var gridW3 = (await _bookingService.GetDailyGridAsync(_complexId, new DateOnly(2027, 1, 21), CancellationToken.None)).Result;
        var w3Booking = Assert.Single(Assert.IsType<Ok<DailyGridResponse>>(gridW3).Value!.Courts.First(c => c.CourtId == _court1).Bookings);
        Assert.Equal(3, w3Booking.SeriesPosition);
        Assert.Equal(3, w3Booking.SeriesTotal);
        Assert.True(w3Booking.IsLastInSeries);
    }

    [Fact]
    public async Task ConflictsOnFutureWeek_RejectsAllOrNothingByDefault_AndCreatesAvailableWhenSkipConflictsTrue()
    {
        // Ocupar semana 2 (Viernes 15/01/2027 19:00)
        var week2Start = LocalAr(2027, 1, 15, 19, 0);
        var blocker = await _bookingService.CreateBookingAsync(
            _complexId,
            _userId,
            new CreateBookingRequest(
                _court1, _sportId, "Cliente Choque", "1144440099", null,
                week2Start, week2Start.AddHours(1), 20000m, 0m, null,
                IsRecurring: false, Notes: null),
            CancellationToken.None);
        Assert.IsType<Created<BookingResponse>>(blocker.Result);

        // Intentar tanda de 4 semanas desde Viernes 08/01/2027 sin skipConflicts -> 409 Conflict con detalle de conflictos
        var week1Start = LocalAr(2027, 1, 8, 19, 0);
        var conflictRes = await _bookingService.CreateBookingAsync(
            _complexId,
            _userId,
            new CreateBookingRequest(
                _court1, _sportId, "Cliente Tanda", "1144440002", null,
                week1Start, week1Start.AddHours(1), 20000m, 0m, null,
                IsRecurring: true, Notes: null, RecurringWeeks: 4, SkipConflicts: false),
            CancellationToken.None);

        var problem = Assert.IsType<Conflict<ProblemDetails>>(conflictRes.Result).Value!;
        Assert.True(problem.Extensions.ContainsKey("conflicts"));

        // Reintentar con SkipConflicts = true -> crea 3 turnos (08/01, 22/01, 29/01) y reporta 15/01 omitido
        var skippedRes = await _bookingService.CreateBookingAsync(
            _complexId,
            _userId,
            new CreateBookingRequest(
                _court1, _sportId, "Cliente Tanda", "1144440002", null,
                week1Start, week1Start.AddHours(1), 20000m, 0m, null,
                IsRecurring: true, Notes: null, RecurringWeeks: 4, SkipConflicts: true),
            CancellationToken.None);

        var created = Assert.IsType<Created<BookingResponse>>(skippedRes.Result).Value!;
        Assert.Equal(3, created.SeriesInfo!.ActiveTotal);
        Assert.NotNull(created.SkippedDates);
        Assert.Contains(new DateOnly(2027, 1, 15), created.SkippedDates!);
    }

    [Fact]
    public async Task ExtendAndBulkCancelSeries_UsesOriginalPatternAfterReschedule_AndPreservesAppendOnlyPayments()
    {
        // Crear tanda de 4 semanas los Martes 21:00 en Cancha 1 (05/01, 12/01, 19/01, 26/01)
        var start = LocalAr(2027, 1, 5, 21, 0);
        var createRes = await _bookingService.CreateBookingAsync(
            _complexId,
            _userId,
            new CreateBookingRequest(
                _court1, _sportId, "Martin Silva", "1144440003", null,
                start, start.AddHours(1), 20000m, 10000m, "transfer",
                IsRecurring: true, Notes: null, RecurringWeeks: 4),
            CancellationToken.None);

        var first = Assert.IsType<Created<BookingResponse>>(createRes.Result).Value!;
        var groupId = first.RecurringGroupId!.Value;

        // Reprogramar el 4to turno (Martes 26/01 -> Miércoles 27/01 en Cancha 2)
        var gridW4 = (await _bookingService.GetDailyGridAsync(_complexId, new DateOnly(2027, 1, 26), CancellationToken.None)).Result;
        var w4Booking = Assert.Single(Assert.IsType<Ok<DailyGridResponse>>(gridW4).Value!.Courts.First(c => c.CourtId == _court1).Bookings);

        var movedStart = LocalAr(2027, 1, 27, 18, 0);
        var rescheduleRes = await _bookingService.RescheduleBookingAsync(
            w4Booking.Id,
            _complexId,
            _userId,
            new RescheduleBookingRequest(_court2, movedStart, movedStart.AddHours(1)),
            CancellationToken.None);
        Assert.IsType<Ok<BookingResponse>>(rescheduleRes.Result);

        // Extender +4 semanas con nuevo precio $22.000 -> debe seguir el patrón original (Martes 21:00 en Cancha 1: 02/02, 09/02, 16/02, 23/02)
        var extendRes = await _bookingService.ExtendRecurringSeriesAsync(
            groupId,
            _complexId,
            _userId,
            new ExtendRecurringSeriesRequest(4, 22000m, false),
            CancellationToken.None);

        var ext = Assert.IsType<Ok<ExtendRecurringSeriesResponse>>(extendRes.Result).Value!;
        Assert.Equal(4, ext.CreatedCount);
        Assert.Equal(8, ext.NewActiveTotal);

        var gridExtFirst = (await _bookingService.GetDailyGridAsync(_complexId, new DateOnly(2027, 2, 2), CancellationToken.None)).Result;
        var extFirstBooking = Assert.Single(Assert.IsType<Ok<DailyGridResponse>>(gridExtFirst).Value!.Courts.First(c => c.CourtId == _court1).Bookings);
        Assert.Equal(5, extFirstBooking.SeriesPosition);
        Assert.Equal(8, extFirstBooking.SeriesTotal);
        Assert.False(extFirstBooking.IsLastInSeries);
        Assert.Equal(22000m, extFirstBooking.TotalPrice);

        var gridExtLast = (await _bookingService.GetDailyGridAsync(_complexId, new DateOnly(2027, 2, 23), CancellationToken.None)).Result;
        var extLastBooking = Assert.Single(Assert.IsType<Ok<DailyGridResponse>>(gridExtLast).Value!.Courts.First(c => c.CourtId == _court1).Bookings);
        Assert.Equal(8, extLastBooking.SeriesPosition);
        Assert.True(extLastBooking.IsLastInSeries);

        // Cancelar toda la tanda futura desde semana 1 (con reembolso de señas)
        var cancelBulkRes = await _bookingService.CancelFutureSeriesAsync(
            groupId,
            _complexId,
            _userId,
            new CancelFutureSeriesRequest(start, "Cliente dio de baja la tanda", RefundDeposits: true, RefundMethod: "transfer"),
            CancellationToken.None);

        var cancelled = Assert.IsType<Ok<CancelFutureSeriesResponse>>(cancelBulkRes.Result).Value!;
        Assert.Equal(8, cancelled.CancelledCount);

        // Verificar política append-only: el pago original sigue existiendo y se sumó el reembolso negativo
        await using var conn = await _factory.CreateConnectionAsync();
        var sumPayments = await conn.ExecuteScalarAsync<decimal>(
            "SELECT COALESCE(SUM(amount), 0) FROM payments WHERE booking_id = @BookingId;",
            new { BookingId = first.Id });
        var countPayments = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM payments WHERE booking_id = @BookingId;",
            new { BookingId = first.Id });

        Assert.Equal(2, countPayments);
        Assert.Equal(0m, sumPayments);
    }
}
