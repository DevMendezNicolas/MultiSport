using FluentValidation;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Events.Models.Dtos;
using MultiSport.Api.Features.Events.Models.Entities;

namespace MultiSport.Api.Features.Events.Validators;

internal static class EventValidationHelpers
{
    public static bool HasValidDuration(DateTimeOffset startUtc, DateTimeOffset endUtc)
    {
        if (endUtc <= startUtc)
        {
            return false;
        }

        return (endUtc - startUtc) <= EventConstants.MaxDuration;
    }

    public static bool HasValidDiscount(string? discountType, decimal discountValue)
    {
        var normalized = EventConstants.NormalizeDiscountType(discountType);
        if (normalized is null)
        {
            return discountValue == 0m;
        }

        if (!EventConstants.ValidDiscountTypes.Contains(normalized))
        {
            return false;
        }

        if (discountValue < 0m)
        {
            return false;
        }

        if (normalized == EventConstants.DiscountPercentage && discountValue > 100m)
        {
            return false;
        }

        return true;
    }

    public static bool HasDistinctValidCourts(IReadOnlyList<Guid>? courtIds)
    {
        if (courtIds is null || courtIds.Count == 0)
        {
            return false;
        }

        return courtIds.All(id => id != Guid.Empty) && courtIds.Distinct().Count() == courtIds.Count;
    }
}

public sealed class EventAvailabilityRequestValidator : AbstractValidator<EventAvailabilityRequest>
{
    public EventAvailabilityRequestValidator()
    {
        RuleFor(x => x.StartTimeUtc)
            .Must(ComplexTimeHelper.IsQuarterHourAligned)
            .WithMessage("La hora de inicio del evento debe estar alineada a intervalos exactos de 15 minutos (:00, :15, :30, :45).");

        RuleFor(x => x.EndTimeUtc)
            .Must(ComplexTimeHelper.IsQuarterHourAligned)
            .WithMessage("La hora de fin del evento debe estar alineada a intervalos exactos de 15 minutos (:00, :15, :30, :45).")
            .GreaterThan(x => x.StartTimeUtc)
            .WithMessage("La hora de fin del evento debe ser posterior a la hora de inicio.");

        RuleFor(x => x)
            .Must(x => EventValidationHelpers.HasValidDuration(x.StartTimeUtc, x.EndTimeUtc))
            .WithName("EndTimeUtc")
            .WithMessage("La duración continua de un evento no puede superar las 24 horas.");

        RuleFor(x => x.CourtIds)
            .Must(EventValidationHelpers.HasDistinctValidCourts)
            .WithMessage("Debe seleccionar al menos una cancha válida y sin duplicados.");
    }
}

public sealed class EventReferencePriceRequestValidator : AbstractValidator<EventReferencePriceRequest>
{
    public EventReferencePriceRequestValidator()
    {
        RuleFor(x => x.StartTimeUtc)
            .Must(ComplexTimeHelper.IsQuarterHourAligned)
            .WithMessage("La hora de inicio del evento debe estar alineada a intervalos exactos de 15 minutos (:00, :15, :30, :45).");

        RuleFor(x => x.EndTimeUtc)
            .Must(ComplexTimeHelper.IsQuarterHourAligned)
            .WithMessage("La hora de fin del evento debe estar alineada a intervalos exactos de 15 minutos (:00, :15, :30, :45).")
            .GreaterThan(x => x.StartTimeUtc)
            .WithMessage("La hora de fin del evento debe ser posterior a la hora de inicio.");

        RuleFor(x => x)
            .Must(x => EventValidationHelpers.HasValidDuration(x.StartTimeUtc, x.EndTimeUtc))
            .WithName("EndTimeUtc")
            .WithMessage("La duración continua de un evento no puede superar las 24 horas.");

        RuleFor(x => x.CourtIds)
            .Must(EventValidationHelpers.HasDistinctValidCourts)
            .WithMessage("Debe seleccionar al menos una cancha válida y sin duplicados.");
    }
}

public sealed class EventQuoteRequestValidator : AbstractValidator<EventQuoteRequest>
{
    public EventQuoteRequestValidator()
    {
        RuleFor(x => x.StartTimeUtc)
            .Must(ComplexTimeHelper.IsQuarterHourAligned)
            .WithMessage("La hora de inicio del evento debe estar alineada a intervalos exactos de 15 minutos (:00, :15, :30, :45).");

        RuleFor(x => x.EndTimeUtc)
            .Must(ComplexTimeHelper.IsQuarterHourAligned)
            .WithMessage("La hora de fin del evento debe estar alineada a intervalos exactos de 15 minutos (:00, :15, :30, :45).")
            .GreaterThan(x => x.StartTimeUtc)
            .WithMessage("La hora de fin del evento debe ser posterior a la hora de inicio.");

        RuleFor(x => x)
            .Must(x => EventValidationHelpers.HasValidDuration(x.StartTimeUtc, x.EndTimeUtc))
            .WithName("EndTimeUtc")
            .WithMessage("La duración continua de un evento no puede superar las 24 horas.");

        RuleFor(x => x.CourtIds)
            .Must(EventValidationHelpers.HasDistinctValidCourts)
            .WithMessage("Debe seleccionar al menos una cancha válida y sin duplicados.");

        RuleFor(x => x.SurchargePercentage)
            .InclusiveBetween(0m, 500m)
            .WithMessage("El porcentaje de recargo debe estar entre 0% y 500%.");

        RuleFor(x => x)
            .Must(x => EventValidationHelpers.HasValidDiscount(x.DiscountType, x.DiscountValue))
            .WithName("DiscountValue")
            .WithMessage("El descuento debe ser de tipo 'percentage' (0 a 100) o 'fixed' (mayor o igual a 0). Si no se aplica descuento, su valor debe ser 0.");
    }
}

public sealed class CreateEventRequestValidator : AbstractValidator<CreateEventRequest>
{
    public CreateEventRequestValidator()
    {
        RuleFor(x => x.CustomerId)
            .NotEmpty().WithMessage("Debe seleccionar un cliente para el evento.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("El título del evento es obligatorio.")
            .MaximumLength(180).WithMessage("El título del evento no puede superar los 180 caracteres.");

        RuleFor(x => x.EventType)
            .NotEmpty().WithMessage("El tipo de evento es obligatorio.")
            .Must(type => EventConstants.ValidEventTypes.Contains(type.Trim()))
            .WithMessage("Tipo de evento inválido. Valores permitidos: birthday, corporate, private_sports, full_day_rental, other.");

        RuleFor(x => x.StartTimeUtc)
            .Must(ComplexTimeHelper.IsQuarterHourAligned)
            .WithMessage("La hora de inicio del evento debe estar alineada a intervalos exactos de 15 minutos (:00, :15, :30, :45).");

        RuleFor(x => x.EndTimeUtc)
            .Must(ComplexTimeHelper.IsQuarterHourAligned)
            .WithMessage("La hora de fin del evento debe estar alineada a intervalos exactos de 15 minutos (:00, :15, :30, :45).")
            .GreaterThan(x => x.StartTimeUtc)
            .WithMessage("La hora de fin del evento debe ser posterior a la hora de inicio.");

        RuleFor(x => x)
            .Must(x => EventValidationHelpers.HasValidDuration(x.StartTimeUtc, x.EndTimeUtc))
            .WithName("EndTimeUtc")
            .WithMessage("La duración continua de un evento no puede superar las 24 horas.");

        RuleFor(x => x.CourtIds)
            .Must(EventValidationHelpers.HasDistinctValidCourts)
            .WithMessage("Debe seleccionar al menos una cancha válida y sin duplicados.");

        RuleFor(x => x.CustomBasePrice)
            .GreaterThan(0m)
            .WithMessage("El precio base del evento debe ser mayor a 0.");

        RuleFor(x => x.ReferenceBaseCost)
            .GreaterThanOrEqualTo(0m).When(x => x.ReferenceBaseCost.HasValue)
            .WithMessage("El valor de referencia no puede ser negativo.");

        RuleFor(x => x.EstimatedAttendees)
            .GreaterThan(0).When(x => x.EstimatedAttendees.HasValue)
            .WithMessage("La cantidad estimada de asistentes debe ser mayor a 0.");

        RuleFor(x => x.SurchargePercentage)
            .InclusiveBetween(0m, 500m)
            .WithMessage("El porcentaje de recargo debe estar entre 0% y 500%.");

        RuleFor(x => x)
            .Must(x => EventValidationHelpers.HasValidDiscount(x.DiscountType, x.DiscountValue))
            .WithName("DiscountValue")
            .WithMessage("El descuento debe ser de tipo 'percentage' (0 a 100) o 'fixed' (mayor o igual a 0). Si no se aplica descuento, su valor debe ser 0.");

        RuleFor(x => x.InitialPaymentAmount)
            .GreaterThanOrEqualTo(0m)
            .WithMessage("El pago o seña inicial no puede ser negativo.");

        RuleFor(x => x.InitialPaymentMethod)
            .Must(m => !string.IsNullOrWhiteSpace(m) && EventConstants.ValidPaymentMethods.Contains(m.Trim()))
            .When(x => x.InitialPaymentAmount > 0m)
            .WithMessage("Debe indicar un método de pago válido (cash, transfer, card, mercadopago) cuando registra una seña o pago inicial.");

        RuleFor(x => x.Notes)
            .MaximumLength(2000).WithMessage("Las notas no pueden superar los 2000 caracteres.");
    }
}

public sealed class UpdateEventRequestValidator : AbstractValidator<UpdateEventRequest>
{
    public UpdateEventRequestValidator()
    {
        RuleFor(x => x.CustomerId)
            .NotEmpty().WithMessage("Debe seleccionar un cliente para el evento.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("El título del evento es obligatorio.")
            .MaximumLength(180).WithMessage("El título del evento no puede superar los 180 caracteres.");

        RuleFor(x => x.EventType)
            .NotEmpty().WithMessage("El tipo de evento es obligatorio.")
            .Must(type => EventConstants.ValidEventTypes.Contains(type.Trim()))
            .WithMessage("Tipo de evento inválido.");

        RuleFor(x => x.StartTimeUtc)
            .Must(ComplexTimeHelper.IsQuarterHourAligned)
            .WithMessage("La hora de inicio del evento debe estar alineada a intervalos exactos de 15 minutos (:00, :15, :30, :45).");

        RuleFor(x => x.EndTimeUtc)
            .Must(ComplexTimeHelper.IsQuarterHourAligned)
            .WithMessage("La hora de fin del evento debe estar alineada a intervalos exactos de 15 minutos (:00, :15, :30, :45).")
            .GreaterThan(x => x.StartTimeUtc)
            .WithMessage("La hora de fin del evento debe ser posterior a la hora de inicio.");

        RuleFor(x => x)
            .Must(x => EventValidationHelpers.HasValidDuration(x.StartTimeUtc, x.EndTimeUtc))
            .WithName("EndTimeUtc")
            .WithMessage("La duración continua de un evento no puede superar las 24 horas.");

        RuleFor(x => x.CourtIds)
            .Must(EventValidationHelpers.HasDistinctValidCourts)
            .WithMessage("Debe seleccionar al menos una cancha válida y sin duplicados.");

        RuleFor(x => x.CustomBasePrice)
            .GreaterThan(0m)
            .WithMessage("El precio base del evento debe ser mayor a 0.");

        RuleFor(x => x.ReferenceBaseCost)
            .GreaterThanOrEqualTo(0m).When(x => x.ReferenceBaseCost.HasValue)
            .WithMessage("El valor de referencia no puede ser negativo.");

        RuleFor(x => x.EstimatedAttendees)
            .GreaterThan(0).When(x => x.EstimatedAttendees.HasValue)
            .WithMessage("La cantidad estimada de asistentes debe ser mayor a 0.");

        RuleFor(x => x.SurchargePercentage)
            .InclusiveBetween(0m, 500m)
            .WithMessage("El porcentaje de recargo debe estar entre 0% y 500%.");

        RuleFor(x => x)
            .Must(x => EventValidationHelpers.HasValidDiscount(x.DiscountType, x.DiscountValue))
            .WithName("DiscountValue")
            .WithMessage("El descuento debe ser de tipo 'percentage' (0 a 100) o 'fixed' (mayor o igual a 0). Si no se aplica descuento, su valor debe ser 0.");

        RuleFor(x => x.Notes)
            .MaximumLength(2000).WithMessage("Las notas no pueden superar los 2000 caracteres.");
    }
}

public sealed class RecordEventPaymentRequestValidator : AbstractValidator<RecordEventPaymentRequest>
{
    public RecordEventPaymentRequestValidator()
    {
        RuleFor(x => x.Amount)
            .GreaterThan(0m).WithMessage("El monto del pago debe ser mayor a 0.");

        RuleFor(x => x.PaymentMethod)
            .NotEmpty()
            .Must(m => EventConstants.ValidPaymentMethods.Contains(m.Trim()))
            .WithMessage("Método de pago inválido (cash, transfer, card, mercadopago).");

        RuleFor(x => x.PaymentType)
            .NotEmpty()
            .Must(t => EventConstants.ValidInboundPaymentTypes.Contains(t.Trim()))
            .WithMessage("Tipo de pago inválido (deposit, partial, full).");

        RuleFor(x => x.Notes)
            .MaximumLength(255).WithMessage("Las notas del pago no pueden superar los 255 caracteres.");
    }
}

public sealed class CancelEventRequestValidator : AbstractValidator<CancelEventRequest>
{
    public CancelEventRequestValidator()
    {
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Debe indicar el motivo de la cancelación del evento.")
            .MaximumLength(500).WithMessage("El motivo de cancelación no puede superar los 500 caracteres.");

        RuleFor(x => x.RefundMethod)
            .Must(m => !string.IsNullOrWhiteSpace(m) && EventConstants.ValidPaymentMethods.Contains(m.Trim()))
            .When(x => x.RefundPaidAmount)
            .WithMessage("Debe indicar un método de devolución válido cuando registra un reembolso.");
    }
}
