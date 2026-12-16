using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Statistics.Models.Dtos;
using MultiSport.Api.Features.Statistics.Repositories;
using MultiSport.Api.Features.Statistics.Validators;

namespace MultiSport.Api.Features.Statistics.Services;

public sealed class StatisticsService : IStatisticsService
{
    private static readonly CultureInfo ArCulture = CultureInfo.GetCultureInfo("es-AR");

    private const string OccupancyDisclosure =
        "El porcentaje de ocupación es una aproximación calculada sobre la unión de franjas horarias vigentes de cada cancha (sin versionado histórico) y excluye horas excedentes por encima del 100% cuando existen eventos fuera de horario comercial.";

    private const string ReconciliationExplanation =
        "La tabla de canchas muestra los importes asignados directamente a cada cancha (turnos, partidos programados y eventos de una cancha). Los eventos multicancha, los partidos sin cancha asignada y las inscripciones de torneos se integran en esta conciliación una sola vez para que el total coincida exactamente con el Resumen General.";

    private const string CustomersExcludesTournamentsDisclosure =
        "Las métricas de clientes abarcan Turnos regulares y Eventos vigentes. Los pagos de torneos se imputan por equipo y no poseen vínculo directo con el padrón de clientes.";

    private readonly IStatisticsRepository _repository;
    private readonly StatisticsQueryValidator _validator = new();

    public StatisticsService(IStatisticsRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public async Task<Results<Ok<StatisticsOverviewResponse>, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> GetOverviewAsync(
        Guid complexId,
        StatisticsQueryRequest request,
        CancellationToken ct)
    {
        if (complexId == Guid.Empty) return TypedResults.Unauthorized();

        var (filter, error) = ResolveFilter(complexId, request);
        if (error is not null) return TypedResults.BadRequest(error);

        var currentRows = await _repository.GetActivityTotalsAsync(
            filter!, filter!.FromDate, filter.ToDate, filter.StartUtc, filter.EndUtcExclusive, ct);
        var previousRows = await _repository.GetActivityTotalsAsync(
            filter, filter.PreviousFromDate, filter.PreviousToDate, filter.PreviousStartUtc, filter.PreviousEndUtcExclusive, ct);
        var seriesRows = await _repository.GetRevenueSeriesAsync(filter, ct);
        var paymentMethodRows = await _repository.GetPaymentMethodBreakdownAsync(filter, ct);
        var hasLegacyRules = await _repository.HasActiveLegacyInfiniteRecurringRulesAsync(complexId, ct);

        var validGrossValue = Round2(currentRows.Sum(r => r.ValidGrossValueAmount));
        var validDiscounts = Round2(currentRows.Sum(r => r.ValidDiscountsAmount));
        var validValue = Round2(currentRows.Sum(r => r.ValidValueAmount));
        var previousValidValue = Round2(previousRows.Sum(r => r.ValidValueAmount));

        var validGrossCollected = Round2(currentRows.Sum(r => r.ValidGrossCollectedAmount));
        var validRefunds = Round2(currentRows.Sum(r => r.ValidRefundsAmount));
        var validServiceRefund = Round2(currentRows.Sum(r => r.ValidServiceRefundAmount));
        var validOverpaymentRefund = Round2(currentRows.Sum(r => r.ValidOverpaymentRefundAmount));
        var validExcessRefund = Round2(currentRows.Sum(r => r.ValidExcessRefundAmount));
        var validNetApplied = Round2(currentRows.Sum(r => r.ValidNetAppliedAmount));
        var validNetCollected = Round2(currentRows.Sum(r => r.ValidNetCollectedAmount));
        var previousValidNetCollected = Round2(previousRows.Sum(r => r.ValidNetCollectedAmount));
        var validOutstandingDebt = Round2(currentRows.Sum(r => r.ValidOutstandingDebtAmount));
        var validOverpayment = Round2(currentRows.Sum(r => r.ValidOverpaymentAmount));

        var cancelledGrossCollected = Round2(currentRows.Sum(r => r.CancelledGrossCollectedAmount));
        var cancelledRefunds = Round2(currentRows.Sum(r => r.CancelledRefundsAmount));
        var cancelledNetRetained = Round2(currentRows.Sum(r => r.CancelledNetRetainedAmount));

        var totalGrossCollected = Round2(validGrossCollected + cancelledGrossCollected);
        var totalRefunds = Round2(validRefunds + cancelledRefunds);
        var totalNetCollected = Round2(validNetCollected + cancelledNetRetained);
        var previousTotalNetCollected = Round2(previousRows.Sum(r => r.ValidNetCollectedAmount + r.CancelledNetRetainedAmount));

        var activeCount = currentRows.Sum(r => r.ActiveCount);
        var cancelledCount = currentRows.Sum(r => r.CancelledCount);
        var bonifiedCount = currentRows.Sum(r => r.FullyBonifiedCount);
        var totalOperatedForCancel = activeCount + cancelledCount;
        var cancelRate = totalOperatedForCancel > 0
            ? Math.Round((decimal)cancelledCount / totalOperatedForCancel * 100m, 1, MidpointRounding.AwayFromZero)
            : 0m;

        var kpis = new StatisticsOverviewKpisDto(
            ValidGrossValueAmount: validGrossValue,
            ValidDiscountsAmount: validDiscounts,
            ValidValueAmount: validValue,
            PreviousValidValueAmount: previousValidValue,
            ValidValueDeltaPercent: ComputeDeltaPercent(validValue, previousValidValue),
            ValidGrossCollectedAmount: validGrossCollected,
            ValidRefundsAmount: validRefunds,
            ValidServiceRefundAmount: validServiceRefund,
            ValidOverpaymentRefundAmount: validOverpaymentRefund,
            ValidExcessRefundAmount: validExcessRefund,
            ValidNetAppliedAmount: validNetApplied,
            ValidNetCollectedAmount: validNetCollected,
            PreviousValidNetCollectedAmount: previousValidNetCollected,
            ValidNetCollectedDeltaPercent: ComputeDeltaPercent(validNetCollected, previousValidNetCollected),
            ValidOutstandingDebtAmount: validOutstandingDebt,
            ValidOverpaymentAmount: validOverpayment,
            CancelledGrossCollectedAmount: cancelledGrossCollected,
            CancelledRefundsAmount: cancelledRefunds,
            CancelledNetRetainedAmount: cancelledNetRetained,
            TotalGrossCollectedAmount: totalGrossCollected,
            TotalRefundsAmount: totalRefunds,
            TotalNetCollectedAmount: totalNetCollected,
            PreviousTotalNetCollectedAmount: previousTotalNetCollected,
            TotalNetCollectedDeltaPercent: ComputeDeltaPercent(totalNetCollected, previousTotalNetCollected),
            ActiveActivitiesCount: activeCount,
            CancelledActivitiesCount: cancelledCount,
            CancellationRatePercent: cancelRate,
            FullyBonifiedBookingsCount: bonifiedCount
        );

        var revenueSeries = BuildContinuousSeries(filter, seriesRows);

        var filteredActivityRows = currentRows
            .Where(r => filter.ActivityType == StatisticsConstants.ActivityAll || r.ActivityType == filter.ActivityType)
            .ToList();

        var shareBaseCollected = filteredActivityRows.Sum(r => Math.Max(0m, r.ValidNetCollectedAmount));
        var shareBaseValue = filteredActivityRows.Sum(r => Math.Max(0m, r.ValidValueAmount));

        var activityBreakdown = filteredActivityRows.Select(r =>
        {
            var share = shareBaseCollected > 0m
                ? Math.Round(Math.Max(0m, r.ValidNetCollectedAmount) / shareBaseCollected * 100m, 1, MidpointRounding.AwayFromZero)
                : (shareBaseValue > 0m
                    ? Math.Round(Math.Max(0m, r.ValidValueAmount) / shareBaseValue * 100m, 1, MidpointRounding.AwayFromZero)
                    : 0m);

            return new StatisticsActivityBreakdownItemDto(
                ActivityType: r.ActivityType,
                Label: MapActivityLabel(r.ActivityType),
                ActiveActivitiesCount: r.ActiveCount,
                CancelledActivitiesCount: r.CancelledCount,
                ValidGrossValueAmount: Round2(r.ValidGrossValueAmount),
                ValidDiscountsAmount: Round2(r.ValidDiscountsAmount),
                ValidValueAmount: Round2(r.ValidValueAmount),
                ValidGrossCollectedAmount: Round2(r.ValidGrossCollectedAmount),
                ValidRefundsAmount: Round2(r.ValidRefundsAmount),
                ValidServiceRefundAmount: Round2(r.ValidServiceRefundAmount),
                ValidOverpaymentRefundAmount: Round2(r.ValidOverpaymentRefundAmount),
                ValidExcessRefundAmount: Round2(r.ValidExcessRefundAmount),
                ValidNetAppliedAmount: Round2(r.ValidNetAppliedAmount),
                ValidNetCollectedAmount: Round2(r.ValidNetCollectedAmount),
                ValidOutstandingDebtAmount: Round2(r.ValidOutstandingDebtAmount),
                ValidOverpaymentAmount: Round2(r.ValidOverpaymentAmount),
                CancelledGrossCollectedAmount: Round2(r.CancelledGrossCollectedAmount),
                CancelledRefundsAmount: Round2(r.CancelledRefundsAmount),
                CancelledNetRetainedAmount: Round2(r.CancelledNetRetainedAmount),
                TotalNetCollectedAmount: Round2(r.ValidNetCollectedAmount + r.CancelledNetRetainedAmount),
                SharePercent: share);
        }).ToList();

        var totalPositiveMethodNet = paymentMethodRows.Sum(m => Math.Max(0m, m.NetCollectedAmount));
        var paymentMethods = paymentMethodRows.Select(m => new StatisticsPaymentMethodItemDto(
            PaymentMethod: m.PaymentMethod,
            Label: MapPaymentMethodLabel(m.PaymentMethod),
            TransactionsCount: m.TransactionsCount,
            GrossCollectedAmount: Round2(m.GrossCollectedAmount),
            RefundsAmount: Round2(m.RefundsAmount),
            NetCollectedAmount: Round2(m.NetCollectedAmount),
            SharePercent: totalPositiveMethodNet > 0m
                ? Math.Round(Math.Max(0m, m.NetCollectedAmount) / totalPositiveMethodNet * 100m, 1, MidpointRounding.AwayFromZero)
                : 0m
        )).ToList();

        return TypedResults.Ok(new StatisticsOverviewResponse(
            FromDate: filter.FromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ToDate: filter.ToDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            PreviousFromDate: filter.PreviousFromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            PreviousToDate: filter.PreviousToDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Granularity: filter.Granularity,
            ActivityType: filter.ActivityType,
            Kpis: kpis,
            RevenueSeries: revenueSeries,
            ActivityBreakdown: activityBreakdown,
            PaymentMethodBreakdown: paymentMethods,
            HasLegacyInfiniteRecurringRules: hasLegacyRules
        ));
    }

    public async Task<Results<Ok<StatisticsCourtsSportsResponse>, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> GetCourtsSportsAsync(
        Guid complexId,
        StatisticsQueryRequest request,
        CancellationToken ct)
    {
        if (complexId == Guid.Empty) return TypedResults.Unauthorized();

        var (filter, error) = ResolveFilter(complexId, request);
        if (error is not null) return TypedResults.BadRequest(error);

        var (courtRows, ruleRows, reconciliationSourceRows) = await _repository.GetCourtPerformanceAsync(filter!, ct);
        var sportRows = await _repository.GetSportPerformanceAsync(filter!, ct);
        var heatmapRows = await _repository.GetDemandHeatmapAsync(filter!, ct);

        var rulesByCourt = ruleRows.GroupBy(r => r.CourtId).ToDictionary(g => g.Key, g => g.ToList());

        var courts = courtRows.Select(c =>
        {
            var occupiedHours = Math.Round(c.OccupiedMinutes / 60m, 2, MidpointRounding.AwayFromZero);
            var availableHours = ComputeApproximateAvailableHours(
                c,
                rulesByCourt.TryGetValue(c.CourtId, out var cRules) ? cRules : [],
                filter!.FromDate,
                filter.ToDate);

            decimal? approxOccupancy = availableHours > 0m
                ? Math.Min(100m, Math.Round(occupiedHours / availableHours * 100m, 1, MidpointRounding.AwayFromZero))
                : null;

            return new StatisticsCourtPerformanceItemDto(
                CourtId: c.CourtId,
                CourtName: c.CourtName,
                SurfaceType: c.SurfaceType,
                IsActive: c.IsActive,
                BookingsCount: c.BookingsCount,
                TournamentMatchesCount: c.TournamentMatchesCount,
                EventsCount: c.EventsCount,
                OccupiedHours: occupiedHours,
                ApproximateAvailableHours: availableHours,
                ApproximateOccupancyPercent: approxOccupancy,
                ValidValueAmount: Round2(c.ValidValueAmount),
                ValidGrossCollectedAmount: Round2(c.ValidGrossCollectedAmount),
                ValidRefundsAmount: Round2(c.ValidRefundsAmount),
                ValidServiceRefundAmount: Round2(c.ValidServiceRefundAmount),
                ValidOverpaymentRefundAmount: Round2(c.ValidOverpaymentRefundAmount),
                ValidExcessRefundAmount: Round2(c.ValidExcessRefundAmount),
                ValidNetAppliedAmount: Round2(c.ValidNetAppliedAmount),
                ValidNetCollectedAmount: Round2(c.ValidNetCollectedAmount),
                ValidOutstandingDebtAmount: Round2(c.ValidOutstandingDebtAmount),
                ValidOverpaymentAmount: Round2(c.ValidOverpaymentAmount),
                CancelledGrossCollectedAmount: Round2(c.CancelledGrossCollectedAmount),
                CancelledRefundsAmount: Round2(c.CancelledRefundsAmount),
                CancelledNetRetainedAmount: Round2(c.CancelledNetRetainedAmount),
                TotalNetCollectedAmount: Round2(c.ValidNetCollectedAmount + c.CancelledNetRetainedAmount));
        }).ToList();

        var reconciliation = BuildReconciliation(courts, reconciliationSourceRows);

        var sportShareBaseCollected = sportRows.Sum(s => Math.Max(0m, s.ValidNetCollectedAmount));
        var sportShareBaseValue = sportRows.Sum(s => Math.Max(0m, s.ValidValueAmount));

        var sports = sportRows.Select(s =>
        {
            var share = sportShareBaseCollected > 0m
                ? Math.Round(Math.Max(0m, s.ValidNetCollectedAmount) / sportShareBaseCollected * 100m, 1, MidpointRounding.AwayFromZero)
                : (sportShareBaseValue > 0m
                    ? Math.Round(Math.Max(0m, s.ValidValueAmount) / sportShareBaseValue * 100m, 1, MidpointRounding.AwayFromZero)
                    : 0m);

            return new StatisticsSportPerformanceItemDto(
                SportId: s.SportId,
                SportName: s.SportName,
                IsEventsBucket: s.IsEventsBucket,
                BookingsCount: s.BookingsCount,
                TournamentsCount: s.TournamentsCount,
                EventsCount: s.EventsCount,
                OccupiedHours: Math.Round(s.OccupiedMinutes / 60m, 2, MidpointRounding.AwayFromZero),
                ValidValueAmount: Round2(s.ValidValueAmount),
                ValidGrossCollectedAmount: Round2(s.ValidGrossCollectedAmount),
                ValidRefundsAmount: Round2(s.ValidRefundsAmount),
                ValidServiceRefundAmount: Round2(s.ValidServiceRefundAmount),
                ValidOverpaymentRefundAmount: Round2(s.ValidOverpaymentRefundAmount),
                ValidExcessRefundAmount: Round2(s.ValidExcessRefundAmount),
                ValidNetAppliedAmount: Round2(s.ValidNetAppliedAmount),
                ValidNetCollectedAmount: Round2(s.ValidNetCollectedAmount),
                ValidOutstandingDebtAmount: Round2(s.ValidOutstandingDebtAmount),
                ValidOverpaymentAmount: Round2(s.ValidOverpaymentAmount),
                CancelledGrossCollectedAmount: Round2(s.CancelledGrossCollectedAmount),
                CancelledRefundsAmount: Round2(s.CancelledRefundsAmount),
                CancelledNetRetainedAmount: Round2(s.CancelledNetRetainedAmount),
                TotalNetCollectedAmount: Round2(s.ValidNetCollectedAmount + s.CancelledNetRetainedAmount),
                SharePercent: share);
        }).ToList();

        var heatmap = heatmapRows.Select(h => new StatisticsHeatmapCellDto(
            DayOfWeek: h.DayOfWeek,
            Hour: h.Hour,
            ActivitiesCount: h.ActivitiesCount,
            OccupiedMinutes: Math.Round(h.OccupiedMinutes, 0, MidpointRounding.AwayFromZero)
        )).ToList();

        return TypedResults.Ok(new StatisticsCourtsSportsResponse(
            FromDate: filter!.FromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ToDate: filter.ToDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            OccupancyApproximationDisclosure: OccupancyDisclosure,
            Courts: courts,
            CourtReconciliation: reconciliation,
            Sports: sports,
            DemandHeatmap: heatmap
        ));
    }

    public async Task<Results<Ok<StatisticsTournamentsEventsResponse>, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> GetTournamentsEventsAsync(
        Guid complexId,
        StatisticsQueryRequest request,
        CancellationToken ct)
    {
        if (complexId == Guid.Empty) return TypedResults.Unauthorized();

        var (filter, error) = ResolveFilter(complexId, request);
        if (error is not null) return TypedResults.BadRequest(error);

        var tourRows = await _repository.GetTournamentBreakdownAsync(filter!, ct);
        var eventRows = await _repository.GetEventBreakdownAsync(filter!, ct);

        var tournaments = tourRows.Select(t =>
        {
            var regValue = Round2(t.RegistrationValidValueAmount);
            var matchValue = Round2(t.MatchFeesValidValueAmount);
            var validValue = Round2(regValue + matchValue);
            var validNetCollected = Round2(t.ValidNetCollectedAmount);
            var cancelledNetRetained = Round2(t.CancelledNetRetainedAmount);

            return new StatisticsTournamentRowDto(
                TournamentId: t.TournamentId,
                Name: t.Name,
                SportId: t.SportId,
                SportName: t.SportName,
                Status: t.Status,
                StartDate: t.StartDate,
                IsCancelled: t.Status == "cancelled",
                ActiveTeamsCount: t.ActiveTeamsCount,
                RegistrationValidValueAmount: regValue,
                MatchFeesValidValueAmount: matchValue,
                ValidValueAmount: validValue,
                ValidGrossCollectedAmount: Round2(t.ValidGrossCollectedAmount),
                ValidRefundsAmount: Round2(t.ValidRefundsAmount),
                ValidServiceRefundAmount: Round2(t.ValidServiceRefundAmount),
                ValidOverpaymentRefundAmount: Round2(t.ValidOverpaymentRefundAmount),
                ValidExcessRefundAmount: Round2(t.ValidExcessRefundAmount),
                ValidNetAppliedAmount: Round2(t.ValidNetAppliedAmount),
                ValidNetCollectedAmount: validNetCollected,
                ValidOutstandingDebtAmount: Round2(t.ValidOutstandingDebtAmount),
                ValidOverpaymentAmount: Round2(t.ValidOverpaymentAmount),
                CancelledGrossCollectedAmount: Round2(t.CancelledGrossCollectedAmount),
                CancelledRefundsAmount: Round2(t.CancelledRefundsAmount),
                CancelledNetRetainedAmount: cancelledNetRetained,
                TotalNetCollectedAmount: Round2(validNetCollected + cancelledNetRetained));
        }).ToList();

        var tourRegValue = Round2(tournaments.Sum(t => t.RegistrationValidValueAmount));
        var tourMatchValue = Round2(tournaments.Sum(t => t.MatchFeesValidValueAmount));
        var tourValidGross = Round2(tournaments.Sum(t => t.ValidGrossCollectedAmount));
        var tourValidRefunds = Round2(tournaments.Sum(t => t.ValidRefundsAmount));
        var tourValidNetCollected = Round2(tournaments.Sum(t => t.ValidNetCollectedAmount));
        var tourCancelledGross = Round2(tournaments.Sum(t => t.CancelledGrossCollectedAmount));
        var tourCancelledRefunds = Round2(tournaments.Sum(t => t.CancelledRefundsAmount));
        var tourCancelledRetained = Round2(tournaments.Sum(t => t.CancelledNetRetainedAmount));

        var tournamentsSummary = new StatisticsTournamentsSummaryDto(
            ValidTournamentsCount: tournaments.Count(t => !t.IsCancelled),
            ActiveTournamentsCount: tournaments.Count(t => t.Status is "draft" or "in_progress"),
            CompletedTournamentsCount: tournaments.Count(t => t.Status == "completed"),
            CancelledTournamentsCount: tournaments.Count(t => t.IsCancelled),
            ActiveTeamsCount: tournaments.Where(t => !t.IsCancelled).Sum(t => t.ActiveTeamsCount),
            RegistrationValidValueAmount: tourRegValue,
            MatchFeesValidValueAmount: tourMatchValue,
            ValidValueAmount: Round2(tourRegValue + tourMatchValue),
            RegistrationValidNetCollectedAmount: Round2(tourRows.Sum(t => t.RegistrationValidNetCollectedAmount)),
            MatchFeesValidNetCollectedAmount: Round2(tourRows.Sum(t => t.MatchFeesValidNetCollectedAmount)),
            ValidGrossCollectedAmount: tourValidGross,
            ValidRefundsAmount: tourValidRefunds,
            ValidServiceRefundAmount: Round2(tournaments.Sum(t => t.ValidServiceRefundAmount)),
            ValidOverpaymentRefundAmount: Round2(tournaments.Sum(t => t.ValidOverpaymentRefundAmount)),
            ValidExcessRefundAmount: Round2(tournaments.Sum(t => t.ValidExcessRefundAmount)),
            ValidNetAppliedAmount: Round2(tournaments.Sum(t => t.ValidNetAppliedAmount)),
            ValidNetCollectedAmount: tourValidNetCollected,
            ValidOutstandingDebtAmount: Round2(tournaments.Sum(t => t.ValidOutstandingDebtAmount)),
            ValidOverpaymentAmount: Round2(tournaments.Sum(t => t.ValidOverpaymentAmount)),
            CancelledGrossCollectedAmount: tourCancelledGross,
            CancelledRefundsAmount: tourCancelledRefunds,
            CancelledNetRetainedAmount: tourCancelledRetained,
            TotalGrossCollectedAmount: Round2(tourValidGross + tourCancelledGross),
            TotalRefundsAmount: Round2(tourValidRefunds + tourCancelledRefunds),
            TotalNetCollectedAmount: Round2(tourValidNetCollected + tourCancelledRetained)
        );

        var events = eventRows.Select(BuildEventRowDto).ToList();
        var validEvents = events.Where(e => e.Status != "cancelled").ToList();
        var cancelledEvents = events.Where(e => e.Status == "cancelled").ToList();

        var evValidGrossCollected = Round2(validEvents.Sum(e => e.GrossCollectedAmount));
        var evValidRefunds = Round2(validEvents.Sum(e => e.RefundsAmount));
        var evValidNetCollected = Round2(validEvents.Sum(e => e.NetCollectedAmount));
        var evCancelledGross = Round2(cancelledEvents.Sum(e => e.GrossCollectedAmount));
        var evCancelledRefunds = Round2(cancelledEvents.Sum(e => e.RefundsAmount));
        var evCancelledRetained = Round2(cancelledEvents.Sum(e => e.RetainedAmount));

        var eventsSummary = new StatisticsEventsSummaryDto(
            ValidEventsCount: validEvents.Count,
            ConfirmedEventsCount: events.Count(e => e.Status == "confirmed"),
            CompletedEventsCount: events.Count(e => e.Status == "completed"),
            CancelledEventsCount: cancelledEvents.Count,
            ValidGrossValueAmount: Round2(eventRows.Where(e => e.Status != "cancelled").Sum(e => e.OriginalGrossValueAmount)),
            ValidDiscountsAmount: Round2(eventRows.Where(e => e.Status != "cancelled").Sum(e => e.OriginalDiscountAmount)),
            ValidValueAmount: Round2(validEvents.Sum(e => e.ValidValueAmount)),
            ValidGrossCollectedAmount: evValidGrossCollected,
            ValidRefundsAmount: evValidRefunds,
            ValidServiceRefundAmount: Round2(validEvents.Sum(e => e.ServiceRefundAmount)),
            ValidOverpaymentRefundAmount: Round2(validEvents.Sum(e => e.OverpaymentRefundAmount)),
            ValidExcessRefundAmount: Round2(validEvents.Sum(e => e.ExcessRefundAmount)),
            ValidNetAppliedAmount: Round2(validEvents.Sum(e => e.NetAppliedAmount)),
            ValidNetCollectedAmount: evValidNetCollected,
            ValidOutstandingDebtAmount: Round2(validEvents.Sum(e => e.OutstandingDebtAmount)),
            ValidOverpaymentAmount: Round2(validEvents.Sum(e => e.OverpaymentAmount)),
            CancelledGrossCollectedAmount: evCancelledGross,
            CancelledRefundsAmount: evCancelledRefunds,
            CancelledNetRetainedAmount: evCancelledRetained,
            TotalGrossCollectedAmount: Round2(evValidGrossCollected + evCancelledGross),
            TotalRefundsAmount: Round2(evValidRefunds + evCancelledRefunds),
            TotalNetCollectedAmount: Round2(evValidNetCollected + evCancelledRetained)
        );

        var eventsByType = validEvents
            .GroupBy(e => e.EventType)
            .Select(g => new StatisticsEventTypeBreakdownItemDto(
                EventType: g.Key,
                Label: MapEventTypeLabel(g.Key),
                EventsCount: g.Count(),
                ValidValueAmount: Round2(g.Sum(x => x.ValidValueAmount)),
                ValidNetCollectedAmount: Round2(g.Sum(x => x.NetCollectedAmount)),
                ValidOutstandingDebtAmount: Round2(g.Sum(x => x.OutstandingDebtAmount))))
            .OrderByDescending(x => x.ValidNetCollectedAmount)
            .ThenByDescending(x => x.ValidValueAmount)
            .ToList();

        return TypedResults.Ok(new StatisticsTournamentsEventsResponse(
            FromDate: filter!.FromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ToDate: filter.ToDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TournamentsSummary: tournamentsSummary,
            Tournaments: tournaments,
            EventsSummary: eventsSummary,
            EventsByType: eventsByType,
            Events: events
        ));
    }

    public async Task<Results<Ok<StatisticsCustomersCouponsResponse>, BadRequest<ProblemDetails>, UnauthorizedHttpResult>> GetCustomersCouponsAsync(
        Guid complexId,
        StatisticsQueryRequest request,
        CancellationToken ct)
    {
        if (complexId == Guid.Empty) return TypedResults.Unauthorized();

        var (filter, error) = ResolveFilter(complexId, request);
        if (error is not null) return TypedResults.BadRequest(error);

        var (newCustomersCount, customerRows) = await _repository.GetCustomerMetricsAsync(filter!, ct);
        var (couponsSummaryRow, topCouponRows) = await _repository.GetCouponMetricsAsync(filter!, ct);

        var activeCustomers = customerRows.Where(c => c.BookingsCount + c.EventsCount > 0).ToList();
        var repeatCount = activeCustomers.Count(c => c.BookingsCount + c.EventsCount > 1);
        var singleVisitCount = activeCustomers.Count - repeatCount;
        var repeatRate = activeCustomers.Count > 0
            ? Math.Round((decimal)repeatCount / activeCustomers.Count * 100m, 1, MidpointRounding.AwayFromZero)
            : 0m;

        var customersSummary = new StatisticsCustomersSummaryDto(
            ActiveCustomersInPeriodCount: activeCustomers.Count,
            RepeatCustomersCount: repeatCount,
            SingleVisitCustomersCount: singleVisitCount,
            NewCustomersInPeriodCount: newCustomersCount,
            RepeatRatePercent: repeatRate,
            ExcludesTournamentsDisclosure: CustomersExcludesTournamentsDisclosure
        );

        var topCustomers = activeCustomers
            .Take(10)
            .Select(c => new StatisticsTopCustomerItemDto(
                CustomerId: c.CustomerId,
                CustomerName: c.CustomerName,
                CustomerType: c.CustomerType,
                BookingsCount: c.BookingsCount,
                EventsCount: c.EventsCount,
                TotalActivities: c.BookingsCount + c.EventsCount,
                ValidValueAmount: Round2(c.ValidValueAmount),
                ValidNetAppliedAmount: Round2(c.ValidNetAppliedAmount),
                ValidNetCollectedAmount: Round2(c.ValidNetCollectedAmount),
                ValidOutstandingDebtAmount: Round2(c.ValidOutstandingDebtAmount),
                ValidServiceRefundAmount: Round2(c.ValidServiceRefundAmount),
                ValidOverpaymentAmount: Round2(c.ValidOverpaymentAmount),
                ValidExcessRefundAmount: Round2(c.ValidExcessRefundAmount),
                CancelledNetRetainedAmount: Round2(c.CancelledNetRetainedAmount),
                TotalNetCollectedAmount: Round2(c.ValidNetCollectedAmount + c.CancelledNetRetainedAmount),
                LastActivityAt: c.LastActivityAt))
            .ToList();

        var totalCouponDiscount = Round2(couponsSummaryRow.TotalCouponDiscountAmount);
        var totalQuickDiscount = Round2(couponsSummaryRow.TotalQuickDiscountAmount);
        var totalEventDiscount = Round2(couponsSummaryRow.TotalEventDiscountAmount);

        var couponsSummary = new StatisticsCouponsSummaryDto(
            ActiveRedemptionsCount: couponsSummaryRow.ActiveRedemptionsCount,
            ReleasedRedemptionsCount: couponsSummaryRow.ReleasedRedemptionsCount,
            FullyBonifiedBookingsCount: couponsSummaryRow.FullyBonifiedBookingsCount,
            TotalCouponDiscountAmount: totalCouponDiscount,
            TotalQuickDiscountAmount: totalQuickDiscount,
            TotalEventDiscountAmount: totalEventDiscount,
            TotalAllDiscountsAmount: Round2(totalCouponDiscount + totalQuickDiscount + totalEventDiscount)
        );

        var topCoupons = topCouponRows.Select(c => new StatisticsTopCouponItemDto(
            CouponId: c.CouponId,
            Code: c.Code,
            Name: c.Name,
            DiscountType: c.DiscountType,
            DiscountValue: Round2(c.DiscountValue),
            EffectiveStatus: c.EffectiveStatus,
            RedemptionsCount: c.RedemptionsCount,
            FullyBonifiedCount: c.FullyBonifiedCount,
            TotalDiscountAmount: Round2(c.TotalDiscountAmount),
            NetFinalPriceGenerated: Round2(c.NetFinalPriceGenerated))).ToList();

        return TypedResults.Ok(new StatisticsCustomersCouponsResponse(
            FromDate: filter!.FromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ToDate: filter.ToDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            CustomersSummary: customersSummary,
            TopCustomers: topCustomers,
            CouponsSummary: couponsSummary,
            TopCoupons: topCoupons
        ));
    }

    private static StatisticsEventRowDto BuildEventRowDto(StatisticsEventAggRow e)
    {
        var originalFinal = Round2(e.OriginalFinalPrice);
        var g = Round2(e.GrossCollectedAmount);
        var r = Round2(e.RefundsAmount);
        var n = Round2(e.NetCollectedAmount);

        if (e.Status == "cancelled")
        {
            return new StatisticsEventRowDto(
                EventId: e.EventId,
                Title: e.Title,
                EventType: e.EventType,
                Status: e.Status,
                CustomerName: e.CustomerName,
                StartTimeUtc: e.StartTimeUtc,
                EndTimeUtc: e.EndTimeUtc,
                CourtsCount: e.CourtsCount,
                OriginalFinalPrice: originalFinal,
                ValidValueAmount: 0m,
                GrossCollectedAmount: g,
                RefundsAmount: r,
                ServiceRefundAmount: 0m,
                OverpaymentRefundAmount: 0m,
                ExcessRefundAmount: 0m,
                NetAppliedAmount: 0m,
                NetCollectedAmount: n,
                OutstandingDebtAmount: 0m,
                OverpaymentAmount: 0m,
                RetainedAmount: n);
        }

        var v = originalFinal;
        var netApplied = Round2(Math.Max(0m, Math.Min(v, n)));
        var outstandingDebt = Round2(Math.Max(0m, v - g));
        var serviceRefund = Round2(Math.Min(v, g) - netApplied);
        var overpaymentRefund = Round2(Math.Min(r, Math.Max(0m, g - v)));
        var excessRefund = Round2(Math.Max(0m, -n));
        var overpayment = Round2(Math.Max(0m, n - v));

        return new StatisticsEventRowDto(
            EventId: e.EventId,
            Title: e.Title,
            EventType: e.EventType,
            Status: e.Status,
            CustomerName: e.CustomerName,
            StartTimeUtc: e.StartTimeUtc,
            EndTimeUtc: e.EndTimeUtc,
            CourtsCount: e.CourtsCount,
            OriginalFinalPrice: originalFinal,
            ValidValueAmount: v,
            GrossCollectedAmount: g,
            RefundsAmount: r,
            ServiceRefundAmount: serviceRefund,
            OverpaymentRefundAmount: overpaymentRefund,
            ExcessRefundAmount: excessRefund,
            NetAppliedAmount: netApplied,
            NetCollectedAmount: n,
            OutstandingDebtAmount: outstandingDebt,
            OverpaymentAmount: overpayment,
            RetainedAmount: 0m);
    }

    private static StatisticsCourtReconciliationDto BuildReconciliation(
        IReadOnlyList<StatisticsCourtPerformanceItemDto> courts,
        IReadOnlyList<StatisticsReconciliationSourceRow> rawSources)
    {
        var byKey = rawSources.ToDictionary(s => s.SourceKey, StringComparer.Ordinal);
        StatisticsReconciliationSourceRow Get(string key) =>
            byKey.TryGetValue(key, out var row) ? row : new StatisticsReconciliationSourceRow { SourceKey = key };

        var bookings = Get("bookings");
        var matchesAssigned = Get("tournament_matches_assigned");
        var matchesUnassigned = Get("tournament_matches_unassigned");
        var tourRegs = Get("tournament_registrations");
        var eventsSingle = Get("events_single_court");
        var eventsMulti = Get("events_multi_court");

        var matchesCombined = CombineSources("tournament_matches", matchesAssigned, matchesUnassigned);
        var eventsCombined = CombineSources("events", eventsSingle, eventsMulti);

        string? matchesNote = matchesUnassigned.ValidValueAmount > 0m || matchesUnassigned.ValidNetCollectedAmount != 0m || matchesUnassigned.CancelledNetRetainedAmount != 0m
            ? "Incluye partidos con cancha asignada y partidos sin cancha vinculada."
            : "Partidos de torneos asignados a canchas del complejo.";

        string? eventsNote = eventsMulti.ValidValueAmount > 0m || eventsMulti.ValidNetCollectedAmount != 0m || eventsMulti.CancelledNetRetainedAmount != 0m
            ? "Incluye eventos de una cancha y eventos multicancha (contabilizados una sola vez)."
            : "Eventos privados realizados en una cancha.";

        var sources = new List<StatisticsComplexReconciliationRowDto>
        {
            ToReconciliationRow("bookings", "Turnos regulares", "Asignados directamente a cada cancha.", bookings),
            ToReconciliationRow("tournament_matches", "Partidos de torneos", matchesNote, matchesCombined),
            ToReconciliationRow("tournament_registrations", "Inscripciones de torneos", "Aranceles a nivel torneo (sin cancha fija).", tourRegs),
            ToReconciliationRow("events", "Eventos", eventsNote, eventsCombined)
        };

        var totalRow = CombineSources("total", bookings, matchesCombined, tourRegs, eventsCombined);

        return new StatisticsCourtReconciliationDto(
            Sources: sources,
            DirectCourtsValidValueAmount: Round2(courts.Sum(c => c.ValidValueAmount)),
            DirectCourtsValidNetCollectedAmount: Round2(courts.Sum(c => c.ValidNetCollectedAmount)),
            DirectCourtsValidOutstandingDebtAmount: Round2(courts.Sum(c => c.ValidOutstandingDebtAmount)),
            DirectCourtsCancelledNetRetainedAmount: Round2(courts.Sum(c => c.CancelledNetRetainedAmount)),
            DirectCourtsTotalNetCollectedAmount: Round2(courts.Sum(c => c.TotalNetCollectedAmount)),
            MultiCourtEventsValidValueAmount: Round2(eventsMulti.ValidValueAmount),
            MultiCourtEventsValidNetCollectedAmount: Round2(eventsMulti.ValidNetCollectedAmount),
            MultiCourtEventsCancelledNetRetainedAmount: Round2(eventsMulti.CancelledNetRetainedAmount),
            UnassignedMatchesValidValueAmount: Round2(matchesUnassigned.ValidValueAmount),
            UnassignedMatchesValidNetCollectedAmount: Round2(matchesUnassigned.ValidNetCollectedAmount),
            UnassignedMatchesCancelledNetRetainedAmount: Round2(matchesUnassigned.CancelledNetRetainedAmount),
            TournamentRegistrationsValidValueAmount: Round2(tourRegs.ValidValueAmount),
            TournamentRegistrationsValidNetCollectedAmount: Round2(tourRegs.ValidNetCollectedAmount),
            TournamentRegistrationsCancelledNetRetainedAmount: Round2(tourRegs.CancelledNetRetainedAmount),
            TotalComplexValidValueAmount: Round2(totalRow.ValidValueAmount),
            TotalComplexValidGrossCollectedAmount: Round2(totalRow.ValidGrossCollectedAmount),
            TotalComplexValidRefundsAmount: Round2(totalRow.ValidRefundsAmount),
            TotalComplexValidServiceRefundAmount: Round2(totalRow.ValidServiceRefundAmount),
            TotalComplexValidOverpaymentRefundAmount: Round2(totalRow.ValidOverpaymentRefundAmount),
            TotalComplexValidExcessRefundAmount: Round2(totalRow.ValidExcessRefundAmount),
            TotalComplexValidNetAppliedAmount: Round2(totalRow.ValidNetAppliedAmount),
            TotalComplexValidNetCollectedAmount: Round2(totalRow.ValidNetCollectedAmount),
            TotalComplexValidOutstandingDebtAmount: Round2(totalRow.ValidOutstandingDebtAmount),
            TotalComplexValidOverpaymentAmount: Round2(totalRow.ValidOverpaymentAmount),
            TotalComplexCancelledGrossCollectedAmount: Round2(totalRow.CancelledGrossCollectedAmount),
            TotalComplexCancelledRefundsAmount: Round2(totalRow.CancelledRefundsAmount),
            TotalComplexCancelledNetRetainedAmount: Round2(totalRow.CancelledNetRetainedAmount),
            TotalComplexTotalNetCollectedAmount: Round2(totalRow.ValidNetCollectedAmount + totalRow.CancelledNetRetainedAmount),
            Explanation: ReconciliationExplanation
        );
    }

    private static StatisticsReconciliationSourceRow CombineSources(string key, params StatisticsReconciliationSourceRow[] items) => new()
    {
        SourceKey = key,
        ValidValueAmount = items.Sum(x => x.ValidValueAmount),
        ValidGrossCollectedAmount = items.Sum(x => x.ValidGrossCollectedAmount),
        ValidRefundsAmount = items.Sum(x => x.ValidRefundsAmount),
        ValidServiceRefundAmount = items.Sum(x => x.ValidServiceRefundAmount),
        ValidOverpaymentRefundAmount = items.Sum(x => x.ValidOverpaymentRefundAmount),
        ValidExcessRefundAmount = items.Sum(x => x.ValidExcessRefundAmount),
        ValidNetAppliedAmount = items.Sum(x => x.ValidNetAppliedAmount),
        ValidNetCollectedAmount = items.Sum(x => x.ValidNetCollectedAmount),
        ValidOutstandingDebtAmount = items.Sum(x => x.ValidOutstandingDebtAmount),
        ValidOverpaymentAmount = items.Sum(x => x.ValidOverpaymentAmount),
        CancelledGrossCollectedAmount = items.Sum(x => x.CancelledGrossCollectedAmount),
        CancelledRefundsAmount = items.Sum(x => x.CancelledRefundsAmount),
        CancelledNetRetainedAmount = items.Sum(x => x.CancelledNetRetainedAmount)
    };

    private static StatisticsComplexReconciliationRowDto ToReconciliationRow(
        string key,
        string label,
        string? note,
        StatisticsReconciliationSourceRow row) => new(
            SourceKey: key,
            Label: label,
            DetailNote: note,
            ValidValueAmount: Round2(row.ValidValueAmount),
            ValidGrossCollectedAmount: Round2(row.ValidGrossCollectedAmount),
            ValidRefundsAmount: Round2(row.ValidRefundsAmount),
            ValidServiceRefundAmount: Round2(row.ValidServiceRefundAmount),
            ValidOverpaymentRefundAmount: Round2(row.ValidOverpaymentRefundAmount),
            ValidExcessRefundAmount: Round2(row.ValidExcessRefundAmount),
            ValidNetAppliedAmount: Round2(row.ValidNetAppliedAmount),
            ValidNetCollectedAmount: Round2(row.ValidNetCollectedAmount),
            ValidOutstandingDebtAmount: Round2(row.ValidOutstandingDebtAmount),
            ValidOverpaymentAmount: Round2(row.ValidOverpaymentAmount),
            CancelledGrossCollectedAmount: Round2(row.CancelledGrossCollectedAmount),
            CancelledRefundsAmount: Round2(row.CancelledRefundsAmount),
            CancelledNetRetainedAmount: Round2(row.CancelledNetRetainedAmount),
            TotalNetCollectedAmount: Round2(row.ValidNetCollectedAmount + row.CancelledNetRetainedAmount));

    private (StatisticsResolvedFilter? Filter, ProblemDetails? Error) ResolveFilter(Guid complexId, StatisticsQueryRequest request)
    {
        var validation = _validator.Validate(request);
        if (!validation.IsValid)
        {
            return (null, new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Parámetros de estadísticas inválidos",
                Detail = string.Join(" ", validation.Errors.Select(e => e.ErrorMessage).Distinct())
            });
        }

        var todayLocal = DateOnly.FromDateTime(ComplexTimeHelper.ToComplexLocal(DateTimeOffset.UtcNow).DateTime);
        var fromDate = request.FromDate ?? new DateOnly(todayLocal.Year, todayLocal.Month, 1);
        var toDate = request.ToDate ?? todayLocal;

        if (fromDate > toDate)
        {
            return (null, new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Rango de fechas inválido",
                Detail = "La fecha inicial no puede ser posterior a la fecha final."
            });
        }

        var spanDays = toDate.DayNumber - fromDate.DayNumber + 1;
        if (spanDays > StatisticsConstants.MaxDateRangeDays + 1)
        {
            return (null, new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Rango de fechas demasiado amplio",
                Detail = $"El rango máximo consultable es de {StatisticsConstants.MaxDateRangeDays} días (24 meses)."
            });
        }

        var activityType = string.IsNullOrWhiteSpace(request.ActivityType)
            ? StatisticsConstants.ActivityAll
            : request.ActivityType.Trim().ToLowerInvariant();

        var granularity = spanDays <= 45
            ? StatisticsConstants.GranularityDay
            : spanDays <= 180
                ? StatisticsConstants.GranularityWeek
                : StatisticsConstants.GranularityMonth;

        var (startUtc, _) = ComplexTimeHelper.GetComplexDayBoundsUtc(fromDate);
        var (_, endUtcExclusive) = ComplexTimeHelper.GetComplexDayBoundsUtc(toDate);

        var prevToDate = fromDate.AddDays(-1);
        var prevFromDate = prevToDate.AddDays(-(spanDays - 1));
        var (prevStartUtc, _) = ComplexTimeHelper.GetComplexDayBoundsUtc(prevFromDate);
        var (_, prevEndUtcExclusive) = ComplexTimeHelper.GetComplexDayBoundsUtc(prevToDate);

        return (new StatisticsResolvedFilter(
            ComplexId: complexId,
            FromDate: fromDate,
            ToDate: toDate,
            StartUtc: startUtc,
            EndUtcExclusive: endUtcExclusive,
            PreviousFromDate: prevFromDate,
            PreviousToDate: prevToDate,
            PreviousStartUtc: prevStartUtc,
            PreviousEndUtcExclusive: prevEndUtcExclusive,
            Granularity: granularity,
            CourtId: request.CourtId,
            SportId: request.SportId,
            ActivityType: activityType
        ), null);
    }

    private static IReadOnlyList<StatisticsRevenueSeriesPointDto> BuildContinuousSeries(
        StatisticsResolvedFilter filter,
        IReadOnlyList<StatisticsSeriesBucketRow> rawBuckets)
    {
        var map = rawBuckets.ToDictionary(b => b.BucketKey, StringComparer.Ordinal);
        var points = new List<StatisticsRevenueSeriesPointDto>();

        if (filter.Granularity == StatisticsConstants.GranularityDay)
        {
            for (var d = filter.FromDate; d <= filter.ToDate; d = d.AddDays(1))
            {
                var key = d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var label = d.ToString("dd/MM", ArCulture);
                points.Add(BuildPoint(key, label, map));
            }
        }
        else if (filter.Granularity == StatisticsConstants.GranularityWeek)
        {
            var offsetToMonday = ((int)filter.FromDate.DayOfWeek + 6) % 7;
            var cursor = filter.FromDate.AddDays(-offsetToMonday);
            while (cursor <= filter.ToDate)
            {
                var key = cursor.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var label = $"Sem {cursor.ToString("dd/MM", ArCulture)}";
                points.Add(BuildPoint(key, label, map));
                cursor = cursor.AddDays(7);
            }
        }
        else
        {
            var cursor = new DateOnly(filter.FromDate.Year, filter.FromDate.Month, 1);
            var endMonth = new DateOnly(filter.ToDate.Year, filter.ToDate.Month, 1);
            while (cursor <= endMonth)
            {
                var key = cursor.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var label = cursor.ToString("MMM yy", ArCulture);
                points.Add(BuildPoint(key, label, map));
                cursor = cursor.AddMonths(1);
            }
        }

        return points;
    }

    private static StatisticsRevenueSeriesPointDto BuildPoint(
        string key,
        string label,
        Dictionary<string, StatisticsSeriesBucketRow> map)
    {
        if (map.TryGetValue(key, out var row))
        {
            var bv = Round2(row.BookingsValueAmount);
            var ev = Round2(row.EventsValueAmount);
            var tv = Round2(row.TournamentsValueAmount);
            var bc = Round2(row.BookingsCollectedAmount);
            var ec = Round2(row.EventsCollectedAmount);
            var tc = Round2(row.TournamentsCollectedAmount);
            return new StatisticsRevenueSeriesPointDto(
                key,
                label,
                bv,
                ev,
                tv,
                Round2(bv + ev + tv),
                bc,
                ec,
                tc,
                Round2(bc + ec + tc));
        }

        return new StatisticsRevenueSeriesPointDto(key, label, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m);
    }

    private static decimal ComputeApproximateAvailableHours(
        StatisticsCourtAggRow court,
        IReadOnlyList<StatisticsCourtRuleRow> rules,
        DateOnly fromDate,
        DateOnly toDate)
    {
        if (rules.Count == 0) return 0m;

        var createdLocal = DateOnly.FromDateTime(ComplexTimeHelper.ToComplexLocal(court.CreatedAt).DateTime);
        var effectiveStart = createdLocal > fromDate ? createdLocal : fromDate;
        var effectiveEnd = toDate;

        if (court.DeletedAt.HasValue)
        {
            var deletedLocal = DateOnly.FromDateTime(ComplexTimeHelper.ToComplexLocal(court.DeletedAt.Value).DateTime);
            if (deletedLocal < effectiveEnd)
            {
                effectiveEnd = deletedLocal;
            }
        }

        if (effectiveStart > effectiveEnd) return 0m;

        var dailyHours = new decimal[7];
        for (var dow = 0; dow < 7; dow++)
        {
            var intervals = rules
                .Where(r => r.DayOfWeek == dow)
                .Select(r => (Start: r.StartTime.ToTimeSpan(), End: ComplexTimeHelper.NormalizeEndTimeSpan(r.EndTime)))
                .Where(x => x.End > x.Start)
                .OrderBy(x => x.Start)
                .ThenBy(x => x.End)
                .ToList();

            if (intervals.Count == 0) continue;

            var merged = new List<(TimeSpan Start, TimeSpan End)> { intervals[0] };
            for (var i = 1; i < intervals.Count; i++)
            {
                var last = merged[^1];
                if (intervals[i].Start <= last.End)
                {
                    if (intervals[i].End > last.End)
                    {
                        merged[^1] = (last.Start, intervals[i].End);
                    }
                }
                else
                {
                    merged.Add(intervals[i]);
                }
            }

            dailyHours[dow] = (decimal)merged.Sum(m => (m.End - m.Start).TotalHours);
        }

        var totalHours = 0m;
        for (var d = effectiveStart; d <= effectiveEnd; d = d.AddDays(1))
        {
            totalHours += dailyHours[(int)d.DayOfWeek];
        }

        return Math.Round(totalHours, 2, MidpointRounding.AwayFromZero);
    }

    private static decimal? ComputeDeltaPercent(decimal current, decimal previous)
    {
        if (previous == 0m)
        {
            return current == 0m ? 0m : null;
        }

        return Math.Round((current - previous) / Math.Abs(previous) * 100m, 1, MidpointRounding.AwayFromZero);
    }

    private static decimal Round2(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string MapActivityLabel(string activityType) => activityType switch
    {
        StatisticsConstants.ActivityBookings => "Turnos regulares",
        StatisticsConstants.ActivityEvents => "Eventos",
        StatisticsConstants.ActivityTournaments => "Torneos",
        _ => activityType
    };

    private static string MapPaymentMethodLabel(string method) => method switch
    {
        "cash" => "Efectivo",
        "transfer" => "Transferencia",
        "card" => "Tarjeta",
        "mercadopago" => "Mercado Pago",
        _ => "Otros"
    };

    private static string MapEventTypeLabel(string eventType) => eventType switch
    {
        "birthday" => "Cumpleaños",
        "corporate" => "Corporativo",
        "private_sports" => "Deportivo privado",
        "full_day_rental" => "Alquiler jornada completa",
        _ => "Otro"
    };
}
