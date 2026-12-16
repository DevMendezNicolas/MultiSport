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
using MultiSport.Tests.Infrastructure;
using Xunit;

namespace MultiSport.Tests.Coupons;

public sealed class CouponIntegrationTests : IAsyncLifetime
{
    private IDbConnectionFactory _factory = null!;
    private ICouponRepository _couponRepository = null!;
    private ICouponService _couponService = null!;
    private IBookingService _bookingService = null!;

    private Guid _complexId;
    private Guid _courtId;
    private Guid _futbolId;
    private Guid _padelId;
    private Guid _customerAId;
    private Guid _customerBId;
    private Guid _customerCId;
    private readonly Guid _userId = Guid.NewGuid();

    public async Task InitializeAsync()
    {
        _factory = PostgresTestEnvironment.CreateConnectionFactory();
        _couponRepository = new CouponRepository(_factory);
        _couponService = new CouponService(_couponRepository, NullLogger<CouponService>.Instance);
        _bookingService = new BookingService(
            new BookingRepository(_factory, _couponRepository),
            NullLogger<BookingService>.Instance);

        _futbolId = await PostgresTestEnvironment.EnsureSportAsync(_factory, "Futbol 5");
        _padelId = await PostgresTestEnvironment.EnsureSportAsync(_factory, "Padel");
        _complexId = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, $"Coupons-{Guid.NewGuid():N}");

        _courtId = await PostgresTestEnvironment.CreateTestCourtAsync(_factory, _complexId, "Cancha Cupón 1");
        var csFutbol = await PostgresTestEnvironment.AddCourtSportAsync(_factory, _courtId, _futbolId, 20000m, 60);
        var csPadel = await PostgresTestEnvironment.AddCourtSportAsync(_factory, _courtId, _padelId, 16000m, 60);

        for (var day = 0; day <= 6; day++)
        {
            await PostgresTestEnvironment.AddPricingRuleAsync(_factory, csFutbol, day, new TimeOnly(8, 0), new TimeOnly(23, 0), 20000m, 60);
            await PostgresTestEnvironment.AddPricingRuleAsync(_factory, csPadel, day, new TimeOnly(8, 0), new TimeOnly(23, 0), 16000m, 60);
        }

        _customerAId = await CreateCustomerAsync("Ana VIP", "+5491111110001");
        _customerBId = await CreateCustomerAsync("Bruno VIP", "+5491111110002");
        _customerCId = await CreateCustomerAsync("Carlos Comun", "+5491111110003");
    }

    public async Task DisposeAsync()
    {
        if (_complexId != Guid.Empty)
        {
            await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, _complexId);
        }
    }

    private async Task<Guid> CreateCustomerAsync(string name, string phone)
    {
        var id = Guid.NewGuid();
        await using var conn = await _factory.CreateConnectionAsync();
        await conn.ExecuteAsync(
            @"INSERT INTO customers (id, complex_id, customer_type, name, phone, is_active, created_at, updated_at)
              VALUES (@Id, @ComplexId, 'individual', @Name, @Phone, TRUE, NOW(), NOW());",
            new { Id = id, ComplexId = _complexId, Name = name, Phone = phone });
        return id;
    }

    private static DateTimeOffset LocalAr(int year, int month, int day, int hour, int minute = 0) =>
        new DateTimeOffset(year, month, day, hour, minute, 0, ComplexTimeHelper.ComplexOffset).ToUniversalTime();

    [Fact]
    public async Task PaginationAndOrdering_ShowsActiveAndScheduledFirst_ThenHistoricalMostRecentFirst_10PerPage()
    {
        var now = DateTimeOffset.UtcNow;

        // 4 activos vigentes
        await _couponService.CreateAsync(_complexId, _userId, new CreateCouponRequest(
            "ACT_SOON", "Vence pronto", null, "percentage", 10m, now.AddDays(-2), now.AddDays(1), false, false, null, false, null, null, null), CancellationToken.None);
        await _couponService.CreateAsync(_complexId, _userId, new CreateCouponRequest(
            "ACT_LATER", "Vence despues", null, "percentage", 15m, now.AddDays(-2), now.AddDays(5), false, false, null, false, null, null, null), CancellationToken.None);
        await _couponService.CreateAsync(_complexId, _userId, new CreateCouponRequest(
            "ACT_NO_END", "Sin vencimiento", null, "fixed_amount", 1000m, now.AddDays(-1), null, false, false, null, false, null, 20, null), CancellationToken.None);

        // 2 programados a futuro
        await _couponService.CreateAsync(_complexId, _userId, new CreateCouponRequest(
            "SCHED_1", "Futuro 1", null, "percentage", 20m, now.AddDays(3), now.AddDays(10), false, false, null, false, null, null, null), CancellationToken.None);
        await _couponService.CreateAsync(_complexId, _userId, new CreateCouponRequest(
            "SCHED_2", "Futuro 2", null, "percentage", 25m, now.AddDays(6), now.AddDays(15), false, false, null, false, null, null, null), CancellationToken.None);

        // 6 caducados con distintas fechas de fin (del más viejo al más reciente)
        for (var i = 1; i <= 6; i++)
        {
            await _couponService.CreateAsync(_complexId, _userId, new CreateCouponRequest(
                $"EXP_{i}", $"Caducado {i}", null, "fixed_amount", 500m,
                now.AddDays(-30), now.AddDays(-10 + i), false, false, null, false, null, null, null), CancellationToken.None);
        }

        // 1 cancelado hoy (el cierre más reciente de todos los históricos)
        var toCancelRes = await _couponService.CreateAsync(_complexId, _userId, new CreateCouponRequest(
            "CANC_RECENT", "Cancelado hoy", null, "percentage", 10m, now.AddDays(-1), now.AddDays(10), false, false, null, false, null, null, null), CancellationToken.None);
        var toCancelId = Assert.IsType<Created<CouponDetailResponse>>(toCancelRes.Result).Value!.Coupon.Id;
        var cancelRes = await _couponService.CancelAsync(toCancelId, _complexId, _userId, new CancelCouponRequest("Prueba baja"), CancellationToken.None);
        Assert.IsType<NoContent>(cancelRes.Result);

        // Página 1: exactamente 10 elementos
        var page1 = (await _couponService.GetPagedAsync(_complexId, null, "all", 1, 10, CancellationToken.None)).Value!;
        Assert.Equal(12, page1.TotalCount);
        Assert.Equal(10, page1.Items.Count);

        // Primeros 3 vigentes ordenados por valid_until ASC NULLS LAST
        Assert.Equal("ACT_SOON", page1.Items[0].Code);
        Assert.Equal("active", page1.Items[0].EffectiveStatus);
        Assert.Equal("ACT_LATER", page1.Items[1].Code);
        Assert.Equal("ACT_NO_END", page1.Items[2].Code);

        // Siguientes 2 programados
        Assert.Equal("SCHED_1", page1.Items[3].Code);
        Assert.Equal("scheduled", page1.Items[3].EffectiveStatus);
        Assert.Equal("SCHED_2", page1.Items[4].Code);

        // Históricos ordenados de más reciente a más antiguo: CANC_RECENT primero, luego EXP_6, EXP_5, EXP_4, EXP_3
        Assert.Equal("CANC_RECENT", page1.Items[5].Code);
        Assert.Equal("cancelled", page1.Items[5].EffectiveStatus);
        Assert.Equal("EXP_6", page1.Items[6].Code);
        Assert.Equal("expired", page1.Items[6].EffectiveStatus);
        Assert.Equal("EXP_5", page1.Items[7].Code);
        Assert.Equal("EXP_4", page1.Items[8].Code);
        Assert.Equal("EXP_3", page1.Items[9].Code);

        // Página 2: los 2 más antiguos restantes (EXP_2, EXP_1)
        var page2 = (await _couponService.GetPagedAsync(_complexId, null, "all", 2, 10, CancellationToken.None)).Value!;
        Assert.Equal(2, page2.Items.Count);
        Assert.Equal("EXP_2", page2.Items[0].Code);
        Assert.Equal("EXP_1", page2.Items[1].Code);
    }

    [Fact]
    public async Task ExclusiveCustomerCoupon_EnforcesPerCustomerQuota_ExhaustsAndRestoresOnCancellation()
    {
        var now = DateTimeOffset.UtcNow;
        var createdRes = await _couponService.CreateAsync(_complexId, _userId, new CreateCouponRequest(
            "VIP_F5",
            "Exclusivo Futbol 5",
            null,
            "fixed_amount",
            4000m,
            now.AddHours(-1),
            now.AddDays(15),
            false,
            IsSportRestricted: true,
            SportIds: [_futbolId],
            IsCustomerRestricted: true,
            CustomerIds: [_customerAId, _customerBId],
            MaxUsesTotal: null,
            MaxUsesPerCustomer: 1), CancellationToken.None);

        var couponId = Assert.IsType<Created<CouponDetailResponse>>(createdRes.Result).Value!.Coupon.Id;

        // 1. Cliente no asignado (C) rechazado
        var start1 = LocalAr(2027, 2, 10, 18, 0);
        var unauthorizedCust = await _bookingService.CreateBookingAsync(_complexId, _userId, new CreateBookingRequest(
            _courtId, _futbolId, "Carlos Comun", "+5491111110003", null,
            start1, start1.AddHours(1), null, 0m, null, false, null,
            CustomerId: _customerCId, CouponCode: "VIP_F5"), CancellationToken.None);
        Assert.IsType<BadRequest<ProblemDetails>>(unauthorizedCust.Result);

        // 2. Deporte incorrecto (Padel) rechazado para Cliente A
        var wrongSport = await _bookingService.CreateBookingAsync(_complexId, _userId, new CreateBookingRequest(
            _courtId, _padelId, "Ana VIP", "+5491111110001", null,
            start1, start1.AddHours(1), null, 0m, null, false, null,
            CustomerId: _customerAId, CouponCode: "VIP_F5"), CancellationToken.None);
        Assert.IsType<BadRequest<ProblemDetails>>(wrongSport.Result);

        // 3. Cliente A reserva sin pasar CustomerId explícito (solo teléfono) -> reconocido y descontado ($20.000 - $4.000 = $16.000)
        var bookingARes = await _bookingService.CreateBookingAsync(_complexId, _userId, new CreateBookingRequest(
            _courtId, _futbolId, "Ana VIP", "+5491111110001", null,
            start1, start1.AddHours(1), null, 8000m, "cash", false, null,
            CustomerId: null, CouponCode: "VIP_F5"), CancellationToken.None);
        var bookingA = Assert.IsType<Created<BookingResponse>>(bookingARes.Result).Value!;
        Assert.Equal(16000m, bookingA.TotalPrice);
        Assert.Equal(20000m, bookingA.OriginalPrice);
        Assert.Equal(4000m, bookingA.CouponDiscountAmount);
        Assert.Equal("VIP_F5", bookingA.CouponCodeSnapshot);

        // 4. Cliente A intenta un 2do uso -> rechazado por límite por cliente
        var start2 = LocalAr(2027, 2, 11, 18, 0);
        var secondAttemptA = await _bookingService.CreateBookingAsync(_complexId, _userId, new CreateBookingRequest(
            _courtId, _futbolId, "Ana VIP", "+5491111110001", null,
            start2, start2.AddHours(1), null, 0m, null, false, null,
            CustomerId: _customerAId, CouponCode: "VIP_F5"), CancellationToken.None);
        Assert.IsType<BadRequest<ProblemDetails>>(secondAttemptA.Result);

        // Cupón sigue activo porque Cliente B aún tiene su cupo
        var midDetail = Assert.IsType<Ok<CouponDetailResponse>>((await _couponService.GetByIdAsync(couponId, _complexId, CancellationToken.None)).Result).Value!;
        Assert.Equal("active", midDetail.Coupon.EffectiveStatus);

        // 5. Cliente B consume su uso -> cupón pasa automáticamente a 'exhausted'
        var bookingBRes = await _bookingService.CreateBookingAsync(_complexId, _userId, new CreateBookingRequest(
            _courtId, _futbolId, "Bruno VIP", "+5491111110002", null,
            start2, start2.AddHours(1), null, 0m, null, false, null,
            CustomerId: _customerBId, CouponCode: "VIP_F5"), CancellationToken.None);
        Assert.IsType<Created<BookingResponse>>(bookingBRes.Result);

        var exhaustedDetail = Assert.IsType<Ok<CouponDetailResponse>>((await _couponService.GetByIdAsync(couponId, _complexId, CancellationToken.None)).Result).Value!;
        Assert.Equal("exhausted", exhaustedDetail.Coupon.EffectiveStatus);
        Assert.NotNull(exhaustedDetail.Coupon.ExhaustedAt);

        // 6. Al cancelar el turno de Cliente A, su uso se restaura automáticamente y el cupón vuelve a 'active'
        var cancelRes = await _bookingService.CancelBookingAsync(
            bookingA.Id, _complexId, _userId,
            new CancelBookingRequest("Lluvia", RefundDeposit: false, RefundMethod: null),
            CancellationToken.None);
        Assert.IsType<NoContent>(cancelRes.Result);

        var restoredDetail = Assert.IsType<Ok<CouponDetailResponse>>((await _couponService.GetByIdAsync(couponId, _complexId, CancellationToken.None)).Result).Value!;
        Assert.Equal("active", restoredDetail.Coupon.EffectiveStatus);
        Assert.Null(restoredDetail.Coupon.ExhaustedAt);
        Assert.Equal(1, restoredDetail.Coupon.ActiveRedemptionsCount);
        Assert.Contains(restoredDetail.Redemptions, r => r.BookingId == bookingA.Id && r.Status == "released");
    }

    [Fact]
    public async Task StackingWithQuickDiscount_NegativeTotalBlocked_AndSafeEditLockAfterRedemption()
    {
        var now = DateTimeOffset.UtcNow;

        // Cupón porcentual 15% y cupón monto fijo gigante $25.000
        var pctRes = await _couponService.CreateAsync(_complexId, _userId, new CreateCouponRequest(
            "STACK15", "Stack 15%", null, "percentage", 15m,
            now.AddHours(-1), now.AddDays(5), false, false, null, false, null, 5, null), CancellationToken.None);
        var pctCouponId = Assert.IsType<Created<CouponDetailResponse>>(pctRes.Result).Value!.Coupon.Id;

        await _couponService.CreateAsync(_complexId, _userId, new CreateCouponRequest(
            "BIG25K", "Fijo 25K", null, "fixed_amount", 25000m,
            now.AddHours(-1), now.AddDays(5), false, false, null, false, null, 5, null), CancellationToken.None);

        var start = LocalAr(2027, 3, 5, 19, 0);

        // 1. Monto negativo bloqueado ($20.000 -10% = $18.000 - $25.000 = -$7.000)
        var negativeRes = await _bookingService.CreateBookingAsync(_complexId, _userId, new CreateBookingRequest(
            _courtId, _futbolId, "Ana VIP", "+5491111110001", null,
            start, start.AddHours(1), null, 0m, null, false, null,
            CustomerId: _customerAId, QuickDiscountPercent: 10, CouponCode: "BIG25K"), CancellationToken.None);
        Assert.IsType<BadRequest<ProblemDetails>>(negativeRes.Result);

        // 2. Stacking válido: $10.000 (manual) -> -10% rápido ($9.000) -> -15% cupón ($7.650 -> redondeo $100 = $7.700)
        var stackedRes = await _bookingService.CreateBookingAsync(_complexId, _userId, new CreateBookingRequest(
            _courtId, _futbolId, "Ana VIP", "+5491111110001", null,
            start, start.AddHours(1), CustomPrice: 10000m, DepositAmount: 7700m, PaymentMethod: "cash",
            IsRecurring: false, Notes: null, CustomerId: _customerAId,
            QuickDiscountPercent: 10, CouponCode: "STACK15"), CancellationToken.None);

        var stackedBooking = Assert.IsType<Created<BookingResponse>>(stackedRes.Result).Value!;
        Assert.Equal(10000m, stackedBooking.OriginalPrice);
        Assert.Equal(10, stackedBooking.QuickDiscountPercent);
        Assert.Equal(1300m, stackedBooking.CouponDiscountAmount);
        Assert.Equal(7700m, stackedBooking.TotalPrice);
        Assert.Equal(0m, stackedBooking.Balance);

        // 3. Q11-A: Tras tener 1 canje, bloquear modificación de valor/tipo/código
        var badEdit = await _couponService.UpdateAsync(pctCouponId, _complexId, _userId, new UpdateCouponRequest(
            "STACK15", "Stack 15% editado", null, "percentage", 20m,
            now.AddHours(-1), now.AddDays(10), false, false, null, false, null, 5, null), CancellationToken.None);
        Assert.IsType<BadRequest<ProblemDetails>>(badEdit.Result);

        // 4. Edición segura de nombre y vencimiento permitida sin alterar el turno previo
        var okEdit = await _couponService.UpdateAsync(pctCouponId, _complexId, _userId, new UpdateCouponRequest(
            "STACK15", "Stack 15% ampliado", "Nota actualizada", "percentage", 15m,
            now.AddHours(-1), now.AddDays(20), false, false, null, false, null, 10, null), CancellationToken.None);
        var updatedCoupon = Assert.IsType<Ok<CouponDetailResponse>>(okEdit.Result).Value!.Coupon;
        Assert.Equal("Stack 15% ampliado", updatedCoupon.Name);
        Assert.Equal(10, updatedCoupon.MaxUsesTotal);
    }

    [Fact]
    public async Task WeeklySeries_AppliesCouponOnlyToFirstOccurrence_AndAllowsIndividualApplyOnSecondOccurrence()
    {
        var now = DateTimeOffset.UtcNow;
        await _couponService.CreateAsync(_complexId, _userId, new CreateCouponRequest(
            "TANDA4K", "Descuento 4000", null, "fixed_amount", 4000m,
            now.AddHours(-1), now.AddDays(30), false, false, null, false, null, 10, 5), CancellationToken.None);

        var start = LocalAr(2027, 4, 8, 20, 0);
        var seriesRes = await _bookingService.CreateBookingAsync(_complexId, _userId, new CreateBookingRequest(
            _courtId, _futbolId, "Ana VIP", "+5491111110001", null,
            start, start.AddHours(1), CustomPrice: 20000m, DepositAmount: 8000m, PaymentMethod: "cash",
            IsRecurring: true, Notes: "Tanda con cupón", CustomerId: _customerAId,
            RecurringWeeks: 4, CouponCode: "TANDA4K"), CancellationToken.None);

        var first = Assert.IsType<Created<BookingResponse>>(seriesRes.Result).Value!;
        Assert.Equal(16000m, first.TotalPrice);
        Assert.Equal(4000m, first.CouponDiscountAmount);
        Assert.Equal("TANDA4K", first.CouponCodeSnapshot);
        Assert.NotNull(first.RecurringGroupId);

        // Verificar en DB que ocurrencias 2..4 NO recibieron el cupón y mantienen $20.000
        await using var conn = await _factory.CreateConnectionAsync();
        var seriesBookings = (await conn.QueryAsync<(Guid Id, decimal TotalPrice, Guid? CouponId, decimal CouponDiscountAmount)>(
            @"SELECT id, total_price, coupon_id, coupon_discount_amount
              FROM bookings
              WHERE recurring_group_id = @GroupId AND deleted_at IS NULL
              ORDER BY start_time_utc ASC;",
            new { GroupId = first.RecurringGroupId!.Value })).AsList();

        Assert.Equal(4, seriesBookings.Count);
        Assert.Equal(16000m, seriesBookings[0].TotalPrice);
        Assert.NotNull(seriesBookings[0].CouponId);
        for (var i = 1; i < 4; i++)
        {
            Assert.Equal(20000m, seriesBookings[i].TotalPrice);
            Assert.Null(seriesBookings[i].CouponId);
            Assert.Equal(0m, seriesBookings[i].CouponDiscountAmount);
        }

        // Q9: Aplicar cupón de forma individual al 2do turno cuando llega su fecha
        var secondId = seriesBookings[1].Id;
        var applySecondRes = await _bookingService.ApplyCouponToBookingAsync(
            secondId, _complexId, _userId,
            new ApplyCouponToBookingRequest("TANDA4K"),
            CancellationToken.None);

        var updatedSecond = Assert.IsType<Ok<BookingResponse>>(applySecondRes.Result).Value!;
        Assert.Equal(16000m, updatedSecond.TotalPrice);
        Assert.Equal(20000m, updatedSecond.OriginalPrice);
        Assert.Equal(4000m, updatedSecond.CouponDiscountAmount);
        Assert.Equal("TANDA4K", updatedSecond.CouponCodeSnapshot);

        // No permitir aplicar un segundo cupón sobre el mismo turno
        var duplicateApply = await _bookingService.ApplyCouponToBookingAsync(
            secondId, _complexId, _userId,
            new ApplyCouponToBookingRequest("TANDA4K"),
            CancellationToken.None);
        Assert.IsType<BadRequest<ProblemDetails>>(duplicateApply.Result);

        // Al cancelar el 3er turno no afectado y el 2do turno con cupón mediante cancel-future, se libera la redención del 2do turno
        var cancelFutureRes = await _bookingService.CancelFutureSeriesAsync(
            first.RecurringGroupId!.Value, _complexId, _userId,
            new CancelFutureSeriesRequest(start.AddDays(7), "Fin de temporada", false, null),
            CancellationToken.None);
        var cancelledFuture = Assert.IsType<Ok<CancelFutureSeriesResponse>>(cancelFutureRes.Result).Value!;
        Assert.Equal(3, cancelledFuture.CancelledCount);

        var appliedCount = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM coupon_redemptions WHERE complex_id = @ComplexId AND status = 'applied';",
            new { ComplexId = _complexId });
        Assert.Equal(1, appliedCount); // Solo el turno 1 sigue activo; el del turno 2 fue liberado
    }

    [Fact]
    public async Task FullDiscountCoupon_ConfirmsBookingWithoutPayments_ExposesGridCouponFields_GuardsOverpaymentAndCompleted_AndReleasesOnCancel()
    {
        var now = DateTimeOffset.UtcNow;

        // Cupón 100% porcentual (1 uso) y cupón de monto fijo igual al precio del turno
        await _couponService.CreateAsync(_complexId, _userId, new CreateCouponRequest(
            "FREE100", "Bonificación total", null, "percentage", 100m,
            now.AddHours(-1), now.AddDays(30), false, false, null, false, null, 1, 1), CancellationToken.None);

        await _couponService.CreateAsync(_complexId, _userId, new CreateCouponRequest(
            "FIX20K", "Bono fijo 20000", null, "fixed_amount", 20000m,
            now.AddHours(-1), now.AddDays(30), false, false, null, false, null, 5, 5), CancellationToken.None);

        // 1. Alta con cupón 100%: confirmado automáticamente, TotalPrice = 0, Balance = 0, 0 filas en payments
        var start1 = LocalAr(2027, 4, 15, 19, 0);
        var createRes = await _bookingService.CreateBookingAsync(_complexId, _userId, new CreateBookingRequest(
            _courtId, _futbolId, "Ana VIP", "+5491111110001", null,
            start1, start1.AddHours(1), CustomPrice: 20000m, DepositAmount: 0m, PaymentMethod: null,
            IsRecurring: false, Notes: "Cortesía", CustomerId: _customerAId, CouponCode: "FREE100"), CancellationToken.None);

        var bonified = Assert.IsType<Created<BookingResponse>>(createRes.Result).Value!;
        Assert.Equal("confirmed", bonified.Status);
        Assert.Equal(20000m, bonified.OriginalPrice);
        Assert.Equal(20000m, bonified.CouponDiscountAmount);
        Assert.Equal("FREE100", bonified.CouponCodeSnapshot);
        Assert.Equal(0m, bonified.TotalPrice);
        Assert.Equal(0m, bonified.DepositAmount);
        Assert.Equal(0m, bonified.Balance);
        Assert.Empty(bonified.Payments);

        await using var conn = await _factory.CreateConnectionAsync();
        var paymentRows = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM payments WHERE booking_id = @Id;", new { bonified.Id });
        Assert.Equal(0, paymentRows);

        // 2. Grilla diaria proyecta cupón y estado confirmado para el render verde "Bonificado 100%"
        var gridRes = await _bookingService.GetDailyGridAsync(_complexId, new DateOnly(2027, 4, 15), CancellationToken.None);
        var grid = Assert.IsType<Ok<DailyGridResponse>>(gridRes.Result).Value!;
        var gridBooking = grid.Courts.SelectMany(c => c.Bookings).Single(b => b.Id == bonified.Id);
        Assert.Equal("confirmed", gridBooking.Status);
        Assert.Equal(0m, gridBooking.TotalPrice);
        Assert.Equal(0m, gridBooking.DepositAmount);
        Assert.Equal(20000m, gridBooking.OriginalPrice);
        Assert.Equal("FREE100", gridBooking.CouponCodeSnapshot);
        Assert.Equal(20000m, gridBooking.CouponDiscountAmount);

        // 3. Registrar cobro sobre turno bonificado $0 debe rechazarse con 400 BadRequest sin crear filas en payments
        var payZeroRes = await _bookingService.RecordPaymentAsync(
            bonified.Id, _complexId, _userId,
            new RecordPaymentRequest(5000m, "cash", "full", null, "Intento indebido"), CancellationToken.None);
        Assert.IsType<BadRequest<ProblemDetails>>(payZeroRes.Result);
        Assert.Equal(0, await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM payments WHERE booking_id = @Id;", new { bonified.Id }));

        // 4. Cancelar turno bonificado (incluso con RefundDeposit = true) libera el cupón sin insertar reembolsos
        var cancelRes = await _bookingService.CancelBookingAsync(
            bonified.Id, _complexId, _userId,
            new CancelBookingRequest("Cliente reprogramó", RefundDeposit: true, RefundMethod: "cash"), CancellationToken.None);
        Assert.IsType<NoContent>(cancelRes.Result);
        Assert.Equal(0, await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM payments WHERE booking_id = @Id;", new { bonified.Id }));
        var releasedStatus = await conn.ExecuteScalarAsync<string>(
            "SELECT status FROM coupon_redemptions WHERE booking_id = @Id;", new { bonified.Id });
        Assert.Equal("released", releasedStatus);

        // 5. Turno pendiente sin seña -> aplicar cupón de 100% a posteriori lo pasa a confirmed sin crear pagos
        var start2 = LocalAr(2027, 4, 16, 19, 0);
        var pendingRes = await _bookingService.CreateBookingAsync(_complexId, _userId, new CreateBookingRequest(
            _courtId, _futbolId, "Ana VIP", "+5491111110001", null,
            start2, start2.AddHours(1), CustomPrice: 20000m, DepositAmount: 0m, PaymentMethod: null,
            IsRecurring: false, Notes: null, CustomerId: _customerAId), CancellationToken.None);
        var pendingBooking = Assert.IsType<Created<BookingResponse>>(pendingRes.Result).Value!;
        Assert.Equal("pending", pendingBooking.Status);

        var applyRes = await _bookingService.ApplyCouponToBookingAsync(
            pendingBooking.Id, _complexId, _userId, new ApplyCouponToBookingRequest("FIX20K"), CancellationToken.None);
        var settledBooking = Assert.IsType<Ok<BookingResponse>>(applyRes.Result).Value!;
        Assert.Equal("confirmed", settledBooking.Status);
        Assert.Equal(0m, settledBooking.TotalPrice);
        Assert.Equal(0m, settledBooking.Balance);
        Assert.Equal(0, await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM payments WHERE booking_id = @Id;", new { pendingBooking.Id }));

        // 6. Aplicar cupón a un turno ya completado debe rechazarse con 400 BadRequest
        var start3 = LocalAr(2027, 4, 17, 19, 0);
        var completedRes = await _bookingService.CreateBookingAsync(_complexId, _userId, new CreateBookingRequest(
            _courtId, _futbolId, "Ana VIP", "+5491111110001", null,
            start3, start3.AddHours(1), CustomPrice: 20000m, DepositAmount: 0m, PaymentMethod: null,
            IsRecurring: false, Notes: null, CustomerId: _customerAId), CancellationToken.None);
        var completedBooking = Assert.IsType<Created<BookingResponse>>(completedRes.Result).Value!;
        await conn.ExecuteAsync("UPDATE bookings SET status = 'completed' WHERE id = @Id;", new { completedBooking.Id });

        var applyOnCompleted = await _bookingService.ApplyCouponToBookingAsync(
            completedBooking.Id, _complexId, _userId, new ApplyCouponToBookingRequest("FIX20K"), CancellationToken.None);
        Assert.IsType<BadRequest<ProblemDetails>>(applyOnCompleted.Result);
        Assert.Equal("completed", await conn.ExecuteScalarAsync<string>(
            "SELECT status FROM bookings WHERE id = @Id;", new { completedBooking.Id }));

        // 7. Turno parcialmente abonado ($10.000 de $20.000): rechazar cobro excedente ($15.000 > saldo $10.000)
        var start4 = LocalAr(2027, 4, 18, 19, 0);
        var partialRes = await _bookingService.CreateBookingAsync(_complexId, _userId, new CreateBookingRequest(
            _courtId, _futbolId, "Ana VIP", "+5491111110001", null,
            start4, start4.AddHours(1), CustomPrice: 20000m, DepositAmount: 10000m, PaymentMethod: "cash",
            IsRecurring: false, Notes: null, CustomerId: _customerAId), CancellationToken.None);
        var partialBooking = Assert.IsType<Created<BookingResponse>>(partialRes.Result).Value!;

        var overpayRes = await _bookingService.RecordPaymentAsync(
            partialBooking.Id, _complexId, _userId,
            new RecordPaymentRequest(15000m, "cash", "full", null, "Sobrepago"), CancellationToken.None);
        Assert.IsType<BadRequest<ProblemDetails>>(overpayRes.Result);
    }
}
