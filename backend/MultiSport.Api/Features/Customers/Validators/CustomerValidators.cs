using FluentValidation;
using MultiSport.Api.Features.Customers.Models.Dtos;
using MultiSport.Api.Features.Customers.Models.Entities;

namespace MultiSport.Api.Features.Customers.Validators;

public sealed class CreateCustomerRequestValidator : AbstractValidator<CreateCustomerRequest>
{
    public CreateCustomerRequestValidator()
    {
        RuleFor(x => x.CustomerType)
            .NotEmpty().WithMessage("El tipo de cliente es obligatorio.")
            .Must(type => CustomerConstants.ValidTypes.Contains(type.Trim()))
            .WithMessage("El tipo de cliente debe ser 'individual' o 'organization'.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre o razón social es obligatorio.")
            .MaximumLength(150).WithMessage("El nombre no puede superar los 150 caracteres.");

        RuleFor(x => x.DocumentNumber)
            .Must(CustomerConstants.IsValidDocumentNumber)
            .WithMessage("El DNI o CUIT/CUIL debe contener únicamente entre 7 y 15 dígitos numéricos (sin letras).");

        RuleFor(x => x.Phone)
            .NotEmpty().WithMessage("El teléfono de contacto es obligatorio.")
            .MaximumLength(50).WithMessage("El teléfono no puede superar los 50 caracteres.");

        RuleFor(x => x.Email)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("El formato del correo electrónico es inválido.")
            .MaximumLength(255).WithMessage("El correo electrónico no puede superar los 255 caracteres.");

        RuleFor(x => x.Notes)
            .MaximumLength(1000).WithMessage("Las notas no pueden superar los 1000 caracteres.");
    }
}

public sealed class UpdateCustomerRequestValidator : AbstractValidator<UpdateCustomerRequest>
{
    public UpdateCustomerRequestValidator()
    {
        RuleFor(x => x.CustomerType)
            .NotEmpty().WithMessage("El tipo de cliente es obligatorio.")
            .Must(type => CustomerConstants.ValidTypes.Contains(type.Trim()))
            .WithMessage("El tipo de cliente debe ser 'individual' o 'organization'.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre o razón social es obligatorio.")
            .MaximumLength(150).WithMessage("El nombre no puede superar los 150 caracteres.");

        RuleFor(x => x.DocumentNumber)
            .Must(CustomerConstants.IsValidDocumentNumber)
            .WithMessage("El DNI o CUIT/CUIL debe contener únicamente entre 7 y 15 dígitos numéricos (sin letras).");

        RuleFor(x => x.Phone)
            .NotEmpty().WithMessage("El teléfono de contacto es obligatorio.")
            .MaximumLength(50).WithMessage("El teléfono no puede superar los 50 caracteres.");

        RuleFor(x => x.Email)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("El formato del correo electrónico es inválido.")
            .MaximumLength(255).WithMessage("El correo electrónico no puede superar los 255 caracteres.");

        RuleFor(x => x.Notes)
            .MaximumLength(1000).WithMessage("Las notas no pueden superar los 1000 caracteres.");
    }
}
