using MultiSport.Api.Features.Events.Models.Dtos;
using MultiSport.Api.Features.Events.Models.Entities;
using MultiSport.Api.Features.Events.Services;

namespace MultiSport.Api.Features.Events.Repositories;

public enum EventWriteStatus
{
    Success,
    NotFound,
    CustomerNotFound,
    CourtNotFound,
    CourtWithoutSports,
    Conflict,
    InvalidState
}

public sealed record EventWriteResult(
    EventWriteStatus Status,
    string? ErrorMessage = null,
    IReadOnlyList<EventConflictDto>? Conflicts = null
);

public interface IEventRepository
{
    Task<IReadOnlyList<EventSummaryDto>> GetListAsync(
        Guid complexId,
        string? status,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        Guid? customerId,
        string? search,
        CancellationToken ct);

    Task<EventDetailResponse?> GetDetailByIdAsync(Guid complexId, Guid eventId, CancellationToken ct);

    Task<EventEntity?> GetEntityByIdAsync(Guid complexId, Guid eventId, CancellationToken ct);

    Task<IReadOnlyList<CourtPricingInput>> GetCourtPricingInputsAsync(
        Guid complexId,
        IReadOnlyList<Guid> courtIds,
        CancellationToken ct);

    Task<IReadOnlyList<EventConflictDto>> FindConflictsAsync(
        Guid complexId,
        IReadOnlyList<Guid> courtIds,
        DateTimeOffset startTimeUtc,
        DateTimeOffset endTimeUtc,
        Guid? excludeEventId,
        CancellationToken ct);

    Task<EventWriteResult> CreateEventAtomicallyAsync(
        EventEntity ev,
        IReadOnlyList<EventCourtEntity> eventCourts,
        EventPaymentEntity? initialPayment,
        CancellationToken ct);

    Task<EventWriteResult> UpdateEventAtomicallyAsync(
        EventEntity ev,
        IReadOnlyList<EventCourtEntity> newEventCourts,
        CancellationToken ct);

    Task<EventPaymentResponse?> RecordPaymentAsync(
        Guid complexId,
        EventPaymentEntity payment,
        decimal newPaidAmount,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);

    Task<bool> CancelEventAtomicallyAsync(
        Guid complexId,
        Guid eventId,
        string reason,
        EventPaymentEntity? refundPayment,
        decimal newPaidAmount,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);

    Task<int> CompleteExpiredConfirmedEventsAsync(
        DateTimeOffset utcNow,
        CancellationToken ct);
}
