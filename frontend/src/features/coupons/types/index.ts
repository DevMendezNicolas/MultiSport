export type CouponDiscountType = 'percentage' | 'fixed_amount'

export type CouponEffectiveStatus =
  | 'active'
  | 'scheduled'
  | 'exhausted'
  | 'expired'
  | 'cancelled'

export type CouponStatusFilter = 'all' | 'active' | 'inactive'

export interface CouponSportItemDto {
  sportId: string
  sportName: string
}

export interface CouponCustomerItemDto {
  customerId: string
  name: string
  phone: string
  usedCount: number
}

export interface CouponSummaryDto {
  id: string
  code: string
  name: string
  description?: string | null
  discountType: CouponDiscountType
  discountValue: number
  validFrom: string
  validUntil?: string | null
  hasTimeWindow: boolean
  isSportRestricted: boolean
  isCustomerRestricted: boolean
  maxUsesTotal?: number | null
  maxUsesPerCustomer?: number | null
  activeRedemptionsCount: number
  totalRedemptionsCount: number
  effectiveStatus: CouponEffectiveStatus
  exhaustedAt?: string | null
  cancelledAt?: string | null
  cancellationReason?: string | null
  createdAt: string
  sports: CouponSportItemDto[]
  customers: CouponCustomerItemDto[]
}

export interface CouponRedemptionHistoryDto {
  id: string
  bookingId: string
  customerId: string
  customerName: string
  customerPhone: string
  courtName: string
  sportName: string
  bookingStartTimeUtc: string
  basePriceBeforeCoupon: number
  discountApplied: number
  finalPrice: number
  status: 'applied' | 'released'
  redeemedAt: string
  releasedAt?: string | null
  releaseReason?: string | null
}

export interface CouponDetailResponse {
  coupon: CouponSummaryDto
  redemptions: CouponRedemptionHistoryDto[]
}

export interface PagedCouponsResponse {
  items: CouponSummaryDto[]
  totalCount: number
  page: number
  pageSize: number
}

export interface CouponListFilters {
  query?: string
  statusFilter?: CouponStatusFilter
  page: number
  pageSize: number
}

export interface CreateCouponRequest {
  code: string
  name: string
  description?: string | null
  discountType: CouponDiscountType
  discountValue: number
  validFrom: string
  validUntil?: string | null
  hasTimeWindow: boolean
  isSportRestricted: boolean
  sportIds?: string[] | null
  isCustomerRestricted: boolean
  customerIds?: string[] | null
  maxUsesTotal?: number | null
  maxUsesPerCustomer?: number | null
}

export type UpdateCouponRequest = CreateCouponRequest

export interface CancelCouponRequest {
  reason?: string | null
}

export interface EligibleCouponDto {
  id: string
  code: string
  name: string
  discountType: CouponDiscountType
  discountValue: number
  validFrom: string
  validUntil?: string | null
  isCustomerRestricted: boolean
  remainingTotalUses?: number | null
  remainingCustomerUses?: number | null
}

export interface ValidateCouponRequest {
  code: string
  sportId: string
  basePriceAfterQuickDiscount: number
  customerId?: string | null
  customerPhone?: string | null
}

export interface ValidateCouponResponse {
  couponId: string
  code: string
  name: string
  discountType: CouponDiscountType
  discountValue: number
  basePriceBeforeCoupon: number
  discountAmount: number
  finalPrice: number
  remainingTotalUses?: number | null
  remainingCustomerUses?: number | null
}
