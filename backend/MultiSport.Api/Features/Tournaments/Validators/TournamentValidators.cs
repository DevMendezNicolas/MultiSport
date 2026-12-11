using FluentValidation;
using MultiSport.Api.Features.Tournaments.Models.Dtos;
using MultiSport.Api.Features.Tournaments.Models.Entities;

namespace MultiSport.Api.Features.Tournaments.Validators;

public sealed class CreateTournamentRequestValidator : AbstractValidator<CreateTournamentRequest>
{
    public CreateTournamentRequestValidator()
    {
        RuleFor(x => x.SportId)
            .NotEmpty().WithMessage("Debe seleccionar una disciplina deportiva.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre del torneo es obligatorio.")
            .MaximumLength(150).WithMessage("El nombre del torneo no puede superar los 150 caracteres.");

        RuleFor(x => x.Format)
            .Must(f => TournamentConstants.ValidFormats.Contains(f))
            .WithMessage("El formato debe ser league, knockout, league_playoffs o groups_playoffs.");

        RuleFor(x => x.EndDate)
            .GreaterThanOrEqualTo(x => x.StartDate)
            .When(x => x.EndDate.HasValue)
            .WithMessage("La fecha de finalización no puede ser anterior a la fecha de inicio.");

        RuleFor(x => x.MatchDurationMinutes)
            .InclusiveBetween(15, 240).WithMessage("La duración del partido debe estar entre 15 y 240 minutos.")
            .Must(d => d % 15 == 0).WithMessage("La duración del partido debe ser múltiplo de 15 minutos.");

        RuleFor(x => x.PlayoffAdvantageMode)
            .Must(m => TournamentConstants.ValidPlayoffAdvantageModes.Contains(m))
            .WithMessage("El criterio de desempate en playoffs debe ser penalties o higher_seed_advantage.");

        RuleFor(x => x.FixtureMode)
            .Must(m => TournamentConstants.ValidFixtureModes.Contains(m))
            .WithMessage("El modo de fixture debe ser random o manual.");

        RuleFor(x => x.MinPlayersPerTeam)
            .GreaterThanOrEqualTo(1).WithMessage("El mínimo de jugadores por equipo debe ser al menos 1.");

        RuleFor(x => x.MaxPlayersPerTeam)
            .GreaterThanOrEqualTo(x => x.MinPlayersPerTeam)
            .WithMessage("El máximo de jugadores por equipo debe ser mayor o igual al mínimo.")
            .LessThanOrEqualTo(50).WithMessage("El máximo de jugadores por equipo no puede superar 50.");

        RuleFor(x => x.YellowCardsForSuspension)
            .InclusiveBetween(0, 20).WithMessage("El límite de tarjetas amarillas debe estar entre 0 y 20.");

        RuleFor(x => x.RegistrationFeePerTeam)
            .GreaterThanOrEqualTo(0).WithMessage("El valor de inscripción no puede ser negativo.");

        RuleFor(x => x.MatchFeePerTeam)
            .GreaterThanOrEqualTo(0).WithMessage("El valor por partido no puede ser negativo.");

        RuleFor(x => x.GroupCount)
            .NotNull().InclusiveBetween(2, 16)
            .When(x => x.Format == "groups_playoffs")
            .WithMessage("Para fase de grupos y playoffs debe definir entre 2 y 16 zonas.");

        RuleFor(x => x.QualifiersPerGroup)
            .NotNull().InclusiveBetween(1, 8)
            .When(x => x.Format == "groups_playoffs")
            .WithMessage("Debe indicar cuántos equipos clasifican por zona (entre 1 y 8).");

        RuleFor(x => x.BestThirdPlacesCount)
            .InclusiveBetween(0, 8)
            .WithMessage("La cantidad de mejores terceros debe estar entre 0 y 8.");

        RuleFor(x => x.PlayoffQualifiersCount)
            .NotNull().InclusiveBetween(2, 32)
            .When(x => x.Format == "league_playoffs")
            .WithMessage("Para liga con playoffs debe indicar entre 2 y 32 clasificados.");

        RuleFor(x => x.SetsToWin)
            .InclusiveBetween(1, 5)
            .When(x => x.SetsToWin.HasValue)
            .WithMessage("La cantidad de sets para ganar debe estar entre 1 y 5.");
    }
}

public sealed class UpdateTournamentRequestValidator : AbstractValidator<UpdateTournamentRequest>
{
    public UpdateTournamentRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre del torneo es obligatorio.")
            .MaximumLength(150);

        RuleFor(x => x.EndDate)
            .GreaterThanOrEqualTo(x => x.StartDate)
            .When(x => x.EndDate.HasValue)
            .WithMessage("La fecha de finalización no puede ser anterior al inicio.");

        RuleFor(x => x.MatchDurationMinutes)
            .InclusiveBetween(15, 240)
            .Must(d => d % 15 == 0)
            .WithMessage("La duración del partido debe ser múltiplo de 15 minutos (15 a 240).");

        RuleFor(x => x.MinPlayersPerTeam).GreaterThanOrEqualTo(1);
        RuleFor(x => x.MaxPlayersPerTeam).GreaterThanOrEqualTo(x => x.MinPlayersPerTeam).LessThanOrEqualTo(50);
        RuleFor(x => x.YellowCardsForSuspension).InclusiveBetween(0, 20);
        RuleFor(x => x.RegistrationFeePerTeam).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MatchFeePerTeam).GreaterThanOrEqualTo(0);

        RuleFor(x => x.Format)
            .Must(f => f is null || TournamentConstants.ValidFormats.Contains(f))
            .WithMessage("Formato de torneo inválido.");

        RuleFor(x => x.PlayoffAdvantageMode)
            .Must(m => m is null || TournamentConstants.ValidPlayoffAdvantageModes.Contains(m))
            .WithMessage("Criterio de desempate en playoffs inválido.");

        RuleFor(x => x.FixtureMode)
            .Must(m => m is null || TournamentConstants.ValidFixtureModes.Contains(m))
            .WithMessage("Modo de fixture inválido.");
    }
}

public sealed class CancelTournamentRequestValidator : AbstractValidator<CancelTournamentRequest>
{
    public CancelTournamentRequestValidator()
    {
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Debe indicar un motivo para cancelar el torneo.")
            .MaximumLength(300);
    }
}

public sealed class CreateTournamentPlayerRequestValidator : AbstractValidator<CreateTournamentPlayerRequest>
{
    public CreateTournamentPlayerRequestValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("El nombre completo del jugador es obligatorio.")
            .MaximumLength(150);

        RuleFor(x => x.DocumentNumber)
            .NotEmpty().WithMessage("El DNI del jugador es obligatorio.")
            .MaximumLength(30)
            .Must(doc => TournamentConstants.IsValidStrictDni(doc))
            .When(x => !x.PlayerId.HasValue)
            .WithMessage("El DNI debe contener exactamente 8 dígitos numéricos (sin letras, puntos ni espacios).");

        RuleFor(x => x.JerseyNumber)
            .InclusiveBetween(0, 999)
            .When(x => x.JerseyNumber.HasValue)
            .WithMessage("El dorsal debe estar entre 0 y 999.");
    }
}

public sealed class UpsertTournamentPlayerRequestValidator : AbstractValidator<UpsertTournamentPlayerRequest>
{
    public UpsertTournamentPlayerRequestValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("El nombre completo del jugador es obligatorio.")
            .MaximumLength(150);

        RuleFor(x => x.DocumentNumber)
            .NotEmpty().WithMessage("El DNI del jugador es obligatorio.")
            .MaximumLength(30)
            .Must(doc => TournamentConstants.IsValidStrictDni(doc))
            .When(x => !x.Id.HasValue && !x.PlayerId.HasValue)
            .WithMessage("El DNI debe contener exactamente 8 dígitos numéricos (sin letras, puntos ni espacios).");

        RuleFor(x => x.JerseyNumber)
            .InclusiveBetween(0, 999)
            .When(x => x.JerseyNumber.HasValue);
    }
}

public sealed class CreateTournamentTeamRequestValidator : AbstractValidator<CreateTournamentTeamRequest>
{
    public CreateTournamentTeamRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre del equipo es obligatorio.")
            .MaximumLength(120);

        RuleFor(x => x.CaptainName)
            .NotEmpty().WithMessage("El nombre del capitán o delegado es obligatorio.")
            .MaximumLength(150);

        RuleFor(x => x.CaptainPhone)
            .NotEmpty().WithMessage("El teléfono de contacto del capitán es obligatorio.")
            .MaximumLength(50);

        RuleFor(x => x.CaptainEmail)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.CaptainEmail))
            .WithMessage("El correo electrónico del capitán no tiene un formato válido.");

        RuleFor(x => x.RegistrationFeeOverride)
            .GreaterThanOrEqualTo(0).When(x => x.RegistrationFeeOverride.HasValue);

        RuleForEach(x => x.Players).SetValidator(new CreateTournamentPlayerRequestValidator());
    }
}

public sealed class UpdateTournamentTeamRequestValidator : AbstractValidator<UpdateTournamentTeamRequest>
{
    public UpdateTournamentTeamRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.CaptainName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.CaptainPhone).NotEmpty().MaximumLength(50);
        RuleFor(x => x.CaptainEmail)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.CaptainEmail));
        RuleFor(x => x.RegistrationFeeOverride)
            .GreaterThanOrEqualTo(0).When(x => x.RegistrationFeeOverride.HasValue);
        RuleForEach(x => x.Players).SetValidator(new UpsertTournamentPlayerRequestValidator());
    }
}

public sealed class ReplaceTournamentTeamRequestValidator : AbstractValidator<ReplaceTournamentTeamRequest>
{
    public ReplaceTournamentTeamRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.CaptainName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.CaptainPhone).NotEmpty().MaximumLength(50);
        RuleFor(x => x.CaptainEmail)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.CaptainEmail));
        RuleFor(x => x.RegistrationFeeOverride)
            .GreaterThanOrEqualTo(0).When(x => x.RegistrationFeeOverride.HasValue);
        RuleForEach(x => x.Players).SetValidator(new CreateTournamentPlayerRequestValidator());
    }
}

public sealed class GenerateFixtureRequestValidator : AbstractValidator<GenerateFixtureRequest>
{
    public GenerateFixtureRequestValidator()
    {
        RuleFor(x => x.Mode)
            .Must(m => m is "random" or "manual_empty")
            .WithMessage("El modo de generación debe ser random o manual_empty.");
    }
}

public sealed class UpsertManualMatchRequestValidator : AbstractValidator<UpsertManualMatchRequest>
{
    public UpsertManualMatchRequestValidator()
    {
        RuleFor(x => x.StageId).NotEmpty();
        RuleFor(x => x.RoundNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.HomeTeamId).NotEmpty();
        RuleFor(x => x.AwayTeamId).NotEmpty()
            .NotEqual(x => x.HomeTeamId).WithMessage("Un equipo no puede enfrentarse contra sí mismo.");
        RuleFor(x => x.LegNumber).InclusiveBetween(1, 2);
    }
}

public sealed class GeneratePlayoffsRequestValidator : AbstractValidator<GeneratePlayoffsRequest>
{
    public GeneratePlayoffsRequestValidator()
    {
        RuleFor(x => x.CustomSeeds)
            .Must(seeds => seeds is null || seeds.Select(s => s.TeamId).Distinct().Count() == seeds.Count)
            .WithMessage("No puede repetir el mismo equipo en los cruces de playoffs.");
    }
}

public sealed class ScheduleTournamentMatchRequestValidator : AbstractValidator<ScheduleTournamentMatchRequest>
{
    public ScheduleTournamentMatchRequestValidator()
    {
        RuleFor(x => x.CourtId).NotEmpty().WithMessage("Debe seleccionar una cancha compatible.");
        RuleFor(x => x.DurationMinutesOverride)
            .InclusiveBetween(15, 240)
            .Must(d => d % 15 == 0)
            .When(x => x.DurationMinutesOverride.HasValue)
            .WithMessage("La duración sobrescrita debe ser múltiplo de 15 minutos (15 a 240).");
        RuleFor(x => x.MatchFeePerTeamOverride)
            .GreaterThanOrEqualTo(0)
            .When(x => x.MatchFeePerTeamOverride.HasValue);
    }
}

public sealed class BatchScheduleRoundRequestValidator : AbstractValidator<BatchScheduleRoundRequest>
{
    public BatchScheduleRoundRequestValidator()
    {
        RuleFor(x => x.CourtIds)
            .NotEmpty().WithMessage("Debe seleccionar al menos una cancha disponible.");

        RuleFor(x => x.WindowStartLocal)
            .NotEmpty().WithMessage("Debe indicar hora de inicio de la franja.");

        RuleFor(x => x.WindowEndLocal)
            .NotEmpty().WithMessage("Debe indicar hora de finalización de la franja.");
    }
}

public sealed class RecordMatchResultRequestValidator : AbstractValidator<RecordMatchResultRequest>
{
    public RecordMatchResultRequestValidator()
    {
        RuleFor(x => x.WalkoverWinnerSide)
            .Must(s => s is "home" or "away")
            .When(x => x.IsWalkover)
            .WithMessage("En un Walkover debe indicar el equipo ganador (home o away).");

        RuleFor(x => x.HomeScore).GreaterThanOrEqualTo(0).When(x => x.HomeScore.HasValue);
        RuleFor(x => x.AwayScore).GreaterThanOrEqualTo(0).When(x => x.AwayScore.HasValue);
        RuleFor(x => x.HomePenaltyScore).GreaterThanOrEqualTo(0).When(x => x.HomePenaltyScore.HasValue);
        RuleFor(x => x.AwayPenaltyScore).GreaterThanOrEqualTo(0).When(x => x.AwayPenaltyScore.HasValue);

        RuleForEach(x => x.Sets).ChildRules(set =>
        {
            set.RuleFor(s => s.SetNumber).GreaterThanOrEqualTo(1);
            set.RuleFor(s => s.HomeGames).GreaterThanOrEqualTo(0);
            set.RuleFor(s => s.AwayGames).GreaterThanOrEqualTo(0);
        });

        RuleForEach(x => x.Events).ChildRules(ev =>
        {
            ev.RuleFor(e => e.TeamId).NotEmpty();
            ev.RuleFor(e => e.PlayerId).NotEmpty();
            ev.RuleFor(e => e.EventType).Must(t => TournamentConstants.ValidEventTypes.Contains(t))
                .WithMessage("Tipo de evento de jugador inválido.");
            ev.RuleFor(e => e.Quantity).GreaterThanOrEqualTo(1).LessThanOrEqualTo(200);
        });
    }
}

public sealed class UpdateSuspensionRequestValidator : AbstractValidator<UpdateSuspensionRequest>
{
    public UpdateSuspensionRequestValidator()
    {
        RuleFor(x => x.MatchesTotal).InclusiveBetween(1, 50);
        RuleFor(x => x.Status)
            .Must(s => TournamentConstants.ValidSuspensionStatuses.Contains(s))
            .WithMessage("El estado de suspensión debe ser active, served o lifted.");
    }
}

public sealed class RecordTournamentPaymentRequestValidator : AbstractValidator<RecordTournamentPaymentRequest>
{
    public RecordTournamentPaymentRequestValidator()
    {
        RuleFor(x => x.ChargeConcept)
            .Must(c => TournamentConstants.ValidChargeConcepts.Contains(c))
            .WithMessage("El concepto debe ser registration o match_fee.");

        RuleFor(x => x.MatchId)
            .NotEmpty()
            .When(x => x.ChargeConcept == "match_fee")
            .WithMessage("Debe indicar el partido asociado al pago de canon por partido.");

        RuleFor(x => x.PaymentType)
            .Must(t => TournamentConstants.ValidPaymentTypes.Contains(t))
            .WithMessage("El tipo de movimiento debe ser payment, refund o adjustment.");

        RuleFor(x => x.PaymentMethod)
            .Must(m => TournamentConstants.ValidPaymentMethods.Contains(m))
            .WithMessage("El método de pago debe ser cash, transfer, card o mercadopago.");

        RuleFor(x => x.Amount)
            .LessThan(0)
            .When(x => x.PaymentType == "refund")
            .WithMessage("Los reembolsos deben registrarse con monto negativo.");

        RuleFor(x => x.Amount)
            .GreaterThan(0)
            .When(x => x.PaymentType != "refund")
            .WithMessage("Los pagos y ajustes deben registrarse con monto positivo.");
    }
}
