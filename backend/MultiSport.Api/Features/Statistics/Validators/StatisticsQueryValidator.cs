using FluentValidation;
using MultiSport.Api.Features.Statistics.Models.Dtos;

namespace MultiSport.Api.Features.Statistics.Validators;

public sealed class StatisticsQueryValidator : AbstractValidator<StatisticsQueryRequest>
{
    public StatisticsQueryValidator()
    {
        RuleFor(x => x.ActivityType)
            .Must(v => string.IsNullOrWhiteSpace(v) || StatisticsConstants.ValidActivityTypes.Contains(v.Trim().ToLowerInvariant()))
            .WithMessage("El parámetro 'activityType' debe ser 'all', 'bookings', 'events' o 'tournaments'.");

        RuleFor(x => x)
            .Must(x => !x.FromDate.HasValue || !x.ToDate.HasValue || x.FromDate.Value <= x.ToDate.Value)
            .WithMessage("La fecha inicial ('fromDate') no puede ser posterior a la fecha final ('toDate').")
            .WithName("fromDate");

        RuleFor(x => x)
            .Must(x =>
            {
                if (!x.FromDate.HasValue || !x.ToDate.HasValue) return true;
                return (x.ToDate.Value.DayNumber - x.FromDate.Value.DayNumber) <= StatisticsConstants.MaxDateRangeDays;
            })
            .WithMessage($"El rango máximo consultable es de {StatisticsConstants.MaxDateRangeDays} días (24 meses).")
            .WithName("toDate");
    }
}
