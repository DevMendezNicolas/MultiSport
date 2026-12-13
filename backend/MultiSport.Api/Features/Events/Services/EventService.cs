using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Events.Models.Dtos;
using MultiSport.Api.Features.Events.Models.Entities;
using MultiSport.Api.Features.Events.Repositories;
using Npgsql;

namespace MultiSport.Api.Features.Events.Services;

public sealed class EventService : IEventService
{
    private readonly IEventRepository _repository;
    private readonly ILogger<EventService> _logger;

    public EventService(IEventRepository repository, ILogger<EventService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<Ok<IReadOnlyList<EventSummaryDto>>> GetListAsync(
        Guid complexId,
        string? status,
        DateOnly? fromDate,
        DateOnly? toDate,
        Guid? customerId,
        string? search,
        CancellationToken ct)
    {
        DateTimeOffset? fromUtc = fromDate.HasValue
            ? ComplexTimeHelper.GetComplexDayBoundsUtc(fromDate.Value).StartUtc
            : null;
        DateTimeOffset? toUtc = toDate.HasValue
            ? ComplexTimeHelper.GetComplexDayBoundsUtc(toDate.Value).EndUtc
            : null;

        var list = await _repository.GetListAsync(complexId, status, fromUtc, toUtc, customerId, search, ct);
        return TypedResults.Ok(list);
    }

    public async Task<Results<Ok<EventDetailResponse>, NotFound>> GetDetailByIdAsync(
        Guid complexId,
        Guid eventId,
        CancellationToken ct)
    {
        var detail = await _repository.GetDetailByIdAsync(complexId, eventId, ct);
        return detail is null ? TypedResults.NotFound() : TypedResults.Ok(detail);
    }

    public async Task<Results<Ok<EventAvailabilityResponse>, BadRequest<ProblemDetails>>> CheckAvailabilityAsync(
        Guid complexId,
        EventAvailabilityRequest request,
        CancellationToken ct)
    {
        var distinctCourtIds = request.CourtIds.Distinct().ToList();
        var courtInputs = await _repository.GetCourtPricingInputsAsync(complexId, distinctCourtIds, ct);

        if (courtInputs.Count != distinctCourtIds.Count)
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Canchas inválidas",
                Detail = "Una o más canchas seleccionadas no existen o no se encuentran activas en el complejo."
            });
        }

        var conflicts = await _repository.FindConflictsAsync(
            complexId,
            distinctCourtIds,
            request.StartTimeUtc,
            request.EndTimeUtc,
            request.ExcludeEventId,
            ct);

        var totalMinutes = (int)Math.Round((request.EndTimeUtc - request.StartTimeUtc).TotalMinutes);

        return TypedResults.Ok(new EventAvailabilityResponse(
            TotalMinutes: totalMinutes,
            HasConflicts: conflicts.Count > 0,
            Conflicts: conflicts));
    }

    public async Task<Results<Ok<EventReferencePriceResponse>, BadRequest<ProblemDetails>>> GetReferencePriceAsync(
        Guid complexId,
        EventReferencePriceRequest request,
        CancellationToken ct)
    {
        var distinctCourtIds = request.CourtIds.Distinct().ToList();
        var courtInputs = await _repository.GetCourtPricingInputsAsync(complexId, distinctCourtIds, ct);

        if (courtInputs.Count != distinctCourtIds.Count)
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Canchas inválidas",
                Detail = "Una o más canchas seleccionadas no existen o no se encuentran activas en el complejo."
            });
        }

        var calculation = EventPricingEngine.Calculate(
            request.StartTimeUtc,
            request.EndTimeUtc,
            courtInputs,
            surchargePercentage: 0m,
            discountType: null,
            discountValue: 0m);

        var conflicts = await _repository.FindConflictsAsync(
            complexId,
            distinctCourtIds,
            request.StartTimeUtc,
            request.EndTimeUtc,
            request.ExcludeEventId,
            ct);

        var recommended = EventPricingEngine.RoundUpToNextThousand(calculation.BaseCost);

        return TypedResults.Ok(new EventReferencePriceResponse(
            StartTimeUtc: request.StartTimeUtc,
            EndTimeUtc: request.EndTimeUtc,
            TotalMinutes: calculation.TotalMinutes,
            ExactBaseCost: calculation.BaseCost,
            RecommendedBasePrice: recommended,
            RoundingPolicy: "ceil_to_thousand",
            HasConflicts: conflicts.Count > 0,
            Courts: calculation.Courts,
            Conflicts: conflicts));
    }

    public async Task<Results<Ok<EventQuoteResponse>, BadRequest<ProblemDetails>>> GetQuoteAsync(
        Guid complexId,
        EventQuoteRequest request,
        CancellationToken ct)
    {
        var distinctCourtIds = request.CourtIds.Distinct().ToList();
        var courtInputs = await _repository.GetCourtPricingInputsAsync(complexId, distinctCourtIds, ct);

        if (courtInputs.Count != distinctCourtIds.Count)
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Canchas inválidas",
                Detail = "Una o más canchas seleccionadas no existen o no se encuentran activas en el complejo."
            });
        }

        var calculation = EventPricingEngine.Calculate(
            request.StartTimeUtc,
            request.EndTimeUtc,
            courtInputs,
            request.SurchargePercentage,
            request.DiscountType,
            request.DiscountValue);

        if (calculation.ValidationError is not null)
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Descuento inválido",
                Detail = calculation.ValidationError
            });
        }

        var conflicts = await _repository.FindConflictsAsync(
            complexId,
            distinctCourtIds,
            request.StartTimeUtc,
            request.EndTimeUtc,
            request.ExcludeEventId,
            ct);

        return TypedResults.Ok(new EventQuoteResponse(
            StartTimeUtc: request.StartTimeUtc,
            EndTimeUtc: request.EndTimeUtc,
            TotalMinutes: calculation.TotalMinutes,
            BaseCost: calculation.BaseCost,
            SurchargePercentage: calculation.SurchargePercentage,
            SurchargeAmount: calculation.SurchargeAmount,
            DiscountType: calculation.DiscountType,
            DiscountValue: calculation.DiscountValue,
            DiscountAmount: calculation.DiscountAmount,
            FinalPrice: calculation.FinalPrice,
            HasConflicts: conflicts.Count > 0,
            Courts: calculation.Courts,
            Conflicts: conflicts,
            RecommendedBasePrice: EventPricingEngine.RoundUpToNextThousand(calculation.BaseCost)
        ));
    }

    public async Task<Results<Created<EventDetailResponse>, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> CreateAsync(
        Guid complexId,
        Guid userId,
        CreateEventRequest request,
        CancellationToken ct)
    {
        var distinctCourtIds = request.CourtIds.Distinct().ToList();
        var courtInputs = await _repository.GetCourtPricingInputsAsync(complexId, distinctCourtIds, ct);

        if (courtInputs.Count != distinctCourtIds.Count)
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Canchas inválidas",
                Detail = "Una o más canchas seleccionadas no existen o no se encuentran activas en el complejo."
            });
        }

        // Cálculo autoritativo en backend a partir del precio base manual definido por el administrador
        var pricing = EventPricingEngine.CalculateCustomPricing(
            request.CustomBasePrice,
            request.SurchargePercentage,
            request.DiscountType,
            request.DiscountValue);

        if (pricing.ValidationError is not null)
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Precio final inválido",
                Detail = pricing.ValidationError
            });
        }

        if (request.InitialPaymentAmount > pricing.FinalPrice)
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Pago inicial inválido",
                Detail = "El monto de la seña o pago inicial no puede superar el precio final del evento."
            });
        }

        var now = DateTimeOffset.UtcNow;
        var eventId = Guid.NewGuid();

        var ev = new EventEntity
        {
            Id = eventId,
            ComplexId = complexId,
            CustomerId = request.CustomerId,
            Title = request.Title.Trim(),
            EventType = request.EventType.Trim().ToLowerInvariant(),
            Status = EventConstants.StatusConfirmed,
            StartTimeUtc = request.StartTimeUtc,
            EndTimeUtc = request.EndTimeUtc,
            EstimatedAttendees = request.EstimatedAttendees,
            AllowOutsideOperatingHours = true,
            PricingMode = EventConstants.PricingModeManual,
            ReferenceBaseCost = request.ReferenceBaseCost.HasValue
                ? Math.Round(request.ReferenceBaseCost.Value, 2, MidpointRounding.AwayFromZero)
                : null,
            BaseCost = pricing.BaseCost,
            SurchargePercentage = pricing.SurchargePercentage,
            SurchargeAmount = pricing.SurchargeAmount,
            DiscountType = pricing.DiscountType,
            DiscountValue = pricing.DiscountValue,
            DiscountAmount = pricing.DiscountAmount,
            FinalPrice = pricing.FinalPrice,
            PaidAmount = request.InitialPaymentAmount,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            CreatedAt = now,
            CreatedBy = userId,
            UpdatedAt = now,
            UpdatedBy = userId
        };

        var eventCourts = distinctCourtIds.Select(courtId => new EventCourtEntity
        {
            Id = Guid.NewGuid(),
            EventId = eventId,
            CourtId = courtId,
            CalculatedBaseCost = 0m,
            PricingBreakdownJson = "[]",
            CreatedAt = now
        }).ToList();

        EventPaymentEntity? initialPayment = null;
        if (request.InitialPaymentAmount > 0m)
        {
            initialPayment = new EventPaymentEntity
            {
                Id = Guid.NewGuid(),
                EventId = eventId,
                Amount = request.InitialPaymentAmount,
                PaymentMethod = (request.InitialPaymentMethod ?? "cash").Trim().ToLowerInvariant(),
                PaymentType = request.InitialPaymentAmount >= pricing.FinalPrice
                    ? EventConstants.PaymentFull
                    : EventConstants.PaymentDeposit,
                Status = "approved",
                Notes = "Seña o pago inicial al confirmar el evento",
                CreatedAt = now,
                CreatedBy = userId
            };
        }

        try
        {
            var writeResult = await _repository.CreateEventAtomicallyAsync(ev, eventCourts, initialPayment, ct);
            if (writeResult.Status != EventWriteStatus.Success)
            {
                return MapWriteFailureForCreate(writeResult);
            }
        }
        catch (PostgresException ex) when (ex.SqlState == "23P01")
        {
            _logger.LogWarning("Conflicto GiST al crear evento {EventId} en complejo {ComplexId}: {Message}", eventId, complexId, ex.Message);
            return TypedResults.Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflicto de disponibilidad",
                Detail = "Una o más canchas seleccionadas fueron reservadas simultáneamente por otra operación en el rango horario indicado."
            });
        }

        _logger.LogInformation("Evento {EventId} creado con {CourtsCount} canchas en complejo {ComplexId}", eventId, eventCourts.Count, complexId);
        var created = await _repository.GetDetailByIdAsync(complexId, eventId, ct);
        return TypedResults.Created($"/api/v1/events/{eventId}", created!);
    }

    public async Task<Results<Ok<EventDetailResponse>, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> UpdateAsync(
        Guid complexId,
        Guid userId,
        Guid eventId,
        UpdateEventRequest request,
        CancellationToken ct)
    {
        var existing = await _repository.GetEntityByIdAsync(complexId, eventId, ct);
        if (existing is null)
        {
            return TypedResults.NotFound();
        }

        if (existing.Status == EventConstants.StatusCancelled || existing.Status == EventConstants.StatusCompleted)
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Evento no editable",
                Detail = "No es posible editar un evento que se encuentra cancelado o completado."
            });
        }

        var distinctCourtIds = request.CourtIds.Distinct().ToList();
        var courtInputs = await _repository.GetCourtPricingInputsAsync(complexId, distinctCourtIds, ct);
        if (courtInputs.Count != distinctCourtIds.Count)
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Canchas inválidas",
                Detail = "Una o más canchas seleccionadas no existen o no se encuentran activas en el complejo."
            });
        }

        var pricing = EventPricingEngine.CalculateCustomPricing(
            request.CustomBasePrice,
            request.SurchargePercentage,
            request.DiscountType,
            request.DiscountValue);

        if (pricing.ValidationError is not null)
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Precio final inválido",
                Detail = pricing.ValidationError
            });
        }

        if (pricing.FinalPrice < existing.PaidAmount)
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Precio final inferior a lo ya abonado",
                Detail = $"El nuevo precio final (${pricing.FinalPrice:N2}) no puede ser menor al monto ya pagado (${existing.PaidAmount:N2})."
            });
        }

        var now = DateTimeOffset.UtcNow;
        existing.CustomerId = request.CustomerId;
        existing.Title = request.Title.Trim();
        existing.EventType = request.EventType.Trim().ToLowerInvariant();
        existing.StartTimeUtc = request.StartTimeUtc;
        existing.EndTimeUtc = request.EndTimeUtc;
        existing.EstimatedAttendees = request.EstimatedAttendees;
        existing.PricingMode = EventConstants.PricingModeManual;
        if (request.ReferenceBaseCost.HasValue)
        {
            existing.ReferenceBaseCost = Math.Round(request.ReferenceBaseCost.Value, 2, MidpointRounding.AwayFromZero);
        }
        existing.BaseCost = pricing.BaseCost;
        existing.SurchargePercentage = pricing.SurchargePercentage;
        existing.SurchargeAmount = pricing.SurchargeAmount;
        existing.DiscountType = pricing.DiscountType;
        existing.DiscountValue = pricing.DiscountValue;
        existing.DiscountAmount = pricing.DiscountAmount;
        existing.FinalPrice = pricing.FinalPrice;
        existing.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        existing.UpdatedAt = now;
        existing.UpdatedBy = userId;

        var newEventCourts = distinctCourtIds.Select(courtId => new EventCourtEntity
        {
            Id = Guid.NewGuid(),
            EventId = eventId,
            CourtId = courtId,
            CalculatedBaseCost = 0m,
            PricingBreakdownJson = "[]",
            CreatedAt = now
        }).ToList();

        try
        {
            var writeResult = await _repository.UpdateEventAtomicallyAsync(existing, newEventCourts, ct);
            if (writeResult.Status != EventWriteStatus.Success)
            {
                return MapWriteFailureForUpdate(writeResult);
            }
        }
        catch (PostgresException ex) when (ex.SqlState == "23P01")
        {
            _logger.LogWarning("Conflicto GiST al actualizar evento {EventId}: {Message}", eventId, ex.Message);
            return TypedResults.Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflicto de disponibilidad",
                Detail = "Una o más canchas seleccionadas presentan superposición con otra reserva en el nuevo horario indicado."
            });
        }

        _logger.LogInformation("Evento {EventId} actualizado en complejo {ComplexId}", eventId, complexId);
        var updated = await _repository.GetDetailByIdAsync(complexId, eventId, ct);
        return TypedResults.Ok(updated!);
    }

    public async Task<Results<Ok<EventPaymentResponse>, NotFound, BadRequest<ProblemDetails>>> RecordPaymentAsync(
        Guid complexId,
        Guid userId,
        Guid eventId,
        RecordEventPaymentRequest request,
        CancellationToken ct)
    {
        var ev = await _repository.GetEntityByIdAsync(complexId, eventId, ct);
        if (ev is null)
        {
            return TypedResults.NotFound();
        }

        if (ev.Status == EventConstants.StatusCancelled)
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Evento cancelado",
                Detail = "No se pueden registrar pagos sobre un evento cancelado."
            });
        }

        var remainingBalance = Math.Round(ev.FinalPrice - ev.PaidAmount, 2, MidpointRounding.AwayFromZero);
        if (request.Amount > remainingBalance)
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Monto excede el saldo pendiente",
                Detail = $"El pago ingresado (${request.Amount:N2}) supera el saldo pendiente del evento (${remainingBalance:N2})."
            });
        }

        var now = DateTimeOffset.UtcNow;
        var newPaidAmount = Math.Round(ev.PaidAmount + request.Amount, 2, MidpointRounding.AwayFromZero);

        var payment = new EventPaymentEntity
        {
            Id = Guid.NewGuid(),
            EventId = eventId,
            Amount = request.Amount,
            PaymentMethod = request.PaymentMethod.Trim().ToLowerInvariant(),
            PaymentType = request.PaymentType.Trim().ToLowerInvariant(),
            Status = "approved",
            ReceiptUrl = string.IsNullOrWhiteSpace(request.ReceiptUrl) ? null : request.ReceiptUrl.Trim(),
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            CreatedAt = now,
            CreatedBy = userId
        };

        var recorded = await _repository.RecordPaymentAsync(complexId, payment, newPaidAmount, userId, now, ct);
        if (recorded is null)
        {
            return TypedResults.NotFound();
        }

        _logger.LogInformation("Pago {PaymentId} registrado para evento {EventId} por {Amount}", recorded.Id, eventId, request.Amount);
        return TypedResults.Ok(recorded);
    }

    public async Task<Results<NoContent, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> CancelAsync(
        Guid complexId,
        Guid userId,
        Guid eventId,
        CancelEventRequest request,
        CancellationToken ct)
    {
        var ev = await _repository.GetEntityByIdAsync(complexId, eventId, ct);
        if (ev is null)
        {
            return TypedResults.NotFound();
        }

        if (ev.Status == EventConstants.StatusCancelled)
        {
            return TypedResults.Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Evento ya cancelado",
                Detail = "Este evento ya se encuentra cancelado."
            });
        }

        if (ev.Status == EventConstants.StatusCompleted)
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Evento completado",
                Detail = "No se puede cancelar un evento que ya fue marcado como completado."
            });
        }

        var now = DateTimeOffset.UtcNow;
        EventPaymentEntity? refundPayment = null;
        var newPaidAmount = ev.PaidAmount;

        if (request.RefundPaidAmount && ev.PaidAmount > 0m)
        {
            refundPayment = new EventPaymentEntity
            {
                Id = Guid.NewGuid(),
                EventId = eventId,
                Amount = -ev.PaidAmount,
                PaymentMethod = (request.RefundMethod ?? "cash").Trim().ToLowerInvariant(),
                PaymentType = EventConstants.PaymentRefund,
                Status = "approved",
                Notes = $"Reembolso por cancelación de evento: {request.Reason.Trim()}",
                CreatedAt = now,
                CreatedBy = userId
            };
            newPaidAmount = 0m;
        }

        var cancelled = await _repository.CancelEventAtomicallyAsync(
            complexId,
            eventId,
            request.Reason,
            refundPayment,
            newPaidAmount,
            userId,
            now,
            ct);

        if (!cancelled)
        {
            var latest = await _repository.GetEntityByIdAsync(complexId, eventId, ct);
            if (latest is null)
            {
                return TypedResults.NotFound();
            }

            if (latest.Status == EventConstants.StatusCompleted)
            {
                return TypedResults.BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Evento completado",
                    Detail = "No se puede cancelar un evento que ya fue completado automáticamente."
                });
            }

            return TypedResults.Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Evento ya cancelado",
                Detail = "Este evento ya se encuentra cancelado."
            });
        }

        _logger.LogInformation("Evento {EventId} cancelado y canchas liberadas en complejo {ComplexId}", eventId, complexId);
        return TypedResults.NoContent();
    }

    public async Task<int> CompleteExpiredEventsAsync(
        DateTimeOffset utcNow,
        CancellationToken ct)
    {
        var completedCount = await _repository.CompleteExpiredConfirmedEventsAsync(utcNow, ct);
        if (completedCount > 0)
        {
            _logger.LogInformation(
                "Se marcaron automáticamente como completados {CompletedCount} eventos cuyo cierre fue anterior o igual a {UtcNow}",
                completedCount,
                utcNow);
        }

        return completedCount;
    }

    private static Results<Created<EventDetailResponse>, BadRequest<ProblemDetails>, Conflict<ProblemDetails>> MapWriteFailureForCreate(
        EventWriteResult result)
    {
        if (result.Status == EventWriteStatus.Conflict)
        {
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflicto de disponibilidad en canchas",
                Detail = result.ErrorMessage
            };
            if (result.Conflicts is not null)
            {
                problem.Extensions["conflicts"] = result.Conflicts;
            }

            return TypedResults.Conflict(problem);
        }

        return TypedResults.BadRequest(new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "No se pudo crear el evento",
            Detail = result.ErrorMessage
        });
    }

    private static Results<Ok<EventDetailResponse>, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>> MapWriteFailureForUpdate(
        EventWriteResult result)
    {
        if (result.Status == EventWriteStatus.NotFound)
        {
            return TypedResults.NotFound();
        }

        if (result.Status == EventWriteStatus.Conflict)
        {
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflicto de disponibilidad en canchas",
                Detail = result.ErrorMessage
            };
            if (result.Conflicts is not null)
            {
                problem.Extensions["conflicts"] = result.Conflicts;
            }

            return TypedResults.Conflict(problem);
        }

        return TypedResults.BadRequest(new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "No se pudo actualizar el evento",
            Detail = result.ErrorMessage
        });
    }
}
