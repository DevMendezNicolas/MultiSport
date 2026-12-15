export type StatisticsActivityType = 'all' | 'bookings' | 'events' | 'tournaments'

export type StatisticsTabKey =
  | 'overview'
  | 'courts-sports'
  | 'tournaments-events'
  | 'customers-coupons'

export type StatisticsPresetKey = 'today' | 'week' | 'month' | 'quarter' | 'year' | 'custom'

export interface StatisticsQueryParams {
  fromDate: string
  toDate: string
  courtId?: string
  sportId?: string
  activityType: StatisticsActivityType
}

// 1. OVERVIEW
export interface StatisticsOverviewKpis {
  validGrossValueAmount: number
  validDiscountsAmount: number
  validValueAmount: number
  previousValidValueAmount: number
  validValueDeltaPercent: number | null
  validGrossCollectedAmount: number
  validRefundsAmount: number
  validServiceRefundAmount: number
  validOverpaymentRefundAmount: number
  validExcessRefundAmount: number
  validNetAppliedAmount: number
  validNetCollectedAmount: number
  previousValidNetCollectedAmount: number
  validNetCollectedDeltaPercent: number | null
  validOutstandingDebtAmount: number
  validOverpaymentAmount: number
  cancelledGrossCollectedAmount: number
  cancelledRefundsAmount: number
  cancelledNetRetainedAmount: number
  totalGrossCollectedAmount: number
  totalRefundsAmount: number
  totalNetCollectedAmount: number
  previousTotalNetCollectedAmount: number
  totalNetCollectedDeltaPercent: number | null
  activeActivitiesCount: number
  cancelledActivitiesCount: number
  cancellationRatePercent: number
  fullyBonifiedBookingsCount: number
}

export interface StatisticsRevenueSeriesPoint {
  bucketKey: string
  label: string
  bookingsValueAmount: number
  eventsValueAmount: number
  tournamentsValueAmount: number
  totalValueAmount: number
  bookingsCollectedAmount: number
  eventsCollectedAmount: number
  tournamentsCollectedAmount: number
  totalCollectedAmount: number
}

export interface StatisticsActivityBreakdownItem {
  activityType: string
  label: string
  activeActivitiesCount: number
  cancelledActivitiesCount: number
  validGrossValueAmount: number
  validDiscountsAmount: number
  validValueAmount: number
  validGrossCollectedAmount: number
  validRefundsAmount: number
  validServiceRefundAmount: number
  validOverpaymentRefundAmount: number
  validExcessRefundAmount: number
  validNetAppliedAmount: number
  validNetCollectedAmount: number
  validOutstandingDebtAmount: number
  validOverpaymentAmount: number
  cancelledGrossCollectedAmount: number
  cancelledRefundsAmount: number
  cancelledNetRetainedAmount: number
  totalNetCollectedAmount: number
  sharePercent: number
}

export interface StatisticsPaymentMethodItem {
  paymentMethod: string
  label: string
  transactionsCount: number
  grossCollectedAmount: number
  refundsAmount: number
  netCollectedAmount: number
  sharePercent: number
}

export interface StatisticsOverviewResponse {
  fromDate: string
  toDate: string
  previousFromDate: string
  previousToDate: string
  granularity: 'day' | 'week' | 'month'
  activityType: StatisticsActivityType
  kpis: StatisticsOverviewKpis
  revenueSeries: StatisticsRevenueSeriesPoint[]
  activityBreakdown: StatisticsActivityBreakdownItem[]
  paymentMethodBreakdown: StatisticsPaymentMethodItem[]
  hasLegacyInfiniteRecurringRules: boolean
}

// 2. COURTS & SPORTS
export interface StatisticsCourtPerformanceItem {
  courtId: string
  courtName: string
  surfaceType: string
  isActive: boolean
  bookingsCount: number
  tournamentMatchesCount: number
  eventsCount: number
  occupiedHours: number
  approximateAvailableHours: number
  approximateOccupancyPercent: number | null
  validValueAmount: number
  validGrossCollectedAmount: number
  validRefundsAmount: number
  validServiceRefundAmount: number
  validOverpaymentRefundAmount: number
  validExcessRefundAmount: number
  validNetAppliedAmount: number
  validNetCollectedAmount: number
  validOutstandingDebtAmount: number
  validOverpaymentAmount: number
  cancelledGrossCollectedAmount: number
  cancelledRefundsAmount: number
  cancelledNetRetainedAmount: number
  totalNetCollectedAmount: number
}

export interface StatisticsComplexReconciliationRow {
  sourceKey: string
  label: string
  detailNote: string | null
  validValueAmount: number
  validGrossCollectedAmount: number
  validRefundsAmount: number
  validServiceRefundAmount: number
  validOverpaymentRefundAmount: number
  validExcessRefundAmount: number
  validNetAppliedAmount: number
  validNetCollectedAmount: number
  validOutstandingDebtAmount: number
  validOverpaymentAmount: number
  cancelledGrossCollectedAmount: number
  cancelledRefundsAmount: number
  cancelledNetRetainedAmount: number
  totalNetCollectedAmount: number
}

export interface StatisticsCourtReconciliation {
  sources: StatisticsComplexReconciliationRow[]
  directCourtsValidValueAmount: number
  directCourtsValidNetCollectedAmount: number
  directCourtsValidOutstandingDebtAmount: number
  directCourtsCancelledNetRetainedAmount: number
  directCourtsTotalNetCollectedAmount: number
  multiCourtEventsValidValueAmount: number
  multiCourtEventsValidNetCollectedAmount: number
  multiCourtEventsCancelledNetRetainedAmount: number
  unassignedMatchesValidValueAmount: number
  unassignedMatchesValidNetCollectedAmount: number
  unassignedMatchesCancelledNetRetainedAmount: number
  tournamentRegistrationsValidValueAmount: number
  tournamentRegistrationsValidNetCollectedAmount: number
  tournamentRegistrationsCancelledNetRetainedAmount: number
  totalComplexValidValueAmount: number
  totalComplexValidGrossCollectedAmount: number
  totalComplexValidRefundsAmount: number
  totalComplexValidServiceRefundAmount: number
  totalComplexValidOverpaymentRefundAmount: number
  totalComplexValidExcessRefundAmount: number
  totalComplexValidNetAppliedAmount: number
  totalComplexValidNetCollectedAmount: number
  totalComplexValidOutstandingDebtAmount: number
  totalComplexValidOverpaymentAmount: number
  totalComplexCancelledGrossCollectedAmount: number
  totalComplexCancelledRefundsAmount: number
  totalComplexCancelledNetRetainedAmount: number
  totalComplexTotalNetCollectedAmount: number
  explanation: string
}

export interface StatisticsSportPerformanceItem {
  sportId: string | null
  sportName: string
  isEventsBucket: boolean
  bookingsCount: number
  tournamentsCount: number
  eventsCount: number
  occupiedHours: number
  validValueAmount: number
  validGrossCollectedAmount: number
  validRefundsAmount: number
  validServiceRefundAmount: number
  validOverpaymentRefundAmount: number
  validExcessRefundAmount: number
  validNetAppliedAmount: number
  validNetCollectedAmount: number
  validOutstandingDebtAmount: number
  validOverpaymentAmount: number
  cancelledGrossCollectedAmount: number
  cancelledRefundsAmount: number
  cancelledNetRetainedAmount: number
  totalNetCollectedAmount: number
  sharePercent: number
}

export interface StatisticsHeatmapCell {
  dayOfWeek: number
  hour: number
  activitiesCount: number
  occupiedMinutes: number
}

export interface StatisticsCourtsSportsResponse {
  fromDate: string
  toDate: string
  occupancyApproximationDisclosure: string
  courts: StatisticsCourtPerformanceItem[]
  courtReconciliation: StatisticsCourtReconciliation
  sports: StatisticsSportPerformanceItem[]
  demandHeatmap: StatisticsHeatmapCell[]
}

// 3. TOURNAMENTS & EVENTS
export interface StatisticsTournamentsSummary {
  validTournamentsCount: number
  activeTournamentsCount: number
  completedTournamentsCount: number
  cancelledTournamentsCount: number
  activeTeamsCount: number
  registrationValidValueAmount: number
  matchFeesValidValueAmount: number
  validValueAmount: number
  registrationValidNetCollectedAmount: number
  matchFeesValidNetCollectedAmount: number
  validGrossCollectedAmount: number
  validRefundsAmount: number
  validServiceRefundAmount: number
  validOverpaymentRefundAmount: number
  validExcessRefundAmount: number
  validNetAppliedAmount: number
  validNetCollectedAmount: number
  validOutstandingDebtAmount: number
  validOverpaymentAmount: number
  cancelledGrossCollectedAmount: number
  cancelledRefundsAmount: number
  cancelledNetRetainedAmount: number
  totalGrossCollectedAmount: number
  totalRefundsAmount: number
  totalNetCollectedAmount: number
}

export interface StatisticsTournamentRow {
  tournamentId: string
  name: string
  sportId: string
  sportName: string
  status: string
  startDate: string
  isCancelled: boolean
  activeTeamsCount: number
  registrationValidValueAmount: number
  matchFeesValidValueAmount: number
  validValueAmount: number
  validGrossCollectedAmount: number
  validRefundsAmount: number
  validServiceRefundAmount: number
  validOverpaymentRefundAmount: number
  validExcessRefundAmount: number
  validNetAppliedAmount: number
  validNetCollectedAmount: number
  validOutstandingDebtAmount: number
  validOverpaymentAmount: number
  cancelledGrossCollectedAmount: number
  cancelledRefundsAmount: number
  cancelledNetRetainedAmount: number
  totalNetCollectedAmount: number
}

export interface StatisticsEventsSummary {
  validEventsCount: number
  confirmedEventsCount: number
  completedEventsCount: number
  cancelledEventsCount: number
  validGrossValueAmount: number
  validDiscountsAmount: number
  validValueAmount: number
  validGrossCollectedAmount: number
  validRefundsAmount: number
  validServiceRefundAmount: number
  validOverpaymentRefundAmount: number
  validExcessRefundAmount: number
  validNetAppliedAmount: number
  validNetCollectedAmount: number
  validOutstandingDebtAmount: number
  validOverpaymentAmount: number
  cancelledGrossCollectedAmount: number
  cancelledRefundsAmount: number
  cancelledNetRetainedAmount: number
  totalGrossCollectedAmount: number
  totalRefundsAmount: number
  totalNetCollectedAmount: number
}

export interface StatisticsEventTypeBreakdownItem {
  eventType: string
  label: string
  eventsCount: number
  validValueAmount: number
  validNetCollectedAmount: number
  validOutstandingDebtAmount: number
}

export interface StatisticsEventRow {
  eventId: string
  title: string
  eventType: string
  status: string
  customerName: string
  startTimeUtc: string
  endTimeUtc: string
  courtsCount: number
  originalFinalPrice: number
  validValueAmount: number
  grossCollectedAmount: number
  refundsAmount: number
  serviceRefundAmount: number
  overpaymentRefundAmount: number
  excessRefundAmount: number
  netAppliedAmount: number
  netCollectedAmount: number
  outstandingDebtAmount: number
  overpaymentAmount: number
  retainedAmount: number
}

export interface StatisticsTournamentsEventsResponse {
  fromDate: string
  toDate: string
  tournamentsSummary: StatisticsTournamentsSummary
  tournaments: StatisticsTournamentRow[]
  eventsSummary: StatisticsEventsSummary
  eventsByType: StatisticsEventTypeBreakdownItem[]
  events: StatisticsEventRow[]
}

// 4. CUSTOMERS & COUPONS
export interface StatisticsCustomersSummary {
  activeCustomersInPeriodCount: number
  repeatCustomersCount: number
  singleVisitCustomersCount: number
  newCustomersInPeriodCount: number
  repeatRatePercent: number
  excludesTournamentsDisclosure: string
}

export interface StatisticsTopCustomerItem {
  customerId: string
  customerName: string
  customerType: string
  bookingsCount: number
  eventsCount: number
  totalActivities: number
  validValueAmount: number
  validNetAppliedAmount: number
  validNetCollectedAmount: number
  validOutstandingDebtAmount: number
  validServiceRefundAmount: number
  validOverpaymentAmount: number
  validExcessRefundAmount: number
  cancelledNetRetainedAmount: number
  totalNetCollectedAmount: number
  lastActivityAt: string | null
}

export interface StatisticsCouponsSummary {
  activeRedemptionsCount: number
  releasedRedemptionsCount: number
  fullyBonifiedBookingsCount: number
  totalCouponDiscountAmount: number
  totalQuickDiscountAmount: number
  totalEventDiscountAmount: number
  totalAllDiscountsAmount: number
}

export interface StatisticsTopCouponItem {
  couponId: string
  code: string
  name: string
  discountType: string
  discountValue: number
  effectiveStatus: string
  redemptionsCount: number
  fullyBonifiedCount: number
  totalDiscountAmount: number
  netFinalPriceGenerated: number
}

export interface StatisticsCustomersCouponsResponse {
  fromDate: string
  toDate: string
  customersSummary: StatisticsCustomersSummary
  topCustomers: StatisticsTopCustomerItem[]
  couponsSummary: StatisticsCouponsSummary
  topCoupons: StatisticsTopCouponItem[]
}
