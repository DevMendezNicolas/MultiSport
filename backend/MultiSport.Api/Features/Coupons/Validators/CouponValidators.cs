using FluentValidation;
using MultiSport.Api.Features.Coupons.Models.Dtos;

namespace MultiSport.Api.Features.Coupons.Validators;

public class CreateCouponRequestValidator : AbstractValidator<CreateCouponRequest>
{
    private static readonly string[] AllowedDiscountTypes = ["percentage", "fixed_amount"];

    public CreateCouponRequestValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("El código del cupón es obligatorio.")
            .MinimumLength(3).WithMessage("El código debe tener al menos 3 caracteres.")
            .MaximumLength(40).WithMessage("El código no puede superar los 40 caracteres.")
            .Matches("^[A-Za-z0-9_-]+$").WithMessage("El código solo puede contener letras, números, guiones (-) o guiones bajos (_), sin espacios.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre descriptivo del cupón es obligatorio.")
            .MaximumLength(120).WithMessage("El nombre no puede superar los 120 caracteres.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("La descripción no puede superar los 500 caracteres.")
            .When(x => !string.IsNullOrWhiteSpace(x.Description));

        RuleFor(x => x.DiscountType)
            .NotEmpty().WithMessage("El tipo de descuento es obligatorio.")
            .Must(t => AllowedDiscountTypes.Contains(t.Trim().ToLowerInvariant()))
            .WithMessage("El tipo de descuento debe ser 'percentage' o 'fixed_amount'.");

        RuleFor(x => x.DiscountValue)
            .GreaterThan(0).WithMessage("El valor del descuento debe ser mayor a 0.");

        RuleFor(x => x.DiscountValue)
            .LessThanOrEqualTo(100)
            .When(x => string.Equals(x.DiscountType?.Trim(), "percentage", StringComparison.OrdinalIgnoreCase))
            .WithMessage("El descuento porcentual no puede superar el 100%.");

        RuleFor(x => x.ValidUntil)
            .Must((req, validUntil) => !validUntil.HasValue || validUntil.Value >= req.ValidFrom)
            .WithMessage("La fecha de fin de vigencia no puede ser anterior a la fecha de inicio.");

        RuleFor(x => x.SportIds)
            .Must(ids => ids is { Count: > 0 })
            .When(x => x.IsSportRestricted)
            .WithMessage("Seleccioná al menos un deporte para un cupón restringido por disciplina.");

        RuleFor(x => x.CustomerIds)
            .Must(ids => ids is { Count: > 0 })
            .When(x => x.IsCustomerRestricted)
            .WithMessage("Seleccioná al menos un cliente para un cupón exclusivo de clientes.");

        RuleFor(x => x.MaxUsesTotal)
            .GreaterThanOrEqualTo(1)
            .When(x => x.MaxUsesTotal.HasValue)
            .WithMessage("El límite global de usos debe ser al menos 1.");

        RuleFor(x => x.MaxUsesPerCustomer)
            .GreaterThanOrEqualTo(1)
            .When(x => x.MaxUsesPerCustomer.HasValue)
            .WithMessage("El límite de usos por cliente debe ser al menos 1.");

        RuleFor(x => x)
            .Must(x => !x.MaxUsesTotal.HasValue || !x.MaxUsesPerCustomer.HasValue || x.MaxUsesPerCustomer.Value <= x.MaxUsesTotal.Value)
            .WithMessage("El límite de usos por cliente no puede superar el límite global total del cupón.");
    }
}

public class UpdateCouponRequestValidator : AbstractValidator<UpdateCouponRequest>
{
    private static readonly string[] AllowedDiscountTypes = ["percentage", "fixed_amount"];

    public UpdateCouponRequestValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("El código del cupón es obligatorio.")
            .MinimumLength(3).WithMessage("El código debe tener al menos 3 caracteres.")
            .MaximumLength(40).WithMessage("El código no puede superar los 40 caracteres.")
            .Matches("^[A-Za-z0-9_-]+$").WithMessage("El código solo puede contener letras, números, guiones (-) o guiones bajos (_), sin espacios.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre descriptivo del cupón es obligatorio.")
            .MaximumLength(120).WithMessage("El nombre no puede superar los 120 caracteres.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("La descripción no puede superar los 500 caracteres.")
            .When(x => !string.IsNullOrWhiteSpace(x.Description));

        RuleFor(x => x.DiscountType)
            .NotEmpty().WithMessage("El tipo de descuento es obligatorio.")
            .Must(t => AllowedDiscountTypes.Contains(t.Trim().ToLowerInvariant()))
            .WithMessage("El tipo de descuento debe ser 'percentage' o 'fixed_amount'.");

        RuleFor(x => x.DiscountValue)
            .GreaterThan(0).WithMessage("El valor del descuento debe ser mayor a 0.");

        RuleFor(x => x.DiscountValue)
            .LessThanOrEqualTo(100)
            .When(x => string.Equals(x.DiscountType?.Trim(), "percentage", StringComparison.OrdinalIgnoreCase))
            .WithMessage("El descuento porcentual no puede superar el 100%.");

        RuleFor(x => x.ValidUntil)
            .Must((req, validUntil) => !validUntil.HasValue || validUntil.Value >= req.ValidFrom)
            .WithMessage("La fecha de fin de vigencia no puede ser anterior a la fecha de inicio.");

        RuleFor(x => x.SportIds)
            .Must(ids => ids is { Count: > 0 })
            .When(x => x.IsSportRestricted)
            .WithMessage("Seleccioná al menos un deporte para un cupón restringido por disciplina.");

        RuleFor(x => x.CustomerIds)
            .Must(ids => ids is { Count: > 0 })
            .When(x => x.IsCustomerRestricted)
            .WithMessage("Seleccioná al menos un cliente para un cupón exclusivo de clientes.");

        RuleFor(x => x.MaxUsesTotal)
            .GreaterThanOrEqualTo(1)
            .When(x => x.MaxUsesTotal.HasValue)
            .WithMessage("El límite global de usos debe ser al menos 1.");

        RuleFor(x => x.MaxUsesPerCustomer)
            .GreaterThanOrEqualTo(1)
            .When(x => x.MaxUsesPerCustomer.HasValue)
            .WithMessage("El límite de usos por cliente debe ser al menos 1.");

        RuleFor(x => x)
            .Must(x => !x.MaxUsesTotal.HasValue || !x.MaxUsesPerCustomer.HasValue || x.MaxUsesPerCustomer.Value <= x.MaxUsesTotal.Value)
            .WithMessage("El límite de usos por cliente no puede superar el límite global total del cupón.");
    }
}

public class CancelCouponRequestValidator : AbstractValidator<CancelCouponRequest>
{
    public CancelCouponRequestValidator()
    {
        RuleFor(x => x.Reason)
            .MaximumLength(300).WithMessage("El motivo de baja no puede superar los 300 caracteres.")
            .When(x => !string.IsNullOrWhiteSpace(x.Reason));
    }
}

public class ValidateCouponRequestValidator : AbstractValidator<ValidateCouponRequest>
{
    public ValidateCouponRequestValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Ingresá un código de cupón.");

        RuleFor(x => x.SportId)
            .NotEmpty().WithMessage("El deporte del turno es obligatorio para validar el cupón.");

        RuleFor(x => x.BasePriceAfterQuickDiscount)
            .GreaterThanOrEqualTo(0).WithMessage("El precio base del turno no puede ser negativo.");
    }
}
