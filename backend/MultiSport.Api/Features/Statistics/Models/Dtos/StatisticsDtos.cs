namespace MultiSport.Api.Features.Statistics.Models.Dtos;

public static class StatisticsConstants
{
    public const string ActivityAll = "all";
    public const string ActivityBookings = "bookings";
    public const string ActivityEvents = "events";
    public const string ActivityTournaments = "tournaments";

    public const string GranularityDay = "day";
    public const string GranularityWeek = "week";
    public const string GranularityMonth = "month";

    public const int MaxDateRangeDays = 732; // ~24 meses

    public static readonly string[] ValidActivityTypes = [ActivityAll, ActivityBookings, ActivityEvents, ActivityTournaments];
}

public sealed record StatisticsQueryRequest(
    DateOnly? FromDate,
    DateOnly? ToDate,
    Guid? CourtId,
    Guid? SportId,
    string? ActivityType
);

public sealed record StatisticsResolvedFilter(
    Guid ComplexId,
    DateOnly FromDate,
    DateOnly ToDate,
    DateTimeOffset StartUtc,
    DateTimeOffset EndUtcExclusive,
    DateOnly PreviousFromDate,
    DateOnly PreviousToDate,
    DateTimeOffset PreviousStartUtc,
    DateTimeOffset PreviousEndUtcExclusive,
    string Granularity,
    Guid? CourtId,
    Guid? SportId,
    string ActivityType
);

// 1. OVERVIEW
public sealed record StatisticsOverviewKpisDto(
    // Actividades vigentes
    decimal ValidGrossValueAmount,
    decimal ValidDiscountsAmount,
    decimal ValidValueAmount,
    decimal PreviousValidValueAmount,
    decimal? ValidValueDeltaPercent,
    decimal ValidGrossCollectedAmount,
    decimal ValidRefundsAmount,
    decimal ValidServiceRefundAmount,
    decimal ValidOverpaymentRefundAmount,
    decimal ValidExcessRefundAmount,
    decimal ValidNetAppliedAmount,
    decimal ValidNetCollectedAmount,
    decimal PreviousValidNetCollectedAmount,
    decimal? ValidNetCollectedDeltaPercent,
    decimal ValidOutstandingDebtAmount,
    decimal ValidOverpaymentAmount,
    // Actividades canceladas / bajas
    decimal CancelledGrossCollectedAmount,
    decimal CancelledRefundsAmount,
    decimal CancelledNetRetainedAmount,
    // Dinero total efectivamente retenido (Vigentes + Canceladas)
    decimal TotalGrossCollectedAmount,
    decimal TotalRefundsAmount,
    decimal TotalNetCollectedAmount,
    decimal PreviousTotalNetCollectedAmount,
    decimal? TotalNetCollectedDeltaPercent,
    // Conteos operativos
    int ActiveActivitiesCount,
    int CancelledActivitiesCount,
    decimal CancellationRatePercent,
    int FullyBonifiedBookingsCount
);

public sealed record StatisticsRevenueSeriesPointDto(
    string BucketKey,
    string Label,
    decimal BookingsValueAmount,
    decimal EventsValueAmount,
    decimal TournamentsValueAmount,
    decimal TotalValueAmount,
    decimal BookingsCollectedAmount,
    decimal EventsCollectedAmount,
    decimal TournamentsCollectedAmount,
    decimal TotalCollectedAmount
);

public sealed record StatisticsActivityBreakdownItemDto(
    string ActivityType,
    string Label,
    int ActiveActivitiesCount,
    int CancelledActivitiesCount,
    decimal ValidGrossValueAmount,
    decimal ValidDiscountsAmount,
    decimal ValidValueAmount,
    decimal ValidGrossCollectedAmount,
    decimal ValidRefundsAmount,
    decimal ValidServiceRefundAmount,
    decimal ValidOverpaymentRefundAmount,
    decimal ValidExcessRefundAmount,
    decimal ValidNetAppliedAmount,
    decimal ValidNetCollectedAmount,
    decimal ValidOutstandingDebtAmount,
    decimal ValidOverpaymentAmount,
    decimal CancelledGrossCollectedAmount,
    decimal CancelledRefundsAmount,
    decimal CancelledNetRetainedAmount,
    decimal TotalNetCollectedAmount,
    decimal SharePercent
);

public sealed record StatisticsPaymentMethodItemDto(
    string PaymentMethod,
    string Label,
    int TransactionsCount,
    decimal GrossCollectedAmount,
    decimal RefundsAmount,
    decimal NetCollectedAmount,
    decimal SharePercent
);

public sealed record StatisticsOverviewResponse(
    string FromDate,
    string ToDate,
    string PreviousFromDate,
    string PreviousToDate,
    string Granularity,
    string ActivityType,
    StatisticsOverviewKpisDto Kpis,
    IReadOnlyList<StatisticsRevenueSeriesPointDto> RevenueSeries,
    IReadOnlyList<StatisticsActivityBreakdownItemDto> ActivityBreakdown,
    IReadOnlyList<StatisticsPaymentMethodItemDto> PaymentMethodBreakdown,
    bool HasLegacyInfiniteRecurringRules
);

// 2. COURTS & SPORTS
public sealed record StatisticsCourtPerformanceItemDto(
    Guid CourtId,
    string CourtName,
    string SurfaceType,
    bool IsActive,
    int BookingsCount,
    int TournamentMatchesCount,
    int EventsCount,
    decimal OccupiedHours,
    decimal ApproximateAvailableHours,
    decimal? ApproximateOccupancyPercent,
    decimal ValidValueAmount,
    decimal ValidGrossCollectedAmount,
    decimal ValidRefundsAmount,
    decimal ValidServiceRefundAmount,
    decimal ValidOverpaymentRefundAmount,
    decimal ValidExcessRefundAmount,
    decimal ValidNetAppliedAmount,
    decimal ValidNetCollectedAmount,
    decimal ValidOutstandingDebtAmount,
    decimal ValidOverpaymentAmount,
    decimal CancelledGrossCollectedAmount,
    decimal CancelledRefundsAmount,
    decimal CancelledNetRetainedAmount,
    decimal TotalNetCollectedAmount
);

public sealed record StatisticsComplexReconciliationRowDto(
    string SourceKey,
    string Label,
    string? DetailNote,
    decimal ValidValueAmount,
    decimal ValidGrossCollectedAmount,
    decimal ValidRefundsAmount,
    decimal ValidServiceRefundAmount,
    decimal ValidOverpaymentRefundAmount,
    decimal ValidExcessRefundAmount,
    decimal ValidNetAppliedAmount,
    decimal ValidNetCollectedAmount,
    decimal ValidOutstandingDebtAmount,
    decimal ValidOverpaymentAmount,
    decimal CancelledGrossCollectedAmount,
    decimal CancelledRefundsAmount,
    decimal CancelledNetRetainedAmount,
    decimal TotalNetCollectedAmount
);

public sealed record StatisticsCourtReconciliationDto(
    IReadOnlyList<StatisticsComplexReconciliationRowDto> Sources,
    // Subtotales explícitos para conciliación directa con la tabla de canchas
    decimal DirectCourtsValidValueAmount,
    decimal DirectCourtsValidNetCollectedAmount,
    decimal DirectCourtsValidOutstandingDebtAmount,
    decimal DirectCourtsCancelledNetRetainedAmount,
    decimal DirectCourtsTotalNetCollectedAmount,
    decimal MultiCourtEventsValidValueAmount,
    decimal MultiCourtEventsValidNetCollectedAmount,
    decimal MultiCourtEventsCancelledNetRetainedAmount,
    decimal UnassignedMatchesValidValueAmount,
    decimal UnassignedMatchesValidNetCollectedAmount,
    decimal UnassignedMatchesCancelledNetRetainedAmount,
    decimal TournamentRegistrationsValidValueAmount,
    decimal TournamentRegistrationsValidNetCollectedAmount,
    decimal TournamentRegistrationsCancelledNetRetainedAmount,
    // Totales consolidados del complejo (idénticos al Resumen General)
    decimal TotalComplexValidValueAmount,
    decimal TotalComplexValidGrossCollectedAmount,
    decimal TotalComplexValidRefundsAmount,
    decimal TotalComplexValidServiceRefundAmount,
    decimal TotalComplexValidOverpaymentRefundAmount,
    decimal TotalComplexValidExcessRefundAmount,
    decimal TotalComplexValidNetAppliedAmount,
    decimal TotalComplexValidNetCollectedAmount,
    decimal TotalComplexValidOutstandingDebtAmount,
    decimal TotalComplexValidOverpaymentAmount,
    decimal TotalComplexCancelledGrossCollectedAmount,
    decimal TotalComplexCancelledRefundsAmount,
    decimal TotalComplexCancelledNetRetainedAmount,
    decimal TotalComplexTotalNetCollectedAmount,
    string Explanation
);

public sealed record StatisticsSportPerformanceItemDto(
    Guid? SportId,
    string SportName,
    bool IsEventsBucket,
    int BookingsCount,
    int TournamentsCount,
    int EventsCount,
    decimal OccupiedHours,
    decimal ValidValueAmount,
    decimal ValidGrossCollectedAmount,
    decimal ValidRefundsAmount,
    decimal ValidServiceRefundAmount,
    decimal ValidOverpaymentRefundAmount,
    decimal ValidExcessRefundAmount,
    decimal ValidNetAppliedAmount,
    decimal ValidNetCollectedAmount,
    decimal ValidOutstandingDebtAmount,
    decimal ValidOverpaymentAmount,
    decimal CancelledGrossCollectedAmount,
    decimal CancelledRefundsAmount,
    decimal CancelledNetRetainedAmount,
    decimal TotalNetCollectedAmount,
    decimal SharePercent
);

public sealed record StatisticsHeatmapCellDto(
    int DayOfWeek,
    int Hour,
    int ActivitiesCount,
    decimal OccupiedMinutes
);

public sealed record StatisticsCourtsSportsResponse(
    string FromDate,
    string ToDate,
    string OccupancyApproximationDisclosure,
    IReadOnlyList<StatisticsCourtPerformanceItemDto> Courts,
    StatisticsCourtReconciliationDto CourtReconciliation,
    IReadOnlyList<StatisticsSportPerformanceItemDto> Sports,
    IReadOnlyList<StatisticsHeatmapCellDto> DemandHeatmap
);

// 3. TOURNAMENTS & EVENTS
public sealed record StatisticsTournamentsSummaryDto(
    int ValidTournamentsCount,
    int ActiveTournamentsCount,
    int CompletedTournamentsCount,
    int CancelledTournamentsCount,
    int ActiveTeamsCount,
    decimal RegistrationValidValueAmount,
    decimal MatchFeesValidValueAmount,
    decimal ValidValueAmount,
    decimal RegistrationValidNetCollectedAmount,
    decimal MatchFeesValidNetCollectedAmount,
    decimal ValidGrossCollectedAmount,
    decimal ValidRefundsAmount,
    decimal ValidServiceRefundAmount,
    decimal ValidOverpaymentRefundAmount,
    decimal ValidExcessRefundAmount,
    decimal ValidNetAppliedAmount,
    decimal ValidNetCollectedAmount,
    decimal ValidOutstandingDebtAmount,
    decimal ValidOverpaymentAmount,
    decimal CancelledGrossCollectedAmount,
    decimal CancelledRefundsAmount,
    decimal CancelledNetRetainedAmount,
    decimal TotalGrossCollectedAmount,
    decimal TotalRefundsAmount,
    decimal TotalNetCollectedAmount
);

public sealed record StatisticsTournamentRowDto(
    Guid TournamentId,
    string Name,
    Guid SportId,
    string SportName,
    string Status,
    string StartDate,
    bool IsCancelled,
    int ActiveTeamsCount,
    decimal RegistrationValidValueAmount,
    decimal MatchFeesValidValueAmount,
    decimal ValidValueAmount,
    decimal ValidGrossCollectedAmount,
    decimal ValidRefundsAmount,
    decimal ValidServiceRefundAmount,
    decimal ValidOverpaymentRefundAmount,
    decimal ValidExcessRefundAmount,
    decimal ValidNetAppliedAmount,
    decimal ValidNetCollectedAmount,
    decimal ValidOutstandingDebtAmount,
    decimal ValidOverpaymentAmount,
    decimal CancelledGrossCollectedAmount,
    decimal CancelledRefundsAmount,
    decimal CancelledNetRetainedAmount,
    decimal TotalNetCollectedAmount
);

public sealed record StatisticsEventsSummaryDto(
    int ValidEventsCount,
    int ConfirmedEventsCount,
    int CompletedEventsCount,
    int CancelledEventsCount,
    decimal ValidGrossValueAmount,
    decimal ValidDiscountsAmount,
    decimal ValidValueAmount,
    decimal ValidGrossCollectedAmount,
    decimal ValidRefundsAmount,
    decimal ValidServiceRefundAmount,
    decimal ValidOverpaymentRefundAmount,
    decimal ValidExcessRefundAmount,
    decimal ValidNetAppliedAmount,
    decimal ValidNetCollectedAmount,
    decimal ValidOutstandingDebtAmount,
    decimal ValidOverpaymentAmount,
    decimal CancelledGrossCollectedAmount,
    decimal CancelledRefundsAmount,
    decimal CancelledNetRetainedAmount,
    decimal TotalGrossCollectedAmount,
    decimal TotalRefundsAmount,
    decimal TotalNetCollectedAmount
);

public sealed record StatisticsEventTypeBreakdownItemDto(
    string EventType,
    string Label,
    int EventsCount,
    decimal ValidValueAmount,
    decimal ValidNetCollectedAmount,
    decimal ValidOutstandingDebtAmount
);

public sealed record StatisticsEventRowDto(
    Guid EventId,
    string Title,
    string EventType,
    string Status,
    string CustomerName,
    DateTimeOffset StartTimeUtc,
    DateTimeOffset EndTimeUtc,
    int CourtsCount,
    decimal OriginalFinalPrice,
    decimal ValidValueAmount,
    decimal GrossCollectedAmount,
    decimal RefundsAmount,
    decimal ServiceRefundAmount,
    decimal OverpaymentRefundAmount,
    decimal ExcessRefundAmount,
    decimal NetAppliedAmount,
    decimal NetCollectedAmount,
    decimal OutstandingDebtAmount,
    decimal OverpaymentAmount,
    decimal RetainedAmount
);

public sealed record StatisticsTournamentsEventsResponse(
    string FromDate,
    string ToDate,
    StatisticsTournamentsSummaryDto TournamentsSummary,
    IReadOnlyList<StatisticsTournamentRowDto> Tournaments,
    StatisticsEventsSummaryDto EventsSummary,
    IReadOnlyList<StatisticsEventTypeBreakdownItemDto> EventsByType,
    IReadOnlyList<StatisticsEventRowDto> Events
);

// 4. CUSTOMERS & COUPONS
public sealed record StatisticsCustomersSummaryDto(
    int ActiveCustomersInPeriodCount,
    int RepeatCustomersCount,
    int SingleVisitCustomersCount,
    int NewCustomersInPeriodCount,
    decimal RepeatRatePercent,
    string ExcludesTournamentsDisclosure
);

public sealed record StatisticsTopCustomerItemDto(
    Guid CustomerId,
    string CustomerName,
    string CustomerType,
    int BookingsCount,
    int EventsCount,
    int TotalActivities,
    decimal ValidValueAmount,
    decimal ValidNetAppliedAmount,
    decimal ValidNetCollectedAmount,
    decimal ValidOutstandingDebtAmount,
    decimal ValidServiceRefundAmount,
    decimal ValidOverpaymentAmount,
    decimal ValidExcessRefundAmount,
    decimal CancelledNetRetainedAmount,
    decimal TotalNetCollectedAmount,
    DateTimeOffset? LastActivityAt
);

public sealed record StatisticsCouponsSummaryDto(
    int ActiveRedemptionsCount,
    int ReleasedRedemptionsCount,
    int FullyBonifiedBookingsCount,
    decimal TotalCouponDiscountAmount,
    decimal TotalQuickDiscountAmount,
    decimal TotalEventDiscountAmount,
    decimal TotalAllDiscountsAmount
);

public sealed record StatisticsTopCouponItemDto(
    Guid CouponId,
    string Code,
    string Name,
    string DiscountType,
    decimal DiscountValue,
    string EffectiveStatus,
    int RedemptionsCount,
    int FullyBonifiedCount,
    decimal TotalDiscountAmount,
    decimal NetFinalPriceGenerated
);

public sealed record StatisticsCustomersCouponsResponse(
    string FromDate,
    string ToDate,
    StatisticsCustomersSummaryDto CustomersSummary,
    IReadOnlyList<StatisticsTopCustomerItemDto> TopCustomers,
    StatisticsCouponsSummaryDto CouponsSummary,
    IReadOnlyList<StatisticsTopCouponItemDto> TopCoupons
);
