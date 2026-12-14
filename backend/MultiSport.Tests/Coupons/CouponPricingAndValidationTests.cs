using MultiSport.Api.Features.Coupons.Models.Dtos;
using MultiSport.Api.Features.Coupons.Services;
using MultiSport.Api.Features.Coupons.Validators;
using Xunit;

namespace MultiSport.Tests.Coupons;

public sealed class CouponPricingAndValidationTests
{
    [Fact]
    public void StackingQuickDiscountAndPercentageCoupon_RoundsTo100()
    {
        // Base 10.000 -> -10% rápido = 9.000 -> -15% cupón = 7.650 -> redondeado a múltiplos de $100 = 7.700
        var afterQuick = CouponPricingCalculator.ApplyQuickDiscount(10000m, 10);
        Assert.Equal(9000m, afterQuick);

        var calc = CouponPricingCalculator.Calculate(afterQuick, "percentage", 15m);
        Assert.True(calc.IsValidNonNegative);
        Assert.Equal(7700m, calc.FinalPrice);
        Assert.Equal(1300m, calc.DiscountAmount);
    }

    [Fact]
    public void FixedAmountCoupon_ExactZeroIsValid_NegativeIsRejected()
    {
        var exactZero = CouponPricingCalculator.Calculate(8000m, "fixed_amount", 8000m);
        Assert.True(exactZero.IsValidNonNegative);
        Assert.Equal(0m, exactZero.FinalPrice);
        Assert.Equal(8000m, exactZero.DiscountAmount);

        var negative = CouponPricingCalculator.Calculate(8000m, "fixed_amount", 8500m);
        Assert.False(negative.IsValidNonNegative);
        Assert.Equal(-500m, negative.FinalPrice);
    }

    [Fact]
    public void PercentageCoupon_100PercentYieldsZeroAndValid()
    {
        var calc = CouponPricingCalculator.Calculate(15000m, "percentage", 100m);
        Assert.True(calc.IsValidNonNegative);
        Assert.Equal(0m, calc.FinalPrice);
        Assert.Equal(15000m, calc.DiscountAmount);
    }

    [Fact]
    public void CreateCouponValidator_RejectsInvalidRulesAndAcceptsFlexibleLimits()
    {
        var validator = new CreateCouponRequestValidator();
        var now = DateTimeOffset.UtcNow;

        var invalidSpaceCode = new CreateCouponRequest(
            "VERANO 20", "Promo", null, "percentage", 20m,
            now, now.AddDays(5), false, false, null, false, null, null, null);
        Assert.False(validator.Validate(invalidSpaceCode).IsValid);

        var invalidOver100 = new CreateCouponRequest(
            "PROMO150", "Promo", null, "percentage", 150m,
            now, now.AddDays(5), false, false, null, false, null, null, null);
        Assert.False(validator.Validate(invalidOver100).IsValid);

        var invalidDateRange = new CreateCouponRequest(
            "PROMODATE", "Promo", null, "fixed_amount", 2000m,
            now.AddDays(5), now, false, false, null, false, null, null, null);
        Assert.False(validator.Validate(invalidDateRange).IsValid);

        var invalidSportRestrictedEmpty = new CreateCouponRequest(
            "PROMOSPORT", "Promo", null, "fixed_amount", 2000m,
            now, null, false, true, Array.Empty<Guid>(), false, null, 10, null);
        Assert.False(validator.Validate(invalidSportRestrictedEmpty).IsValid);

        var invalidCustomerRestrictedEmpty = new CreateCouponRequest(
            "PROMOCUST", "Promo", null, "fixed_amount", 2000m,
            now, null, false, false, null, true, Array.Empty<Guid>(), null, 2);
        Assert.False(validator.Validate(invalidCustomerRestrictedEmpty).IsValid);

        var invalidPerCustomerAboveTotal = new CreateCouponRequest(
            "PROMOLIM", "Promo", null, "fixed_amount", 2000m,
            now, null, false, false, null, false, null, 3, 5);
        Assert.False(validator.Validate(invalidPerCustomerAboveTotal).IsValid);

        var validFlexible = new CreateCouponRequest(
            "SOLO_TIEMPO", "Solo tiempo", null, "percentage", 15m,
            now, now.AddDays(10), false, false, null, false, null, null, null);
        Assert.True(validator.Validate(validFlexible).IsValid);
    }
}
