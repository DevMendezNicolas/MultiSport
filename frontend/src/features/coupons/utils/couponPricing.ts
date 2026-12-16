import type { CouponDiscountType } from '../types'

export interface CouponPriceCalculation {
  basePrice: number
  discountAmount: number
  finalPrice: number
  isValidNonNegative: boolean
}

export const calculateCouponPrice = (
  priceBeforeCoupon: number,
  discountType: CouponDiscountType,
  discountValue: number
): CouponPriceCalculation => {
  if (discountType === 'percentage') {
    const rawFinal = priceBeforeCoupon * (1 - discountValue / 100)
    const roundedFinal = Math.round(rawFinal / 100) * 100
    const discountAmount = priceBeforeCoupon - roundedFinal
    return {
      basePrice: priceBeforeCoupon,
      discountAmount,
      finalPrice: roundedFinal,
      isValidNonNegative: roundedFinal >= 0,
    }
  }

  const finalPrice = priceBeforeCoupon - discountValue
  return {
    basePrice: priceBeforeCoupon,
    discountAmount: discountValue,
    finalPrice,
    isValidNonNegative: finalPrice >= 0,
  }
}

export const formatCurrencyARS = (value: number): string =>
  new Intl.NumberFormat('es-AR', {
    style: 'currency',
    currency: 'ARS',
    maximumFractionDigits: 0,
  }).format(value)

export const formatDiscountLabel = (
  discountType: CouponDiscountType,
  discountValue: number
): string => {
  if (discountType === 'percentage') {
    return `-${Number(discountValue).toLocaleString('es-AR')}%`
  }
  return `-${formatCurrencyARS(discountValue)}`
}

export const getTodayArgentinaDateString = (): string => {
  const parts = new Intl.DateTimeFormat('en-CA', {
    timeZone: 'America/Argentina/Buenos_Aires',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).formatToParts(new Date())

  const year = parts.find((p) => p.type === 'year')?.value ?? '2026'
  const month = parts.find((p) => p.type === 'month')?.value ?? '01'
  const day = parts.find((p) => p.type === 'day')?.value ?? '01'
  return `${year}-${month}-${day}`
}

export const utcIsoToArgentinaParts = (
  iso: string
): { date: string; time: string } => {
  const d = new Date(iso)
  const parts = new Intl.DateTimeFormat('en-GB', {
    timeZone: 'America/Argentina/Buenos_Aires',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).formatToParts(d)

  const year = parts.find((p) => p.type === 'year')?.value ?? '2026'
  const month = parts.find((p) => p.type === 'month')?.value ?? '01'
  const day = parts.find((p) => p.type === 'day')?.value ?? '01'
  const hour = parts.find((p) => p.type === 'hour')?.value ?? '00'
  const minute = parts.find((p) => p.type === 'minute')?.value ?? '00'

  return {
    date: `${year}-${month}-${day}`,
    time: `${hour}:${minute}`,
  }
}

export const argentinaLocalToUtcIso = (
  dateStr: string,
  timeStr: string,
  isEndOfDay = false
): string => {
  const suffix = isEndOfDay ? ':59.999-03:00' : ':00.000-03:00'
  return new Date(`${dateStr}T${timeStr}${suffix}`).toISOString()
}

export const formatCouponValidityDate = (
  iso: string,
  includeTime: boolean
): string => {
  return new Intl.DateTimeFormat('es-AR', {
    timeZone: 'America/Argentina/Buenos_Aires',
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    ...(includeTime ? { hour: '2-digit', minute: '2-digit', hour12: false } : {}),
  }).format(new Date(iso))
}
