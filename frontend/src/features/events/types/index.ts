export type EventType =
  | 'birthday'
  | 'corporate'
  | 'private_sports'
  | 'full_day_rental'
  | 'other'

export type EventStatus = 'confirmed' | 'completed' | 'cancelled'
export type EventPricingMode = 'automatic_calculated' | 'manual_custom'
export type EventDiscountType = 'percentage' | 'fixed'
export type EventPaymentMethod = 'cash' | 'transfer' | 'card' | 'mercadopago'
export type EventPaymentType = 'deposit' | 'partial' | 'full' | 'refund'

export interface EventPricingSegmentDto {
  localDate: string
  dayOfWeek: number
  startTime: string
  endTime: string
  occupiedMinutes: number
  standardPrice: number
  standardDurationMinutes: number
  hourlyRate: number
  segmentCost: number
  isOutsideOperatingHours: boolean
  rateSource: string
  sportName?: string | null
}

export interface EventCourtQuoteDto {
  courtId: string
  courtName: string
  calculatedBaseCost: number
  hasOutsideOperatingHours: boolean
  segments: EventPricingSegmentDto[]
}

export interface EventConflictDto {
  courtId: string
  courtName: string
  conflictType: string
  description: string
  conflictStartUtc?: string | null
  conflictEndUtc?: string | null
}

export interface EventAvailabilityRequest {
  startTimeUtc: string
  endTimeUtc: string
  courtIds: string[]
  excludeEventId?: string | null
}

export interface EventAvailabilityResponse {
  totalMinutes: number
  hasConflicts: boolean
  conflicts: EventConflictDto[]
}

export interface EventReferencePriceRequest {
  startTimeUtc: string
  endTimeUtc: string
  courtIds: string[]
  excludeEventId?: string | null
}

export interface EventReferencePriceResponse {
  startTimeUtc: string
  endTimeUtc: string
  totalMinutes: number
  exactBaseCost: number
  recommendedBasePrice: number
  roundingPolicy: string
  hasConflicts: boolean
  courts: EventCourtQuoteDto[]
  conflicts: EventConflictDto[]
}

export interface EventQuoteRequest {
  startTimeUtc: string
  endTimeUtc: string
  courtIds: string[]
  surchargePercentage: number
  discountType?: EventDiscountType | null
  discountValue: number
  excludeEventId?: string | null
}

export interface EventQuoteResponse {
  startTimeUtc: string
  endTimeUtc: string
  totalMinutes: number
  baseCost: number
  surchargePercentage: number
  surchargeAmount: number
  discountType?: EventDiscountType | null
  discountValue: number
  discountAmount: number
  finalPrice: number
  hasConflicts: boolean
  courts: EventCourtQuoteDto[]
  conflicts: EventConflictDto[]
}

export interface EventPaymentResponse {
  id: string
  eventId: string
  amount: number
  paymentMethod: EventPaymentMethod | string
  paymentType: EventPaymentType | string
  status: string
  receiptUrl?: string | null
  notes?: string | null
  createdAt: string
}

export interface EventCourtDetailDto {
  id: string
  courtId: string
  courtName: string
  calculatedBaseCost: number
  segments: EventPricingSegmentDto[]
}

export interface EventSummaryDto {
  id: string
  customerId: string
  customerName: string
  customerPhone: string
  title: string
  eventType: EventType
  status: EventStatus
  startTimeUtc: string
  endTimeUtc: string
  estimatedAttendees?: number | null
  courtsCount: number
  courtNames: string
  baseCost: number
  pricingMode: EventPricingMode
  referenceBaseCost?: number | null
  finalPrice: number
  paidAmount: number
  balance: number
  createdAt: string
}

export interface EventDetailResponse {
  id: string
  complexId: string
  customerId: string
  customerName: string
  customerPhone: string
  customerEmail?: string | null
  customerType: string
  title: string
  eventType: EventType
  status: EventStatus
  startTimeUtc: string
  endTimeUtc: string
  estimatedAttendees?: number | null
  allowOutsideOperatingHours: boolean
  baseCost: number
  surchargePercentage: number
  surchargeAmount: number
  discountType?: EventDiscountType | null
  discountValue: number
  discountAmount: number
  finalPrice: number
  paidAmount: number
  balance: number
  notes?: string | null
  cancellationReason?: string | null
  createdAt: string
  updatedAt: string
  courts: EventCourtDetailDto[]
  payments: EventPaymentResponse[]
  pricingMode: EventPricingMode
  referenceBaseCost?: number | null
}

export interface CreateEventRequest {
  customerId: string
  title: string
  eventType: EventType
  startTimeUtc: string
  endTimeUtc: string
  courtIds: string[]
  customBasePrice: number
  estimatedAttendees?: number | null
  surchargePercentage: number
  discountType?: EventDiscountType | null
  discountValue: number
  initialPaymentAmount: number
  initialPaymentMethod?: EventPaymentMethod | null
  notes?: string | null
  referenceBaseCost?: number | null
}

export interface UpdateEventRequest {
  customerId: string
  title: string
  eventType: EventType
  startTimeUtc: string
  endTimeUtc: string
  courtIds: string[]
  customBasePrice: number
  estimatedAttendees?: number | null
  surchargePercentage: number
  discountType?: EventDiscountType | null
  discountValue: number
  notes?: string | null
  referenceBaseCost?: number | null
}

export interface RecordEventPaymentRequest {
  amount: number
  paymentMethod: EventPaymentMethod
  paymentType: 'deposit' | 'partial' | 'full'
  receiptUrl?: string | null
  notes?: string | null
}

export interface CancelEventRequest {
  reason: string
  refundPaidAmount: boolean
  refundMethod?: EventPaymentMethod | null
}

export interface EventListFilters {
  status?: EventStatus | ''
  fromDate?: string
  toDate?: string
  customerId?: string
  search?: string
}

export const EVENT_TYPE_LABELS: Record<EventType, string> = {
  birthday: 'Cumpleaños',
  corporate: 'Evento Corporativo',
  private_sports: 'Evento Deportivo Privado',
  full_day_rental: 'Alquiler Jornada Completa',
  other: 'Otro Evento',
}

export const EVENT_STATUS_LABELS: Record<EventStatus, string> = {
  confirmed: 'Confirmado',
  completed: 'Completado',
  cancelled: 'Cancelado',
}

export const PAYMENT_METHOD_LABELS: Record<string, string> = {
  cash: 'Efectivo',
  transfer: 'Transferencia',
  card: 'Tarjeta',
  mercadopago: 'Mercado Pago',
}
