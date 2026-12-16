import type { StatisticsPresetKey } from '../types'

const AR_TIMEZONE = 'America/Argentina/Buenos_Aires'

const currencyFormatterWhole = new Intl.NumberFormat('es-AR', {
  style: 'currency',
  currency: 'ARS',
  maximumFractionDigits: 0,
})

const currencyFormatterCents = new Intl.NumberFormat('es-AR', {
  style: 'currency',
  currency: 'ARS',
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
})

const numberFormatter = new Intl.NumberFormat('es-AR', {
  maximumFractionDigits: 1,
})

export function formatCurrencyArs(amount: number): string {
  const rounded = Math.round(amount * 100) / 100
  if (Math.abs(rounded % 1) > 0.001) {
    return currencyFormatterCents.format(rounded)
  }
  return currencyFormatterWhole.format(rounded)
}

export function formatCompactArs(amount: number): string {
  const abs = Math.abs(amount)
  const sign = amount < 0 ? '-' : ''
  if (abs >= 1_000_000) {
    return `${sign}$${(abs / 1_000_000).toFixed(1).replace('.', ',')}M`
  }
  if (abs >= 1_000) {
    return `${sign}$${Math.round(abs / 1_000)}k`
  }
  return `${sign}$${Math.round(abs)}`
}

export function formatPercent(value: number): string {
  return `${numberFormatter.format(value)}%`
}

export function formatSignedDelta(value: number | null): string | null {
  if (value === null || Number.isNaN(value)) {
    return null
  }
  const sign = value > 0 ? '+' : ''
  return `${sign}${numberFormatter.format(value)}%`
}

export function formatHours(hours: number): string {
  return `${numberFormatter.format(hours)} h`
}

export function getArgentinaTodayIso(): string {
  const parts = new Intl.DateTimeFormat('en-CA', {
    timeZone: AR_TIMEZONE,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).formatToParts(new Date())

  const year = parts.find((p) => p.type === 'year')?.value ?? '2026'
  const month = parts.find((p) => p.type === 'month')?.value ?? '01'
  const day = parts.find((p) => p.type === 'day')?.value ?? '01'
  return `${year}-${month}-${day}`
}

function parseIsoDateUtc(isoDate: string): Date {
  const [y, m, d] = isoDate.split('-').map(Number)
  return new Date(Date.UTC(y, (m || 1) - 1, d || 1))
}

function toIsoDateUtc(date: Date): string {
  const y = date.getUTCFullYear()
  const m = String(date.getUTCMonth() + 1).padStart(2, '0')
  const d = String(date.getUTCDate()).padStart(2, '0')
  return `${y}-${m}-${d}`
}

export function computePresetDateRange(preset: Exclude<StatisticsPresetKey, 'custom'>): {
  fromDate: string
  toDate: string
} {
  const todayIso = getArgentinaTodayIso()
  const today = parseIsoDateUtc(todayIso)

  switch (preset) {
    case 'today':
      return { fromDate: todayIso, toDate: todayIso }

    case 'week': {
      // Semana lunes a domingo que contiene hoy
      const day = today.getUTCDay() // 0 dom .. 6 sab
      const diffToMonday = day === 0 ? -6 : 1 - day
      const monday = new Date(today)
      monday.setUTCDate(today.getUTCDate() + diffToMonday)
      return { fromDate: toIsoDateUtc(monday), toDate: todayIso }
    }

    case 'month': {
      const firstOfMonth = new Date(Date.UTC(today.getUTCFullYear(), today.getUTCMonth(), 1))
      return { fromDate: toIsoDateUtc(firstOfMonth), toDate: todayIso }
    }

    case 'quarter': {
      const threeMonthsAgo = new Date(Date.UTC(today.getUTCFullYear(), today.getUTCMonth() - 2, 1))
      return { fromDate: toIsoDateUtc(threeMonthsAgo), toDate: todayIso }
    }

    case 'year': {
      const firstOfYear = new Date(Date.UTC(today.getUTCFullYear(), 0, 1))
      return { fromDate: toIsoDateUtc(firstOfYear), toDate: todayIso }
    }
  }
}

export function formatIsoDateShort(isoDate: string): string {
  const [y, m, d] = isoDate.split('-')
  if (!y || !m || !d) return isoDate
  return `${d}/${m}/${y}`
}

export function formatDateTimeAr(isoString: string | null): string {
  if (!isoString) return 'Sin registro'
  const date = new Date(isoString)
  if (Number.isNaN(date.getTime())) return 'Sin registro'
  return new Intl.DateTimeFormat('es-AR', {
    timeZone: AR_TIMEZONE,
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).format(date)
}

export function getTournamentStatusLabel(status: string): string {
  switch (status) {
    case 'draft':
      return 'Borrador'
    case 'open':
      return 'Inscripción abierta'
    case 'in_progress':
      return 'En curso'
    case 'completed':
      return 'Finalizado'
    case 'cancelled':
      return 'Cancelado'
    default:
      return status
  }
}

export function getEventStatusLabel(status: string): string {
  switch (status) {
    case 'confirmed':
      return 'Confirmado'
    case 'completed':
      return 'Finalizado'
    case 'cancelled':
      return 'Cancelado'
    default:
      return status
  }
}

export function getEventTypeLabel(eventType: string): string {
  switch (eventType) {
    case 'birthday':
      return 'Cumpleaños'
    case 'corporate':
      return 'Corporativo'
    case 'private_sports':
      return 'Deportivo Privado'
    case 'full_day_rental':
      return 'Jornada Completa'
    case 'other':
      return 'Otro'
    default:
      return eventType
  }
}

export function getCouponStatusLabel(status: string): string {
  switch (status) {
    case 'active':
      return 'Activo'
    case 'scheduled':
      return 'Programado'
    case 'expired':
      return 'Vencido'
    case 'exhausted':
      return 'Agotado'
    case 'cancelled':
      return 'Anulado'
    default:
      return status
  }
}

export function getCustomerTypeLabel(customerType: string): string {
  return customerType === 'organization' ? 'Organización' : 'Persona'
}
