using FluentValidation;
using MultiSport.Api.Features.Sports.Models.Dtos;

namespace MultiSport.Api.Features.Sports.Validators;

public sealed class CreateCustomSportRequestValidator : AbstractValidator<CreateCustomSportRequest>
{
    public CreateCustomSportRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre del deporte es obligatorio.")
            .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length >= 2)
            .WithMessage("El nombre del deporte debe tener al menos 2 caracteres.")
            .MaximumLength(100).WithMessage("El nombre del deporte no puede superar los 100 caracteres.");

        RuleFor(x => x.MaxPlayers)
            .InclusiveBetween(1, 50)
            .WithMessage("La cantidad máxima de jugadores debe estar entre 1 y 50.");

        RuleFor(x => x.IconUrl)
            .MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.IconUrl))
            .WithMessage("El identificador de ícono no puede superar los 200 caracteres.");
    }
}

public sealed class UpdateCustomSportRequestValidator : AbstractValidator<UpdateCustomSportRequest>
{
    public UpdateCustomSportRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre del deporte es obligatorio.")
            .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length >= 2)
            .WithMessage("El nombre del deporte debe tener al menos 2 caracteres.")
            .MaximumLength(100).WithMessage("El nombre del deporte no puede superar los 100 caracteres.");

        RuleFor(x => x.MaxPlayers)
            .InclusiveBetween(1, 50)
            .WithMessage("La cantidad máxima de jugadores debe estar entre 1 y 50.");

        RuleFor(x => x.IconUrl)
            .MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.IconUrl))
            .WithMessage("El identificador de ícono no puede superar los 200 caracteres.");
    }
}
