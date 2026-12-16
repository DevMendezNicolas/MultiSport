using MultiSport.Api.Common;
using MultiSport.Api.Features.Events.Models.Dtos;
using MultiSport.Api.Features.Events.Models.Entities;

namespace MultiSport.Api.Features.Events.Services;

public sealed record CourtSportFallbackRate(
    Guid SportId,
    string SportName,
    decimal BasePrice,
    int DurationMinutes
);

public sealed record CourtPricingRuleInput(
    Guid SportId,
    string SportName,
    int DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    decimal Price,
    int DurationMinutes
);

public sealed record CourtPricingInput(
    Guid CourtId,
    string CourtName,
    IReadOnlyList<CourtSportFallbackRate> FallbackRates,
    IReadOnlyList<CourtPricingRuleInput> Rules
);

public sealed record EventPricingCalculationResult(
    int TotalMinutes,
    decimal BaseCost,
    decimal SurchargePercentage,
    decimal SurchargeAmount,
    string? DiscountType,
    decimal DiscountValue,
    decimal DiscountAmount,
    decimal FinalPrice,
    IReadOnlyList<EventCourtQuoteDto> Courts,
    string? ValidationError = null
);

public sealed record EventCustomPricingResult(
    decimal BaseCost,
    decimal SurchargePercentage,
    decimal SurchargeAmount,
    string? DiscountType,
    decimal DiscountValue,
    decimal DiscountAmount,
    decimal FinalPrice,
    string? ValidationError = null
);

/// <summary>
/// Motor determinístico y puro para el cálculo de precios de Eventos.
/// Implementa las reglas aprobadas:
/// - Decisión 1: tarifa horaria efectiva máxima en canchas multideporte.
/// - Decisión 2: tarifa base de respaldo (courts_sports.base_price / duration_minutes) fuera de horario operativo.
/// - Decisión 3: prorrateo exacto por minuto sin redondeo hacia arriba a turno completo.
/// - Decisión 4: recargo porcentual + descuento porcentual o fijo (mutuamente excluyentes).
/// </summary>
public static class EventPricingEngine
{
    private sealed record ElementarySlot(
        TimeSpan Start,
        TimeSpan End,
        decimal StandardPrice,
        int StandardDurationMinutes,
        bool IsOutsideOperatingHours,
        string RateSource,
        string? SportName
    );

    public static EventPricingCalculationResult Calculate(
        DateTimeOffset startTimeUtc,
        DateTimeOffset endTimeUtc,
        IReadOnlyList<CourtPricingInput> courts,
        decimal surchargePercentage,
        string? discountType,
        decimal discountValue)
    {
        var slices = ComplexTimeHelper.SplitIntoComplexLocalDaySlices(startTimeUtc, endTimeUtc);
        var totalMinutes = (int)Math.Round((endTimeUtc - startTimeUtc).TotalMinutes);

        var courtQuotes = new List<EventCourtQuoteDto>(courts.Count);

        foreach (var court in courts)
        {
            var fallback = SelectHighestHourlyFallback(court.FallbackRates);
            var courtSegments = new List<EventPricingSegmentDto>();

            foreach (var slice in slices)
            {
                var dayRules = court.Rules
                    .Where(r => r.DayOfWeek == slice.DayOfWeek && r.DurationMinutes > 0)
                    .Select(r => (
                        Rule: r,
                        Start: r.StartTime.ToTimeSpan(),
                        End: ComplexTimeHelper.NormalizeEndTimeSpan(r.EndTime)
                    ))
                    .Where(r => r.End > r.Start && r.Start < slice.SliceEnd && r.End > slice.SliceStart)
                    .ToList();

                var boundarySet = new SortedSet<TimeSpan> { slice.SliceStart, slice.SliceEnd };
                foreach (var ruleEntry in dayRules)
                {
                    var clampedStart = ruleEntry.Start < slice.SliceStart ? slice.SliceStart : ruleEntry.Start;
                    var clampedEnd = ruleEntry.End > slice.SliceEnd ? slice.SliceEnd : ruleEntry.End;
                    boundarySet.Add(clampedStart);
                    boundarySet.Add(clampedEnd);
                }

                var boundaries = boundarySet.ToList();
                var elementarySlots = new List<ElementarySlot>();

                for (var i = 0; i < boundaries.Count - 1; i++)
                {
                    var segStart = boundaries[i];
                    var segEnd = boundaries[i + 1];
                    if (segEnd <= segStart)
                    {
                        continue;
                    }

                    var coveringRules = dayRules
                        .Where(r => r.Start <= segStart && r.End >= segEnd)
                        .Select(r => r.Rule)
                        .ToList();

                    if (coveringRules.Count > 0)
                    {
                        // Decisión 1: seleccionar la regla con mayor tarifa horaria efectiva (price / duration_minutes)
                        var bestRule = coveringRules
                            .OrderByDescending(r => r.Price / r.DurationMinutes)
                            .ThenByDescending(r => r.Price)
                            .ThenBy(r => r.SportName, StringComparer.OrdinalIgnoreCase)
                            .First();

                        elementarySlots.Add(new ElementarySlot(
                            Start: segStart,
                            End: segEnd,
                            StandardPrice: bestRule.Price,
                            StandardDurationMinutes: bestRule.DurationMinutes,
                            IsOutsideOperatingHours: false,
                            RateSource: "pricing_rule",
                            SportName: bestRule.SportName
                        ));
                    }
                    else
                    {
                        // Decisión 2: tarifa base de respaldo fuera del horario operativo normal
                        var fallbackPrice = fallback?.BasePrice ?? 0m;
                        var fallbackDuration = fallback is not null && fallback.DurationMinutes > 0
                            ? fallback.DurationMinutes
                            : 60;

                        elementarySlots.Add(new ElementarySlot(
                            Start: segStart,
                            End: segEnd,
                            StandardPrice: fallbackPrice,
                            StandardDurationMinutes: fallbackDuration,
                            IsOutsideOperatingHours: true,
                            RateSource: "fallback_base_rate",
                            SportName: fallback?.SportName
                        ));
                    }
                }

                // Consolidar sub-tramos contiguos con exactamente la misma tarifa y origen
                var merged = MergeAdjacentSlots(elementarySlots);
                foreach (var slot in merged)
                {
                    var occupiedMinutes = (int)Math.Round((slot.End - slot.Start).TotalMinutes);
                    var hourlyRate = Math.Round(
                        slot.StandardPrice * 60m / slot.StandardDurationMinutes,
                        2,
                        MidpointRounding.AwayFromZero);

                    // Decisión 3: prorrateo exacto por minuto
                    var segmentCost = Math.Round(
                        occupiedMinutes * slot.StandardPrice / slot.StandardDurationMinutes,
                        2,
                        MidpointRounding.AwayFromZero);

                    courtSegments.Add(new EventPricingSegmentDto(
                        LocalDate: slice.LocalDate,
                        DayOfWeek: slice.DayOfWeek,
                        StartTime: FormatTimeSpan(slot.Start),
                        EndTime: FormatTimeSpan(slot.End),
                        OccupiedMinutes: occupiedMinutes,
                        StandardPrice: slot.StandardPrice,
                        StandardDurationMinutes: slot.StandardDurationMinutes,
                        HourlyRate: hourlyRate,
                        SegmentCost: segmentCost,
                        IsOutsideOperatingHours: slot.IsOutsideOperatingHours,
                        RateSource: slot.RateSource,
                        SportName: slot.SportName
                    ));
                }
            }

            var courtBaseCost = Math.Round(
                courtSegments.Sum(s => s.SegmentCost),
                2,
                MidpointRounding.AwayFromZero);

            courtQuotes.Add(new EventCourtQuoteDto(
                CourtId: court.CourtId,
                CourtName: court.CourtName,
                CalculatedBaseCost: courtBaseCost,
                HasOutsideOperatingHours: courtSegments.Any(s => s.IsOutsideOperatingHours),
                Segments: courtSegments
            ));
        }

        var baseCost = Math.Round(courtQuotes.Sum(c => c.CalculatedBaseCost), 2, MidpointRounding.AwayFromZero);
        var normalizedSurchargePct = Math.Round(surchargePercentage, 2, MidpointRounding.AwayFromZero);
        var surchargeAmount = Math.Round(baseCost * normalizedSurchargePct / 100m, 2, MidpointRounding.AwayFromZero);

        var normalizedDiscountType = EventConstants.NormalizeDiscountType(discountType);
        var normalizedDiscountValue = normalizedDiscountType is null
            ? 0m
            : Math.Round(discountValue, 2, MidpointRounding.AwayFromZero);

        decimal discountAmount = normalizedDiscountType switch
        {
            EventConstants.DiscountPercentage => Math.Round(
                (baseCost + surchargeAmount) * normalizedDiscountValue / 100m,
                2,
                MidpointRounding.AwayFromZero),
            EventConstants.DiscountFixed => normalizedDiscountValue,
            _ => 0m
        };

        var finalPrice = Math.Round(baseCost + surchargeAmount - discountAmount, 2, MidpointRounding.AwayFromZero);
        string? validationError = null;
        if (finalPrice < 0m)
        {
            validationError = $"El descuento aplicado (${discountAmount:N2}) supera el subtotal con recargo (${baseCost + surchargeAmount:N2}). El precio final del evento no puede ser negativo.";
        }

        return new EventPricingCalculationResult(
            TotalMinutes: totalMinutes,
            BaseCost: baseCost,
            SurchargePercentage: normalizedSurchargePct,
            SurchargeAmount: surchargeAmount,
            DiscountType: normalizedDiscountType,
            DiscountValue: normalizedDiscountValue,
            DiscountAmount: discountAmount,
            FinalPrice: finalPrice,
            Courts: courtQuotes,
            ValidationError: validationError
        );
    }

    /// <summary>
    /// Redondea hacia arriba al múltiplo de 1.000 inmediato para expresar un piso mínimo sugerido.
    /// Se aplica exclusivamente sobre el monto recomendado mostrado al usuario.
    /// </summary>
    public static decimal RoundUpToNextThousand(decimal amount)
    {
        if (amount <= 0m)
        {
            return 0m;
        }

        return Math.Ceiling(amount / 1000m) * 1000m;
    }

    /// <summary>
    /// Calcula el precio final autoritativo a partir del precio base manual definido por el administrador,
    /// aplicando recargo porcentual y descuento (porcentual o fijo, mutuamente excluyentes).
    /// </summary>
    public static EventCustomPricingResult CalculateCustomPricing(
        decimal customBasePrice,
        decimal surchargePercentage,
        string? discountType,
        decimal discountValue)
    {
        var baseCost = Math.Round(customBasePrice, 2, MidpointRounding.AwayFromZero);
        if (baseCost <= 0m)
        {
            return new EventCustomPricingResult(
                BaseCost: baseCost,
                SurchargePercentage: 0m,
                SurchargeAmount: 0m,
                DiscountType: null,
                DiscountValue: 0m,
                DiscountAmount: 0m,
                FinalPrice: 0m,
                ValidationError: "El precio base del evento debe ser mayor a 0.");
        }

        var normalizedSurchargePct = Math.Round(surchargePercentage, 2, MidpointRounding.AwayFromZero);
        var surchargeAmount = Math.Round(baseCost * normalizedSurchargePct / 100m, 2, MidpointRounding.AwayFromZero);

        var normalizedDiscountType = EventConstants.NormalizeDiscountType(discountType);
        var normalizedDiscountValue = normalizedDiscountType is null
            ? 0m
            : Math.Round(discountValue, 2, MidpointRounding.AwayFromZero);

        var discountAmount = normalizedDiscountType switch
        {
            EventConstants.DiscountPercentage => Math.Round(
                (baseCost + surchargeAmount) * normalizedDiscountValue / 100m,
                2,
                MidpointRounding.AwayFromZero),
            EventConstants.DiscountFixed => normalizedDiscountValue,
            _ => 0m
        };

        var finalPrice = Math.Round(baseCost + surchargeAmount - discountAmount, 2, MidpointRounding.AwayFromZero);
        string? validationError = null;
        if (finalPrice < 0m)
        {
            validationError = $"El descuento aplicado (${discountAmount:N2}) supera el subtotal con recargo (${baseCost + surchargeAmount:N2}). El precio final del evento no puede ser negativo.";
        }

        return new EventCustomPricingResult(
            BaseCost: baseCost,
            SurchargePercentage: normalizedSurchargePct,
            SurchargeAmount: surchargeAmount,
            DiscountType: normalizedDiscountType,
            DiscountValue: normalizedDiscountValue,
            DiscountAmount: discountAmount,
            FinalPrice: finalPrice,
            ValidationError: validationError);
    }

    private static CourtSportFallbackRate? SelectHighestHourlyFallback(IReadOnlyList<CourtSportFallbackRate> rates)
    {
        if (rates.Count == 0)
        {
            return null;
        }

        return rates
            .Where(r => r.DurationMinutes > 0)
            .OrderByDescending(r => r.BasePrice / r.DurationMinutes)
            .ThenByDescending(r => r.BasePrice)
            .ThenBy(r => r.SportName, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
    }

    private static List<ElementarySlot> MergeAdjacentSlots(List<ElementarySlot> slots)
    {
        if (slots.Count <= 1)
        {
            return slots;
        }

        var result = new List<ElementarySlot> { slots[0] };
        for (var i = 1; i < slots.Count; i++)
        {
            var prev = result[^1];
            var curr = slots[i];
            if (prev.End == curr.Start &&
                prev.IsOutsideOperatingHours == curr.IsOutsideOperatingHours &&
                prev.RateSource == curr.RateSource &&
                prev.StandardPrice == curr.StandardPrice &&
                prev.StandardDurationMinutes == curr.StandardDurationMinutes &&
                string.Equals(prev.SportName, curr.SportName, StringComparison.OrdinalIgnoreCase))
            {
                result[^1] = prev with { End = curr.End };
            }
            else
            {
                result.Add(curr);
            }
        }

        return result;
    }

    private static string FormatTimeSpan(TimeSpan ts) =>
        ts >= ComplexTimeHelper.EndOfDayTimeSpan
            ? "24:00"
            : $"{(int)ts.TotalHours:D2}:{ts.Minutes:D2}";
}
