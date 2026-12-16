using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MultiSport.Api.Features.Events.Models.Dtos;

namespace MultiSport.Api.Features.Events.Services;

public interface IEventService
{
    Task<Ok<IReadOnlyList<EventSummaryDto>>> GetListAsync(
        Guid complexId,
        string? status,
        DateOnly? fromDate,
        DateOnly? toDate,
        Guid? customerId,
        string? search,
        CancellationToken ct);

    Task<Results<Ok<EventDetailResponse>, NotFound>> GetDetailByIdAsync(
        Guid complexId,
        Guid eventId,
        CancellationToken ct);

    Task<Results<Ok<EventAvailabilityResponse>, BadRequest<ProblemDetails>>> CheckAvailabilityAsync(
        Guid complexId,
        EventAvailabilityRequest request,
        CancellationToken ct);

    Task<Results<Ok<EventReferencePriceResponse>, BadRequest<ProblemDetails>>> GetReferencePriceAsync(
        Guid complexId,
        EventReferencePriceRequest request,
        CancellationToken ct);

    Task<Results<Ok<EventQuoteResponse>, BadRequest<ProblemDetails>>> GetQuoteAsync(
        Guid complexId,
        EventQuoteRequest request,
        CancellationToken ct);

    Task<Results<Created<EventDetailResponse>, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> CreateAsync(
        Guid complexId,
        Guid userId,
        CreateEventRequest request,
        CancellationToken ct);

    Task<Results<Ok<EventDetailResponse>, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> UpdateAsync(
        Guid complexId,
        Guid userId,
        Guid eventId,
        UpdateEventRequest request,
        CancellationToken ct);

    Task<Results<Ok<EventPaymentResponse>, NotFound, BadRequest<ProblemDetails>>> RecordPaymentAsync(
        Guid complexId,
        Guid userId,
        Guid eventId,
        RecordEventPaymentRequest request,
        CancellationToken ct);

    Task<Results<NoContent, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> CancelAsync(
        Guid complexId,
        Guid userId,
        Guid eventId,
        CancelEventRequest request,
        CancellationToken ct);

    Task<int> CompleteExpiredEventsAsync(
        DateTimeOffset utcNow,
        CancellationToken ct);
}
