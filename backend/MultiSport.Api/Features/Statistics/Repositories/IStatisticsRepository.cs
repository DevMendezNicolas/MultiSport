using MultiSport.Api.Features.Statistics.Models.Dtos;

namespace MultiSport.Api.Features.Statistics.Repositories;

public sealed record StatisticsActivityLedgerTotalsRow
{
    public string ActivityType { get; init; } = string.Empty;
    public int ActiveCount { get; init; }
    public int CancelledCount { get; init; }
    public int FullyBonifiedCount { get; init; }
    public decimal ValidGrossValueAmount { get; init; }
    public decimal ValidDiscountsAmount { get; init; }
    public decimal ValidValueAmount { get; init; }
    public decimal ValidGrossCollectedAmount { get; init; }
    public decimal ValidRefundsAmount { get; init; }
    public decimal ValidServiceRefundAmount { get; init; }
    public decimal ValidOverpaymentRefundAmount { get; init; }
    public decimal ValidExcessRefundAmount { get; init; }
    public decimal ValidNetAppliedAmount { get; init; }
    public decimal ValidNetCollectedAmount { get; init; }
    public decimal ValidOutstandingDebtAmount { get; init; }
    public decimal ValidOverpaymentAmount { get; init; }
    public decimal CancelledGrossCollectedAmount { get; init; }
    public decimal CancelledRefundsAmount { get; init; }
    public decimal CancelledNetRetainedAmount { get; init; }
}

public sealed record StatisticsSeriesBucketRow
{
    public string BucketKey { get; init; } = string.Empty;
    public decimal BookingsValueAmount { get; init; }
    public decimal EventsValueAmount { get; init; }
    public decimal TournamentsValueAmount { get; init; }
    public decimal BookingsCollectedAmount { get; init; }
    public decimal EventsCollectedAmount { get; init; }
    public decimal TournamentsCollectedAmount { get; init; }
}

public sealed record StatisticsPaymentMethodRow
{
    public string PaymentMethod { get; init; } = string.Empty;
    public int TransactionsCount { get; init; }
    public decimal GrossCollectedAmount { get; init; }
    public decimal RefundsAmount { get; init; }
    public decimal NetCollectedAmount { get; init; }
}

public sealed record StatisticsCourtAggRow
{
    public Guid CourtId { get; init; }
    public string CourtName { get; init; } = string.Empty;
    public string SurfaceType { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? DeletedAt { get; init; }
    public int BookingsCount { get; init; }
    public int TournamentMatchesCount { get; init; }
    public int EventsCount { get; init; }
    public decimal OccupiedMinutes { get; init; }
    public decimal ValidValueAmount { get; init; }
    public decimal ValidGrossCollectedAmount { get; init; }
    public decimal ValidRefundsAmount { get; init; }
    public decimal ValidServiceRefundAmount { get; init; }
    public decimal ValidOverpaymentRefundAmount { get; init; }
    public decimal ValidExcessRefundAmount { get; init; }
    public decimal ValidNetAppliedAmount { get; init; }
    public decimal ValidNetCollectedAmount { get; init; }
    public decimal ValidOutstandingDebtAmount { get; init; }
    public decimal ValidOverpaymentAmount { get; init; }
    public decimal CancelledGrossCollectedAmount { get; init; }
    public decimal CancelledRefundsAmount { get; init; }
    public decimal CancelledNetRetainedAmount { get; init; }
}

public sealed record StatisticsCourtRuleRow
{
    public Guid CourtId { get; init; }
    public int DayOfWeek { get; init; }
    public TimeOnly StartTime { get; init; }
    public TimeOnly EndTime { get; init; }
}

public sealed record StatisticsReconciliationSourceRow
{
    public string SourceKey { get; init; } = string.Empty;
    public decimal ValidValueAmount { get; init; }
    public decimal ValidGrossCollectedAmount { get; init; }
    public decimal ValidRefundsAmount { get; init; }
    public decimal ValidServiceRefundAmount { get; init; }
    public decimal ValidOverpaymentRefundAmount { get; init; }
    public decimal ValidExcessRefundAmount { get; init; }
    public decimal ValidNetAppliedAmount { get; init; }
    public decimal ValidNetCollectedAmount { get; init; }
    public decimal ValidOutstandingDebtAmount { get; init; }
    public decimal ValidOverpaymentAmount { get; init; }
    public decimal CancelledGrossCollectedAmount { get; init; }
    public decimal CancelledRefundsAmount { get; init; }
    public decimal CancelledNetRetainedAmount { get; init; }
}

public sealed record StatisticsSportAggRow
{
    public Guid? SportId { get; init; }
    public string SportName { get; init; } = string.Empty;
    public bool IsEventsBucket { get; init; }
    public int BookingsCount { get; init; }
    public int TournamentsCount { get; init; }
    public int EventsCount { get; init; }
    public decimal OccupiedMinutes { get; init; }
    public decimal ValidValueAmount { get; init; }
    public decimal ValidGrossCollectedAmount { get; init; }
    public decimal ValidRefundsAmount { get; init; }
    public decimal ValidServiceRefundAmount { get; init; }
    public decimal ValidOverpaymentRefundAmount { get; init; }
    public decimal ValidExcessRefundAmount { get; init; }
    public decimal ValidNetAppliedAmount { get; init; }
    public decimal ValidNetCollectedAmount { get; init; }
    public decimal ValidOutstandingDebtAmount { get; init; }
    public decimal ValidOverpaymentAmount { get; init; }
    public decimal CancelledGrossCollectedAmount { get; init; }
    public decimal CancelledRefundsAmount { get; init; }
    public decimal CancelledNetRetainedAmount { get; init; }
}

public sealed record StatisticsHeatmapRow
{
    public int DayOfWeek { get; init; }
    public int Hour { get; init; }
    public int ActivitiesCount { get; init; }
    public decimal OccupiedMinutes { get; init; }
}

public sealed record StatisticsTournamentAggRow
{
    public Guid TournamentId { get; init; }
    public string Name { get; init; } = string.Empty;
    public Guid SportId { get; init; }
    public string SportName { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string StartDate { get; init; } = string.Empty;
    public int ActiveTeamsCount { get; init; }
    public decimal RegistrationValidValueAmount { get; init; }
    public decimal MatchFeesValidValueAmount { get; init; }
    public decimal RegistrationValidNetCollectedAmount { get; init; }
    public decimal MatchFeesValidNetCollectedAmount { get; init; }
    public decimal ValidGrossCollectedAmount { get; init; }
    public decimal ValidRefundsAmount { get; init; }
    public decimal ValidServiceRefundAmount { get; init; }
    public decimal ValidOverpaymentRefundAmount { get; init; }
    public decimal ValidExcessRefundAmount { get; init; }
    public decimal ValidNetAppliedAmount { get; init; }
    public decimal ValidNetCollectedAmount { get; init; }
    public decimal ValidOutstandingDebtAmount { get; init; }
    public decimal ValidOverpaymentAmount { get; init; }
    public decimal CancelledGrossCollectedAmount { get; init; }
    public decimal CancelledRefundsAmount { get; init; }
    public decimal CancelledNetRetainedAmount { get; init; }
}

public sealed record StatisticsEventAggRow
{
    public Guid EventId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string EventType { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public DateTimeOffset StartTimeUtc { get; init; }
    public DateTimeOffset EndTimeUtc { get; init; }
    public int CourtsCount { get; init; }
    public decimal OriginalGrossValueAmount { get; init; }
    public decimal OriginalDiscountAmount { get; init; }
    public decimal OriginalFinalPrice { get; init; }
    public decimal GrossCollectedAmount { get; init; }
    public decimal RefundsAmount { get; init; }
    public decimal NetCollectedAmount { get; init; }
}

public sealed record StatisticsCustomerMetricsRow
{
    public Guid CustomerId { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public string CustomerType { get; init; } = string.Empty;
    public int BookingsCount { get; init; }
    public int EventsCount { get; init; }
    public decimal ValidValueAmount { get; init; }
    public decimal ValidNetAppliedAmount { get; init; }
    public decimal ValidNetCollectedAmount { get; init; }
    public decimal ValidOutstandingDebtAmount { get; init; }
    public decimal ValidServiceRefundAmount { get; init; }
    public decimal ValidOverpaymentAmount { get; init; }
    public decimal ValidExcessRefundAmount { get; init; }
    public decimal CancelledNetRetainedAmount { get; init; }
    public DateTimeOffset? LastActivityAt { get; init; }
}

public sealed record StatisticsCouponsSummaryRow
{
    public int ActiveRedemptionsCount { get; init; }
    public int ReleasedRedemptionsCount { get; init; }
    public int FullyBonifiedBookingsCount { get; init; }
    public decimal TotalCouponDiscountAmount { get; init; }
    public decimal TotalQuickDiscountAmount { get; init; }
    public decimal TotalEventDiscountAmount { get; init; }
}

public sealed record StatisticsTopCouponRow
{
    public Guid CouponId { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string DiscountType { get; init; } = string.Empty;
    public decimal DiscountValue { get; init; }
    public string EffectiveStatus { get; init; } = string.Empty;
    public int RedemptionsCount { get; init; }
    public int FullyBonifiedCount { get; init; }
    public decimal TotalDiscountAmount { get; init; }
    public decimal NetFinalPriceGenerated { get; init; }
}

public interface IStatisticsRepository
{
    Task<IReadOnlyList<StatisticsActivityLedgerTotalsRow>> GetActivityTotalsAsync(
        StatisticsResolvedFilter filter,
        DateOnly fromDate,
        DateOnly toDate,
        DateTimeOffset startUtc,
        DateTimeOffset endUtcExclusive,
        CancellationToken ct);

    Task<IReadOnlyList<StatisticsSeriesBucketRow>> GetRevenueSeriesAsync(
        StatisticsResolvedFilter filter,
        CancellationToken ct);

    Task<IReadOnlyList<StatisticsPaymentMethodRow>> GetPaymentMethodBreakdownAsync(
        StatisticsResolvedFilter filter,
        CancellationToken ct);

    Task<bool> HasActiveLegacyInfiniteRecurringRulesAsync(Guid complexId, CancellationToken ct);

    Task<(IReadOnlyList<StatisticsCourtAggRow> Courts, IReadOnlyList<StatisticsCourtRuleRow> Rules, IReadOnlyList<StatisticsReconciliationSourceRow> ReconciliationSources)> GetCourtPerformanceAsync(
        StatisticsResolvedFilter filter,
        CancellationToken ct);

    Task<IReadOnlyList<StatisticsSportAggRow>> GetSportPerformanceAsync(
        StatisticsResolvedFilter filter,
        CancellationToken ct);

    Task<IReadOnlyList<StatisticsHeatmapRow>> GetDemandHeatmapAsync(
        StatisticsResolvedFilter filter,
        CancellationToken ct);

    Task<IReadOnlyList<StatisticsTournamentAggRow>> GetTournamentBreakdownAsync(
        StatisticsResolvedFilter filter,
        CancellationToken ct);

    Task<IReadOnlyList<StatisticsEventAggRow>> GetEventBreakdownAsync(
        StatisticsResolvedFilter filter,
        CancellationToken ct);

    Task<(int NewCustomersCount, IReadOnlyList<StatisticsCustomerMetricsRow> Customers)> GetCustomerMetricsAsync(
        StatisticsResolvedFilter filter,
        CancellationToken ct);

    Task<(StatisticsCouponsSummaryRow Summary, IReadOnlyList<StatisticsTopCouponRow> TopCoupons)> GetCouponMetricsAsync(
        StatisticsResolvedFilter filter,
        CancellationToken ct);
}
