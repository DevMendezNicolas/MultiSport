namespace MultiSport.Api.Features.Events.Models.Dtos;

public record EventPricingSegmentDto(
    DateOnly LocalDate,
    int DayOfWeek,
    string StartTime,
    string EndTime,
    int OccupiedMinutes,
    decimal StandardPrice,
    int StandardDurationMinutes,
    decimal HourlyRate,
    decimal SegmentCost,
    bool IsOutsideOperatingHours,
    string RateSource,
    string? SportName
);

public record EventCourtQuoteDto(
    Guid CourtId,
    string CourtName,
    decimal CalculatedBaseCost,
    bool HasOutsideOperatingHours,
    IReadOnlyList<EventPricingSegmentDto> Segments
);

public record EventConflictDto(
    Guid CourtId,
    string CourtName,
    string ConflictType,
    string Description,
    DateTimeOffset? ConflictStartUtc = null,
    DateTimeOffset? ConflictEndUtc = null
);

public record EventAvailabilityRequest(
    DateTimeOffset StartTimeUtc,
    DateTimeOffset EndTimeUtc,
    IReadOnlyList<Guid> CourtIds,
    Guid? ExcludeEventId = null
);

public record EventAvailabilityResponse(
    int TotalMinutes,
    bool HasConflicts,
    IReadOnlyList<EventConflictDto> Conflicts
);

public record EventReferencePriceRequest(
    DateTimeOffset StartTimeUtc,
    DateTimeOffset EndTimeUtc,
    IReadOnlyList<Guid> CourtIds,
    Guid? ExcludeEventId = null
);

public record EventReferencePriceResponse(
    DateTimeOffset StartTimeUtc,
    DateTimeOffset EndTimeUtc,
    int TotalMinutes,
    decimal ExactBaseCost,
    decimal RecommendedBasePrice,
    string RoundingPolicy,
    bool HasConflicts,
    IReadOnlyList<EventCourtQuoteDto> Courts,
    IReadOnlyList<EventConflictDto> Conflicts
);

public record EventQuoteRequest(
    DateTimeOffset StartTimeUtc,
    DateTimeOffset EndTimeUtc,
    IReadOnlyList<Guid> CourtIds,
    decimal SurchargePercentage = 0m,
    string? DiscountType = null,
    decimal DiscountValue = 0m,
    Guid? ExcludeEventId = null
);

public record EventQuoteResponse(
    DateTimeOffset StartTimeUtc,
    DateTimeOffset EndTimeUtc,
    int TotalMinutes,
    decimal BaseCost,
    decimal SurchargePercentage,
    decimal SurchargeAmount,
    string? DiscountType,
    decimal DiscountValue,
    decimal DiscountAmount,
    decimal FinalPrice,
    bool HasConflicts,
    IReadOnlyList<EventCourtQuoteDto> Courts,
    IReadOnlyList<EventConflictDto> Conflicts,
    decimal RecommendedBasePrice = 0m
);

public record EventPaymentResponse
{
    public Guid Id { get; init; }
    public Guid EventId { get; init; }
    public decimal Amount { get; init; }
    public string PaymentMethod { get; init; } = string.Empty;
    public string PaymentType { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string? ReceiptUrl { get; init; }
    public string? Notes { get; init; }
    public DateTimeOffset CreatedAt { get; init; }

    public EventPaymentResponse() { }

    public EventPaymentResponse(
        Guid id,
        Guid eventId,
        decimal amount,
        string paymentMethod,
        string paymentType,
        string status,
        string? receiptUrl,
        string? notes,
        DateTimeOffset createdAt)
    {
        Id = id;
        EventId = eventId;
        Amount = amount;
        PaymentMethod = paymentMethod;
        PaymentType = paymentType;
        Status = status;
        ReceiptUrl = receiptUrl;
        Notes = notes;
        CreatedAt = createdAt;
    }
}

public record EventCourtDetailDto(
    Guid Id,
    Guid CourtId,
    string CourtName,
    decimal CalculatedBaseCost,
    IReadOnlyList<EventPricingSegmentDto> Segments
);

public record EventSummaryDto
{
    public Guid Id { get; init; }
    public Guid CustomerId { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public string CustomerPhone { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string EventType { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateTimeOffset StartTimeUtc { get; init; }
    public DateTimeOffset EndTimeUtc { get; init; }
    public int? EstimatedAttendees { get; init; }
    public int CourtsCount { get; init; }
    public string CourtNames { get; init; } = string.Empty;
    public decimal BaseCost { get; init; }
    public string PricingMode { get; init; } = string.Empty;
    public decimal? ReferenceBaseCost { get; init; }
    public decimal FinalPrice { get; init; }
    public decimal PaidAmount { get; init; }
    public decimal Balance { get; init; }
    public DateTimeOffset CreatedAt { get; init; }

    public EventSummaryDto() { }
}

public record EventDetailResponse(
    Guid Id,
    Guid ComplexId,
    Guid CustomerId,
    string CustomerName,
    string CustomerPhone,
    string? CustomerEmail,
    string CustomerType,
    string Title,
    string EventType,
    string Status,
    DateTimeOffset StartTimeUtc,
    DateTimeOffset EndTimeUtc,
    int? EstimatedAttendees,
    bool AllowOutsideOperatingHours,
    decimal BaseCost,
    decimal SurchargePercentage,
    decimal SurchargeAmount,
    string? DiscountType,
    decimal DiscountValue,
    decimal DiscountAmount,
    decimal FinalPrice,
    decimal PaidAmount,
    decimal Balance,
    string? Notes,
    string? CancellationReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<EventCourtDetailDto> Courts,
    IReadOnlyList<EventPaymentResponse> Payments,
    string PricingMode = "automatic_calculated",
    decimal? ReferenceBaseCost = null
);

public record CreateEventRequest(
    Guid CustomerId,
    string Title,
    string EventType,
    DateTimeOffset StartTimeUtc,
    DateTimeOffset EndTimeUtc,
    IReadOnlyList<Guid> CourtIds,
    decimal CustomBasePrice,
    int? EstimatedAttendees = null,
    decimal SurchargePercentage = 0m,
    string? DiscountType = null,
    decimal DiscountValue = 0m,
    decimal InitialPaymentAmount = 0m,
    string? InitialPaymentMethod = null,
    string? Notes = null,
    decimal? ReferenceBaseCost = null
);

public record UpdateEventRequest(
    Guid CustomerId,
    string Title,
    string EventType,
    DateTimeOffset StartTimeUtc,
    DateTimeOffset EndTimeUtc,
    IReadOnlyList<Guid> CourtIds,
    decimal CustomBasePrice,
    int? EstimatedAttendees = null,
    decimal SurchargePercentage = 0m,
    string? DiscountType = null,
    decimal DiscountValue = 0m,
    string? Notes = null,
    decimal? ReferenceBaseCost = null
);

public record RecordEventPaymentRequest(
    decimal Amount,
    string PaymentMethod,
    string PaymentType,
    string? ReceiptUrl = null,
    string? Notes = null
);

public record CancelEventRequest(
    string Reason,
    bool RefundPaidAmount = false,
    string? RefundMethod = null
);
