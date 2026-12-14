namespace MultiSport.Api.Features.Coupons.Services;

public readonly record struct CouponPriceCalculationResult(
    decimal BasePrice,
    decimal DiscountAmount,
    decimal FinalPrice,
    bool IsValidNonNegative
);

public static class CouponPricingCalculator
{
    public static readonly int[] AllowedQuickDiscountPercents = [5, 10, 15, 20];

    /// <summary>
    /// Aplica el descuento rápido porcentual con redondeo comercial a múltiplos de $100,
    /// replicando exactamente la fórmula vigente en NewBookingSheet.
    /// </summary>
    public static decimal ApplyQuickDiscount(decimal basePrice, int? quickDiscountPercent)
    {
        if (!quickDiscountPercent.HasValue || quickDiscountPercent.Value <= 0)
        {
            return basePrice;
        }

        var discounted = basePrice * (1m - (quickDiscountPercent.Value / 100m));
        var rounded = Math.Round(discounted / 100m, 0, MidpointRounding.AwayFromZero) * 100m;
        return Math.Max(0m, rounded);
    }

    /// <summary>
    /// Calcula el descuento del cupón acumulado sobre el precio ya ajustado por tarifa manual y descuento rápido.
    /// - Porcentual: redondeo comercial a múltiplos de $100.
    /// - Monto fijo: resta directa sin recortar a cero; FinalPrice &lt; 0 marca IsValidNonNegative = false.
    /// </summary>
    public static CouponPriceCalculationResult Calculate(
        decimal priceBeforeCoupon,
        string discountType,
        decimal discountValue)
    {
        var normalizedType = discountType.Trim().ToLowerInvariant();

        if (normalizedType == "percentage")
        {
            var rawFinal = priceBeforeCoupon * (1m - (discountValue / 100m));
            var roundedFinal = Math.Round(rawFinal / 100m, 0, MidpointRounding.AwayFromZero) * 100m;
            var discountAmount = priceBeforeCoupon - roundedFinal;

            return new CouponPriceCalculationResult(
                BasePrice: priceBeforeCoupon,
                DiscountAmount: discountAmount,
                FinalPrice: roundedFinal,
                IsValidNonNegative: roundedFinal >= 0m);
        }

        var fixedFinal = priceBeforeCoupon - discountValue;
        return new CouponPriceCalculationResult(
            BasePrice: priceBeforeCoupon,
            DiscountAmount: discountValue,
            FinalPrice: fixedFinal,
            IsValidNonNegative: fixedFinal >= 0m);
    }
}
