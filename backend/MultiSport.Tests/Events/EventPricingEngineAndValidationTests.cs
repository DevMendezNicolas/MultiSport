using MultiSport.Api.Common;
using MultiSport.Api.Features.Events.Models.Dtos;
using MultiSport.Api.Features.Events.Models.Entities;
using MultiSport.Api.Features.Events.Services;
using MultiSport.Api.Features.Events.Validators;
using Xunit;

namespace MultiSport.Tests.Events;

public sealed class EventPricingEngineAndValidationTests
{
    private static DateTimeOffset LocalAr(int year, int month, int day, int hour, int minute) =>
        new DateTimeOffset(year, month, day, hour, minute, 0, ComplexTimeHelper.ComplexOffset).ToUniversalTime();

    [Fact]
    public void Calculate_MultiCourtCrossingTwoTiers_WithSurcharge_MatchesExpectedTotal()
    {
        // Sábado 2026-12-19 (DayOfWeek = 6) de 17:00 a 20:00 (3 horas)
        var start = LocalAr(2026, 12, 19, 17, 0);
        var end = LocalAr(2026, 12, 19, 20, 0);
        var sportId = Guid.NewGuid();

        var court1 = new CourtPricingInput(
            Guid.NewGuid(),
            "Cancha 1",
            [new CourtSportFallbackRate(sportId, "Fútbol 5", 24000m, 60)],
            [
                new CourtPricingRuleInput(sportId, "Fútbol 5", 6, new TimeOnly(14, 0), new TimeOnly(18, 0), 24000m, 60),
                new CourtPricingRuleInput(sportId, "Fútbol 5", 6, new TimeOnly(18, 0), new TimeOnly(23, 0), 32000m, 60)
            ]);

        var court2 = new CourtPricingInput(
            Guid.NewGuid(),
            "Cancha 2",
            [new CourtSportFallbackRate(sportId, "Fútbol 5", 24000m, 60)],
            [
                new CourtPricingRuleInput(sportId, "Fútbol 5", 6, new TimeOnly(14, 0), new TimeOnly(18, 0), 24000m, 60),
                new CourtPricingRuleInput(sportId, "Fútbol 5", 6, new TimeOnly(18, 0), new TimeOnly(23, 0), 32000m, 60)
            ]);

        var result = EventPricingEngine.Calculate(start, end, [court1, court2], surchargePercentage: 10m, discountType: null, discountValue: 0m);

        Assert.Null(result.ValidationError);
        Assert.Equal(180, result.TotalMinutes);
        Assert.Equal(176000m, result.BaseCost);
        Assert.Equal(17600m, result.SurchargeAmount);
        Assert.Equal(0m, result.DiscountAmount);
        Assert.Equal(193600m, result.FinalPrice);
    }

    [Fact]
    public void Calculate_PartialSlotProration_With90And60MinDurations_AndFixedDiscount()
    {
        // Viernes 2026-12-18 (DayOfWeek = 5) de 15:30 a 18:30 (3 horas)
        var start = LocalAr(2026, 12, 18, 15, 30);
        var end = LocalAr(2026, 12, 18, 18, 30);
        var padelId = Guid.NewGuid();
        var f7Id = Guid.NewGuid();

        var padelCourt = new CourtPricingInput(
            Guid.NewGuid(),
            "Pádel 1",
            [new CourtSportFallbackRate(padelId, "Pádel", 27000m, 90)],
            [
                new CourtPricingRuleInput(padelId, "Pádel", 5, new TimeOnly(13, 0), new TimeOnly(17, 0), 27000m, 90),
                new CourtPricingRuleInput(padelId, "Pádel", 5, new TimeOnly(17, 0), new TimeOnly(23, 0), 36000m, 90)
            ]);

        var f7Court = new CourtPricingInput(
            Guid.NewGuid(),
            "Fútbol 7",
            [new CourtSportFallbackRate(f7Id, "Fútbol 7", 40000m, 60)],
            [
                new CourtPricingRuleInput(f7Id, "Fútbol 7", 5, new TimeOnly(14, 0), new TimeOnly(18, 0), 40000m, 60),
                new CourtPricingRuleInput(f7Id, "Fútbol 7", 5, new TimeOnly(18, 0), new TimeOnly(23, 0), 50000m, 60)
            ]);

        var result = EventPricingEngine.Calculate(start, end, [padelCourt, f7Court], surchargePercentage: 0m, discountType: EventConstants.DiscountFixed, discountValue: 18000m);

        Assert.Null(result.ValidationError);
        Assert.Equal(63000m, result.Courts[0].CalculatedBaseCost);
        Assert.Equal(125000m, result.Courts[1].CalculatedBaseCost);
        Assert.Equal(188000m, result.BaseCost);
        Assert.Equal(18000m, result.DiscountAmount);
        Assert.Equal(170000m, result.FinalPrice);
    }

    [Fact]
    public void Calculate_OutsideOperatingHours_UsesFallbackBaseRate_AndAppliesCombinedSurchargeAndDiscount()
    {
        // Domingo 2026-12-20 (DayOfWeek = 0) de 07:00 a 18:00 (11 horas)
        // Abierta 09:00-13:00 ($24.000/60m) y 16:00-23:00 ($30.000/60m). Fallback base = $24.000/60m.
        var start = LocalAr(2026, 12, 20, 7, 0);
        var end = LocalAr(2026, 12, 20, 18, 0);
        var sportId = Guid.NewGuid();

        var court = new CourtPricingInput(
            Guid.NewGuid(),
            "Cancha 1",
            [new CourtSportFallbackRate(sportId, "Fútbol 5", 24000m, 60)],
            [
                new CourtPricingRuleInput(sportId, "Fútbol 5", 0, new TimeOnly(9, 0), new TimeOnly(13, 0), 24000m, 60),
                new CourtPricingRuleInput(sportId, "Fútbol 5", 0, new TimeOnly(16, 0), new TimeOnly(23, 0), 30000m, 60)
            ]);

        var result = EventPricingEngine.Calculate(start, end, [court], surchargePercentage: 15m, discountType: EventConstants.DiscountFixed, discountValue: 20000m);

        Assert.Null(result.ValidationError);
        Assert.True(result.Courts[0].HasOutsideOperatingHours);
        Assert.Equal(2, result.Courts[0].Segments.Count(s => s.IsOutsideOperatingHours));
        Assert.Equal(276000m, result.BaseCost);
        Assert.Equal(41400m, result.SurchargeAmount);
        Assert.Equal(20000m, result.DiscountAmount);
        Assert.Equal(297400m, result.FinalPrice);
    }

    [Fact]
    public void Calculate_MultiSportCourt_SelectsHighestEffectiveHourlyRatePerSegment()
    {
        // Lunes 2026-12-21 (DayOfWeek = 1) de 18:00 a 20:00
        // Deporte A: $30.000 / 90m ($20.000/h) | Deporte B: $26.000 / 60m ($26.000/h -> mayor!)
        var start = LocalAr(2026, 12, 21, 18, 0);
        var end = LocalAr(2026, 12, 21, 20, 0);
        var sportA = Guid.NewGuid();
        var sportB = Guid.NewGuid();

        var multiSportCourt = new CourtPricingInput(
            Guid.NewGuid(),
            "Multideporte",
            [
                new CourtSportFallbackRate(sportA, "Básquet", 30000m, 90),
                new CourtSportFallbackRate(sportB, "Fútbol 5", 26000m, 60)
            ],
            [
                new CourtPricingRuleInput(sportA, "Básquet", 1, new TimeOnly(18, 0), new TimeOnly(22, 0), 30000m, 90),
                new CourtPricingRuleInput(sportB, "Fútbol 5", 1, new TimeOnly(18, 0), new TimeOnly(22, 0), 26000m, 60)
            ]);

        var result = EventPricingEngine.Calculate(start, end, [multiSportCourt], 0m, EventConstants.DiscountPercentage, 10m);

        Assert.Null(result.ValidationError);
        Assert.Equal(52000m, result.BaseCost);
        Assert.Equal(5200m, result.DiscountAmount);
        Assert.Equal(46800m, result.FinalPrice);
        Assert.Equal("Fútbol 5", result.Courts[0].Segments[0].SportName);
    }

    [Fact]
    public void Calculate_PercentageDiscountAppliedAfterSurcharge_AndMonetaryRoundingPrecision()
    {
        // 45 minutos en turno de 90 min a $10.001 -> (45/90)*10001 = 5000.50
        var start = LocalAr(2026, 12, 21, 10, 0);
        var end = LocalAr(2026, 12, 21, 10, 45);
        var sportId = Guid.NewGuid();

        var court = new CourtPricingInput(
            Guid.NewGuid(),
            "Cancha Precisión",
            [new CourtSportFallbackRate(sportId, "Pádel", 10001m, 90)],
            [new CourtPricingRuleInput(sportId, "Pádel", 1, new TimeOnly(9, 0), new TimeOnly(12, 0), 10001m, 90)]);

        // Surcharge 10%: 5000.50 * 0.10 = 500.05 -> subtotal 5500.55
        // Discount 10%: 5500.55 * 0.10 = 550.055 -> AwayFromZero = 550.06
        // Final = 5500.55 - 550.06 = 4950.49
        var result = EventPricingEngine.Calculate(start, end, [court], 10m, EventConstants.DiscountPercentage, 10m);

        Assert.Null(result.ValidationError);
        Assert.Equal(5000.50m, result.BaseCost);
        Assert.Equal(500.05m, result.SurchargeAmount);
        Assert.Equal(550.06m, result.DiscountAmount);
        Assert.Equal(4950.49m, result.FinalPrice);
    }

    [Fact]
    public void Calculate_FixedDiscountExceedingSubtotal_ReturnsValidationError()
    {
        var start = LocalAr(2026, 12, 21, 10, 0);
        var end = LocalAr(2026, 12, 21, 11, 0);
        var sportId = Guid.NewGuid();

        var court = new CourtPricingInput(
            Guid.NewGuid(),
            "Cancha 1",
            [new CourtSportFallbackRate(sportId, "Fútbol 5", 20000m, 60)],
            []);

        var result = EventPricingEngine.Calculate(start, end, [court], 0m, EventConstants.DiscountFixed, 25000m);

        Assert.NotNull(result.ValidationError);
        Assert.True(result.FinalPrice < 0m);
    }

    [Theory]
    [InlineData(188450, 189000)]
    [InlineData(193600, 194000)]
    [InlineData(276700, 277000)]
    [InlineData(200000, 200000)]
    [InlineData(536257.50, 537000)]
    [InlineData(1, 1000)]
    [InlineData(0, 0)]
    public void RoundUpToNextThousand_RoundsUpwardConsistently(decimal exact, decimal expected)
    {
        Assert.Equal(expected, EventPricingEngine.RoundUpToNextThousand(exact));
    }

    [Fact]
    public void CalculateCustomPricing_ComputesSurchargeAndDiscountsAuthoritativelyFromCustomBase()
    {
        // Recargo 10% + Descuento fijo $15.000 sobre $200.000 -> $200k + $20k - $15k = $205.000
        var withFixed = EventPricingEngine.CalculateCustomPricing(200000m, 10m, EventConstants.DiscountFixed, 15000m);
        Assert.Null(withFixed.ValidationError);
        Assert.Equal(200000m, withFixed.BaseCost);
        Assert.Equal(20000m, withFixed.SurchargeAmount);
        Assert.Equal(15000m, withFixed.DiscountAmount);
        Assert.Equal(205000m, withFixed.FinalPrice);

        // Recargo 20% + Descuento 10% sobre $100.000 -> ($100k + $20k) = $120k - 10% ($12k) = $108.000
        var withPct = EventPricingEngine.CalculateCustomPricing(100000m, 20m, EventConstants.DiscountPercentage, 10m);
        Assert.Null(withPct.ValidationError);
        Assert.Equal(100000m, withPct.BaseCost);
        Assert.Equal(20000m, withPct.SurchargeAmount);
        Assert.Equal(12000m, withPct.DiscountAmount);
        Assert.Equal(108000m, withPct.FinalPrice);

        // Descuento 100% sobre precio base positivo -> evento bonificado $0 válido
        var fullyDiscounted = EventPricingEngine.CalculateCustomPricing(150000m, 0m, EventConstants.DiscountPercentage, 100m);
        Assert.Null(fullyDiscounted.ValidationError);
        Assert.Equal(0m, fullyDiscounted.FinalPrice);

        // Precio base <= 0 rechazado
        var zeroBase = EventPricingEngine.CalculateCustomPricing(0m, 0m, null, 0m);
        Assert.NotNull(zeroBase.ValidationError);

        // Precio final negativo rechazado
        var negativeFinal = EventPricingEngine.CalculateCustomPricing(50000m, 0m, EventConstants.DiscountFixed, 60000m);
        Assert.NotNull(negativeFinal.ValidationError);
        Assert.True(negativeFinal.FinalPrice < 0m);
    }

    [Theory]
    [InlineData(7, 0, 8, 15, true)]
    [InlineData(7, 15, 9, 30, true)]
    [InlineData(19, 30, 21, 45, true)]
    [InlineData(7, 5, 8, 0, false)]
    [InlineData(7, 20, 8, 0, false)]
    [InlineData(19, 0, 19, 24, false)]
    [InlineData(19, 0, 19, 37, false)]
    [InlineData(20, 0, 22, 59, false)]
    public void CreateEventValidator_EnforcesStrict15MinuteGrid(
        int startH, int startM, int endH, int endM, bool expectedValid)
    {
        var validator = new CreateEventRequestValidator();
        var req = new CreateEventRequest(
            CustomerId: Guid.NewGuid(),
            Title: "Evento de prueba",
            EventType: EventConstants.TypeBirthday,
            StartTimeUtc: LocalAr(2026, 12, 20, startH, startM),
            EndTimeUtc: LocalAr(2026, 12, 20, endH, endM),
            CourtIds: [Guid.NewGuid()],
            CustomBasePrice: 120000m);

        var result = validator.Validate(req);
        Assert.Equal(expectedValid, result.IsValid);
    }

    [Fact]
    public void CreateEventValidator_RejectsNonPositiveCustomBasePrice()
    {
        var validator = new CreateEventRequestValidator();
        var start = LocalAr(2026, 12, 20, 10, 0);
        var zeroPrice = new CreateEventRequest(
            CustomerId: Guid.NewGuid(),
            Title: "Sin precio",
            EventType: EventConstants.TypeBirthday,
            StartTimeUtc: start,
            EndTimeUtc: start.AddHours(2),
            CourtIds: [Guid.NewGuid()],
            CustomBasePrice: 0m);

        var result = validator.Validate(zeroPrice);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateEventRequest.CustomBasePrice));
    }

    [Fact]
    public void CreateEventValidator_AllowsExactly24Hours_AndRejectsMoreThan24Hours()
    {
        var validator = new CreateEventRequestValidator();
        var start = LocalAr(2026, 12, 20, 8, 0);

        var ok24h = new CreateEventRequest(
            CustomerId: Guid.NewGuid(),
            Title: "Jornada 24hs",
            EventType: EventConstants.TypeFullDayRental,
            StartTimeUtc: start,
            EndTimeUtc: start.AddHours(24),
            CourtIds: [Guid.NewGuid()],
            CustomBasePrice: 300000m);

        var tooLong = ok24h with { EndTimeUtc = start.AddHours(24).AddMinutes(15) };

        Assert.True(validator.Validate(ok24h).IsValid);
        Assert.False(validator.Validate(tooLong).IsValid);
    }

    [Fact]
    public void UpdateEventValidator_RejectsInvalidMinutesNonPositivePriceAndInvalidDiscountCombination()
    {
        var validator = new UpdateEventRequestValidator();
        var badReq = new UpdateEventRequest(
            CustomerId: Guid.NewGuid(),
            Title: "Evento editado",
            EventType: EventConstants.TypeCorporate,
            StartTimeUtc: LocalAr(2026, 12, 20, 10, 7),
            EndTimeUtc: LocalAr(2026, 12, 20, 12, 0),
            CourtIds: [Guid.NewGuid()],
            CustomBasePrice: 0m,
            DiscountType: null,
            DiscountValue: 500m);

        var result = validator.Validate(badReq);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateEventRequest.StartTimeUtc));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateEventRequest.CustomBasePrice));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateEventRequest.DiscountValue));
    }
}
