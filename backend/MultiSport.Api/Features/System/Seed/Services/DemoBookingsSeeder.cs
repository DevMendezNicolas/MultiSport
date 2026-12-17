using Microsoft.AspNetCore.Http.HttpResults;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Bookings.Models.Dtos;
using MultiSport.Api.Features.Bookings.Services;
using MultiSport.Api.Features.Coupons.Models.Dtos;
using MultiSport.Api.Features.Coupons.Services;
using MultiSport.Api.Features.Customers.Models.Dtos;
using MultiSport.Api.Features.System.Seed.Models;

namespace MultiSport.Api.Features.System.Seed.Services;

/// <summary>
/// Siembra el historial operativo de 60 días: turnos comunes, tandas semanales de 4/8/12 semanas
/// (dejando tandas en su última fecha 4/4 hoy y mañana), cupones en todos los estados,
/// cancelaciones con retención/reembolso, bloqueos y franjas libres estratégicas.
/// </summary>
public sealed class DemoBookingsSeeder
{
    private readonly IBookingService _bookingService;
    private readonly ICouponService _couponService;

    public DemoBookingsSeeder(IBookingService bookingService, ICouponService couponService)
    {
        _bookingService = bookingService;
        _couponService = couponService;
    }

    public async Task<int> SeedAsync(
        DemoSeedCatalogResult catalog,
        DateOnly today,
        CancellationToken ct)
    {
        var complexId = catalog.ComplexId;
        var userId = catalog.UserId;
        var createdCount = 0;

        DateTimeOffset At(DateOnly date, int hour, int minute = 0) =>
            ComplexTimeHelper.CombineComplexLocalToUtc(date, new TimeSpan(hour, minute, 0));

        async Task<BookingResponse?> TryCreateAsync(
            string courtKey,
            string sportName,
            CustomerDetailResponse customer,
            DateOnly date,
            int startHour,
            int durationHours = 1,
            decimal? depositOverride = null,
            bool payFull = true,
            string? paymentMethod = "transfer",
            bool isRecurring = false,
            int? recurringWeeks = null,
            int? quickDiscountPercent = null,
            string? couponCode = null,
            string? notes = null)
        {
            var court = catalog.CourtsByKey[courtKey];
            var sportId = catalog.SportsByName[sportName];
            var startUtc = At(date, startHour);
            var endUtc = At(date, startHour + durationHours);

            var quoteRes = await _bookingService.GetPriceQuoteAsync(
                complexId,
                new PriceQuoteRequest(court.Id, sportId, startUtc, endUtc),
                ct);

            var basePrice = quoteRes.Result is Ok<PriceQuoteResponse> q ? q.Value!.Price : court.BasePrice;
            var effectivePrice = basePrice;
            if (quickDiscountPercent.HasValue)
            {
                effectivePrice = Math.Round((basePrice * (1m - quickDiscountPercent.Value / 100m)) / 100m, 0, MidpointRounding.AwayFromZero) * 100m;
            }

            if (!string.IsNullOrWhiteSpace(couponCode) &&
                catalog.CouponsByCode.TryGetValue(couponCode, out var couponInfo))
            {
                var c = couponInfo.Coupon;
                effectivePrice = string.Equals(c.DiscountType, "percentage", StringComparison.OrdinalIgnoreCase)
                    ? Math.Round((effectivePrice * (1m - c.DiscountValue / 100m)) / 100m, 0, MidpointRounding.AwayFromZero) * 100m
                    : Math.Max(0m, effectivePrice - c.DiscountValue);
            }

            var deposit = depositOverride ?? (payFull ? effectivePrice : Math.Round(effectivePrice * 0.5m / 100m, 0, MidpointRounding.AwayFromZero) * 100m);
            deposit = Math.Min(deposit, effectivePrice);

            var res = await _bookingService.CreateBookingAsync(
                complexId,
                userId,
                new CreateBookingRequest(
                    CourtId: court.Id,
                    SportId: sportId,
                    CustomerName: customer.Name,
                    CustomerPhone: customer.Phone,
                    CustomerEmail: customer.Email,
                    StartTimeUtc: startUtc,
                    EndTimeUtc: endUtc,
                    CustomPrice: null,
                    DepositAmount: deposit,
                    PaymentMethod: deposit > 0 ? paymentMethod : null,
                    IsRecurring: isRecurring,
                    Notes: notes,
                    CustomerId: customer.Id,
                    RecurringWeeks: recurringWeeks,
                    SkipConflicts: isRecurring,
                    QuickDiscountPercent: quickDiscountPercent,
                    CouponCode: couponCode),
                ct);

            if (res.Result is Created<BookingResponse> created && created.Value is not null)
            {
                createdCount += isRecurring ? (recurringWeeks ?? 4) - (created.Value.SkippedDates?.Count ?? 0) : 1;
                return created.Value;
            }

            return null;
        }

        var individuals = catalog.ActiveIndividualCustomers;
        var vips = catalog.VipCustomers;

        // 1. TANDAS SEMANALES FINITAS (4, 8 y 12 semanas)
        // Tanda A (4/4 termina HOY D+0) -> muestra badge 4/4 y aviso "Último turno de la tanda - Extender" hoy
        await TryCreateAsync("padel1", "Padel", vips[1], today.AddDays(-21), 19,
            payFull: true, paymentMethod: "transfer", isRecurring: true, recurringWeeks: 4,
            notes: "Tanda fija semanal Pádel — termina hoy (4/4)");

        // Tanda B (4/4 termina MAÑANA D+1) -> asegura mismo aviso vivo al presentar mañana
        await TryCreateAsync("padel2", "Padel", vips[0], today.AddDays(-20), 20,
            payFull: true, paymentMethod: "mercadopago", isRecurring: true, recurringWeeks: 4,
            notes: "Tanda fija semanal Pádel — termina mañana (4/4)");

        // Tanda C (8 semanas en curso 6/8 sobre Arena Sur Futsal)
        await TryCreateAsync("arenaSur", "Futsal", individuals[22], today.AddDays(-35), 21,
            payFull: true, paymentMethod: "transfer", isRecurring: true, recurringWeeks: 8,
            notes: "Grupo fijo Futsal 8 semanas");

        // Tanda D (12 semanas en curso 9/12 sobre Cancha Central Fútbol 5)
        await TryCreateAsync("futbolCentral", "Futbol 5", vips[2], today.AddDays(-56), 19,
            payFull: false, paymentMethod: "cash", isRecurring: true, recurringWeeks: 12,
            notes: "Tanda trimestral Fútbol 5 (12 semanas)");

        // 2. REDENCIONES ESPECÍFICAS DE CUPONES (Agotado, Caducado y Liberado por cancelación)
        // 2A. Cupón PRIMAVERA20 (se aplican 3 turnos pasados antes de actualizar ValidUntil a hoy - 15)
        await TryCreateAsync("futbolCentral", "Futbol 5", individuals[6], today.AddDays(-48), 18, couponCode: "PRIMAVERA20", notes: "Promo Primavera 20%");
        await TryCreateAsync("tenis3", "Tenis", individuals[8], today.AddDays(-44), 17, couponCode: "PRIMAVERA20", notes: "Promo Primavera 20%");
        await TryCreateAsync("padel1", "Padel", individuals[10], today.AddDays(-40), 20, couponCode: "PRIMAVERA20", notes: "Promo Primavera 20%");

        if (catalog.CouponsByCode.TryGetValue("PRIMAVERA20", out var primaveraDetail))
        {
            var p = primaveraDetail.Coupon;
            await _couponService.UpdateAsync(
                p.Id,
                complexId,
                userId,
                new UpdateCouponRequest(
                    Code: p.Code,
                    Name: p.Name,
                    Description: p.Description,
                    DiscountType: p.DiscountType,
                    DiscountValue: p.DiscountValue,
                    ValidFrom: At(today.AddDays(-58), 0),
                    ValidUntil: At(today.AddDays(-15), 23, 59),
                    HasTimeWindow: p.HasTimeWindow,
                    IsSportRestricted: p.IsSportRestricted,
                    SportIds: null,
                    IsCustomerRestricted: p.IsCustomerRestricted,
                    CustomerIds: null,
                    MaxUsesTotal: p.MaxUsesTotal,
                    MaxUsesPerCustomer: p.MaxUsesPerCustomer),
                ct);
        }

        // 2B. Cupón FLASHF5 (tope 3 usos -> queda Agotado / exhausted)
        await TryCreateAsync("futbolCentral", "Futbol 5", individuals[11], today.AddDays(-10), 20, couponCode: "FLASHF5", notes: "Canje Flash Fútbol 5 #1");
        await TryCreateAsync("futbolCentral", "Futbol 5", individuals[12], today.AddDays(-7), 21, couponCode: "FLASHF5", notes: "Canje Flash Fútbol 5 #2");
        await TryCreateAsync("futbolCentral", "Futbol 5", individuals[13], today.AddDays(-5), 20, couponCode: "FLASHF5", notes: "Canje Flash Fútbol 5 #3 (agota cupo)");

        // 2C. Cupón PADEL5000 (1 uso aplicado vigente + 1 uso liberado por cancelación para historial)
        await TryCreateAsync("padel2", "Padel", individuals[14], today.AddDays(-6), 18, couponCode: "PADEL5000", notes: "Cupón aplicado en Pádel Panorámica");
        var cancelableCouponBooking = await TryCreateAsync("tenis3", "Tenis", individuals[15], today.AddDays(-3), 18,
            depositOverride: 0m, couponCode: "PADEL5000", notes: "Reserva cancelada para liberar cupón");
        if (cancelableCouponBooking is not null)
        {
            await _bookingService.CancelBookingAsync(
                cancelableCouponBooking.Id,
                complexId,
                userId,
                new CancelBookingRequest("Cliente reprogramó por lluvia — cupo de cupón restaurado", RefundDeposit: false, RefundMethod: null),
                ct);
        }

        // 2D. Turnos cancelados adicionales (retenciones + reembolsos negativos para Estadísticas)
        var cancelledHold1 = await TryCreateAsync("padel1", "Padel", individuals[16], today.AddDays(-24), 21, payFull: false, paymentMethod: "transfer");
        if (cancelledHold1 is not null)
        {
            await _bookingService.CancelBookingAsync(cancelledHold1.Id, complexId, userId,
                new CancelBookingRequest("Cancelación sobre la hora (seña retenida)", RefundDeposit: false, RefundMethod: null), ct);
        }

        var cancelledHold2 = await TryCreateAsync("arenaSur", "Futbol 7", individuals[17], today.AddDays(-11), 21, payFull: false, paymentMethod: "mercadopago");
        if (cancelledHold2 is not null)
        {
            await _bookingService.CancelBookingAsync(cancelledHold2.Id, complexId, userId,
                new CancelBookingRequest("Ausencia sin aviso previo", RefundDeposit: false, RefundMethod: null), ct);
        }

        var cancelledRefund1 = await TryCreateAsync("futbolCentral", "Futbol 6", individuals[18], today.AddDays(-19), 22, payFull: false, paymentMethod: "cash");
        if (cancelledRefund1 is not null)
        {
            await _bookingService.CancelBookingAsync(cancelledRefund1.Id, complexId, userId,
                new CancelBookingRequest("Falla de luminaria — devolución total de seña", RefundDeposit: true, RefundMethod: "cash"), ct);
        }

        var cancelledRefund2 = await TryCreateAsync("estadio", "Basket", individuals[19], today.AddDays(-4), 21, payFull: false, paymentMethod: "transfer");
        if (cancelledRefund2 is not null)
        {
            await _bookingService.CancelBookingAsync(cancelledRefund2.Id, complexId, userId,
                new CancelBookingRequest("Cancelación anticipada dentro de plazo", RefundDeposit: true, RefundMethod: "transfer"), ct);
        }

        // 3. AGENDA COMPLETA PARA HOY (D+0) Y MAÑANA (D+1)
        // Se dejan franjas libres estratégicas (ej. 15:00/16:00 y 20:00 según cancha) para crear turnos en vivo.
        foreach (var dayOffset in new[] { 0, 1 })
        {
            var d = today.AddDays(dayOffset);
            await TryCreateAsync("padel1", dayOffset == 0 ? DemoCatalogSeeder.CustomSportPadelSingle : "Padel",
                vips[0], d, 9, payFull: true, paymentMethod: "transfer",
                notes: dayOffset == 0 ? "Pádel Single matutino (deporte propio)" : "Dobles matutino abonado total");

            await TryCreateAsync("padel1", "Padel", individuals[5], d, 11, payFull: false, paymentMethod: "mercadopago",
                couponCode: dayOffset == 0 ? "VERANO15" : null,
                notes: dayOffset == 0 ? "Promo Verano 15% + seña 50%" : "Seña 50% en Mercado Pago");

            await TryCreateAsync("padel1", "Padel", individuals[7], d, 17, payFull: false, paymentMethod: "cash",
                quickDiscountPercent: 10, notes: "Descuento rápido 10% en caja");

            await TryCreateAsync("padel1", "Padel", individuals[9], d, 21, depositOverride: 0m,
                notes: "Sin seña — abona al llegar al complejo");

            await TryCreateAsync("padel2", "Padel", vips[2], d, 10, payFull: true, paymentMethod: "card",
                notes: "Pagado total con tarjeta");

            await TryCreateAsync("padel2", "Padel", individuals[21], d, 18, payFull: false, paymentMethod: "transfer",
                couponCode: dayOffset == 1 ? "NOCTURNO10" : null, notes: "Turno tarde-noche");

            await TryCreateAsync("futbolCentral", "Futbol 5", individuals[26], d, 10, payFull: true, paymentMethod: "cash",
                notes: "Turno mañana Fútbol 5");

            await TryCreateAsync("futbolCentral", "Futbol 6", individuals[24], d, 17, payFull: false, paymentMethod: "transfer",
                quickDiscountPercent: 5, notes: "Fútbol 6 con descuento rápido 5%");

            await TryCreateAsync("futbolCentral", "Futbol 5", individuals[34], d, 21, payFull: true, paymentMethod: "mercadopago",
                notes: "Partido nocturno Fútbol 5 completo");

            await TryCreateAsync("arenaSur", "Futbol 7", individuals[18], d, 18, payFull: false, paymentMethod: "transfer",
                notes: "Fútbol 7 techado con saldo pendiente");

            await TryCreateAsync("arenaSur", "Futsal", individuals[28], d, 20, payFull: true, paymentMethod: "cash",
                notes: "Futsal nocturno");

            await TryCreateAsync("tenis3", "Tenis", vips[3], d, 9, payFull: true, paymentMethod: "card",
                notes: "Clase individual polvo de ladrillo");

            await TryCreateAsync("tenis3", "Tenis", vips[1], d, 18, payFull: false, paymentMethod: "transfer",
                couponCode: "VIPELPREDIO", notes: "Beneficio VIP 20% OFF");

            await TryCreateAsync("estadio", "Basket", individuals[23], d, 11, payFull: true, paymentMethod: "transfer",
                notes: "Práctica 3x3 Estadio");

            await TryCreateAsync("estadio", "Voley", individuals[27], d, 19, payFull: false, paymentMethod: "cash",
                notes: "Vóley recreativo — seña 50%");

            // Bloqueo operativo visible en agenda hoy y mañana
            await _bookingService.CreateBlockAsync(
                complexId,
                userId,
                new CreateBlockRequest(
                    CourtId: catalog.CourtsByKey["tenis3"].Id,
                    StartTimeUtc: At(d, 14),
                    EndTimeUtc: At(d, 15),
                    Reason: "Riego y cepillado de polvo de ladrillo"),
                ct);
        }

        // 4. HISTORIAL COMPLETO DE 60 DÍAS (D-60 a D-1) Y PRÓXIMOS 10 DÍAS (D+2 a D+10)
        // Densidad más alta en el mes reciente (D-30..D-1) vs mes anterior (D-60..D-31) para delta positivo en Estadísticas.
        var rng = new Random(20261217);
        var payMethods = new[] { "cash", "transfer", "mercadopago", "card" };
        (string CourtKey, string SportName)[] slotPool =
        [
            ("padel1", "Padel"),
            ("padel1", DemoCatalogSeeder.CustomSportPadelSingle),
            ("padel2", "Padel"),
            ("futbolCentral", "Futbol 5"),
            ("futbolCentral", "Futbol 6"),
            ("arenaSur", "Futbol 7"),
            ("arenaSur", "Futsal"),
            ("tenis3", "Tenis"),
            ("estadio", "Basket"),
            ("estadio", "Voley")
        ];

        for (var daysAgo = 60; daysAgo >= 1; daysAgo--)
        {
            var d = today.AddDays(-daysAgo);
            var isRecentMonth = daysAgo <= 30;
            var candidateHours = new[] { 8, 9, 10, 11, 16, 17, 18, 19, 20, 21, 22 };

            foreach (var hour in candidateHours)
            {
                var baseProb = hour is >= 18 and <= 21 ? 0.68 : hour is 10 or 11 or 17 or 22 ? 0.42 : 0.22;
                var effectiveProb = isRecentMonth ? Math.Min(0.86, baseProb + 0.14) : baseProb * 0.72;

                if (rng.NextDouble() > effectiveProb) continue;

                var courtsToPlace = (hour is >= 18 and <= 21 && isRecentMonth && rng.NextDouble() < 0.55) ? 2 : 1;
                var picks = Enumerable.Range(0, slotPool.Length).OrderBy(_ => rng.Next()).Take(courtsToPlace);

                foreach (var idx in picks)
                {
                    var (cKey, sName) = slotPool[idx];
                    var customer = individuals[rng.Next(individuals.Count)];
                    var method = payMethods[rng.Next(payMethods.Length)];
                    var payFull = rng.NextDouble() < 0.84;
                    var quickDisc = (daysAgo % 6 == 0 && hour == 19) ? 10
                        : (daysAgo % 9 == 0 && hour == 22) ? 15
                        : (int?)null;

                    string? optCoupon = null;
                    if (daysAgo <= 28 && daysAgo >= 2 && daysAgo % 11 == 0 && hour == 17)
                    {
                        optCoupon = "VERANO15";
                    }

                    await TryCreateAsync(cKey, sName, customer, d, hour,
                        payFull: payFull, paymentMethod: method, quickDiscountPercent: quickDisc, couponCode: optCoupon);
                }
            }
        }

        // Algunas reservas ya tomadas para la semana próxima (D+2..D+9)
        for (var ahead = 2; ahead <= 8; ahead++)
        {
            var d = today.AddDays(ahead);
            await TryCreateAsync("padel2", "Padel", individuals[ahead * 2 % individuals.Count], d, 19, payFull: false, paymentMethod: "transfer",
                notes: "Reserva confirmada semana próxima");
            await TryCreateAsync("futbolCentral", "Futbol 5", individuals[(ahead * 3 + 1) % individuals.Count], d, 20, payFull: true, paymentMethod: "mercadopago",
                notes: "Reserva anticipada Fútbol 5");
        }

        return createdCount;
    }
}
