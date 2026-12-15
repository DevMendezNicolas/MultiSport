export interface PaymentResponse {
  id: string
  bookingId: string
  amount: number
  paymentMethod: 'cash' | 'transfer' | 'card' | 'mercadopago' | string
  paymentType: 'deposit' | 'partial' | 'full' | 'refund' | string
  status: 'approved' | 'pending' | 'rejected' | string
  receiptUrl?: string | null
  notes?: string | null
  createdAt: string
}

export interface RecurringSeriesInfoResponse {
  groupId: string
  position: number
  activeTotal: number
  plannedOccurrences: number
  isLastInSeries: boolean
  originalCourtId: string
  originalCourtName: string
  dayOfWeek: number
  startTime: string
  endTime: string
  defaultPrice: number
  futureActiveCount: number
}

export interface RecurringConflictItem {
  date: string
  startTime: string
  endTime: string
  reason: string
}

export interface ExtendRecurringSeriesRequest {
  weeks: 4 | 8 | 12
  pricePerBooking?: number | null
  skipConflicts?: boolean
}

export interface ExtendRecurringSeriesResponse {
  groupId: string
  createdCount: number
  requestedCount: number
  skippedDates: string[]
  newActiveTotal: number
}

export interface CancelFutureSeriesRequest {
  fromStartTimeUtc: string
  reason: string
  refundDeposits: boolean
  refundMethod?: string | null
}

export interface CancelFutureSeriesResponse {
  groupId: string
  cancelledCount: number
}

export interface BookingResponse {
  id: string
  complexId: string
  courtId: string
  courtName: string
  sportId: string
  sportName: string
  customerId?: string | null
  customerName: string
  customerPhone: string
  customerEmail?: string | null
  startTimeUtc: string
  endTimeUtc: string
  totalPrice: number
  depositAmount: number
  balance: number
  status: 'pending' | 'confirmed' | 'completed' | 'cancelled' | 'expired' | 'blocked'
  isRecurring: boolean
  recurringGroupId?: string | null
  notes?: string | null
  createdAt: string
  payments: PaymentResponse[]
  tournamentMatchId?: string | null
  tournamentId?: string | null
  tournamentName?: string | null
  eventId?: string | null
  eventTitle?: string | null
  seriesInfo?: RecurringSeriesInfoResponse | null
  skippedDates?: string[] | null
  originalPrice?: number | null
  quickDiscountPercent?: number | null
  couponId?: string | null
  couponCodeSnapshot?: string | null
  couponDiscountAmount?: number
}

export interface CreateBookingRequest {
  courtId: string
  sportId: string
  customerName: string
  customerPhone: string
  customerEmail?: string | null
  startTimeUtc: string
  endTimeUtc: string
  customPrice?: number | null
  depositAmount: number
  paymentMethod?: string | null
  isRecurring: boolean
  notes?: string | null
  customerId?: string | null
  recurringWeeks?: 4 | 8 | 12 | null
  skipConflicts?: boolean
  tournamentMatchId?: string | null
  tournamentId?: string | null
  tournamentName?: string | null
  quickDiscountPercent?: number | null
  couponCode?: string | null
}

export interface ApplyCouponToBookingRequest {
  couponCode: string
}

export interface CreateBlockRequest {
  courtId: string
  startTimeUtc: string
  endTimeUtc: string
  reason: string
}

export interface UpdateBlockRequest {
  courtId: string
  startTimeUtc: string
  endTimeUtc: string
  reason: string
}

export interface RecordPaymentRequest {
  amount: number
  paymentMethod: 'cash' | 'transfer' | 'card' | 'mercadopago'
  paymentType: 'deposit' | 'partial' | 'full'
  receiptUrl?: string | null
  notes?: string | null
}

export interface CancelBookingRequest {
  reason: string
  refundDeposit: boolean
  refundMethod?: string | null
}

export interface RescheduleBookingRequest {
  courtId: string
  newStartTimeUtc: string
  newEndTimeUtc: string
}

export interface PriceQuoteRequest {
  courtId: string
  sportId: string
  startTimeUtc: string
  endTimeUtc: string
}

export interface PriceQuoteResponse {
  price: number
  appliedRuleName: string
  hasRuleApplied: boolean
}

export interface GridSportItem {
  sportId: string
  name: string
  durationMinutes: number
  basePrice: number
}

export interface GridOperatingWindowItem {
  sportId: string
  dayOfWeek: number
  startTime: string
  endTime: string
  price: number
  durationMinutes: number
}

export interface GridBookingItem {
  id: string
  courtId: string
  sportId: string
  sportName: string
  customerName: string
  customerPhone: string
  startTimeUtc: string
  endTimeUtc: string
  totalPrice: number
  depositAmount: number
  status: 'pending' | 'confirmed' | 'completed' | 'cancelled' | 'expired' | 'blocked'
  isRecurring: boolean
  recurringGroupId?: string | null
  seriesPosition?: number | null
  seriesTotal?: number | null
  isLastInSeries?: boolean
  notes?: string | null
  tournamentMatchId?: string | null
  tournamentId?: string | null
  tournamentName?: string | null
  eventId?: string | null
  eventTitle?: string | null
  originalPrice?: number | null
  couponCodeSnapshot?: string | null
  couponDiscountAmount?: number
}

export interface DailyGridCourtItem {
  courtId: string
  courtName: string
  surface: string
  isIndoor: boolean
  sports: GridSportItem[]
  bookings: GridBookingItem[]
  operatingWindows?: GridOperatingWindowItem[]
}

export interface DailyGridResponse {
  date: string
  courts: DailyGridCourtItem[]
}

export interface CustomerLookupDto {
  id: string
  name: string
  phone: string
  email?: string | null
  notes?: string | null
}

export * from './timeline.types'
