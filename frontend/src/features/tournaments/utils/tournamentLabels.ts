import type {
  ChargeConcept,
  MatchEventType,
  PaymentStatus,
  SuspensionStatus,
  TournamentFormat,
  TournamentMatchStatus,
  TournamentPaymentMethod,
  TournamentPaymentType,
  TournamentStatus,
  TournamentTeamStatus,
} from '../types'

export const FORMAT_LABELS: Record<TournamentFormat, string> = {
  league: 'Liga todos contra todos',
  knockout: 'Copa / Eliminación directa',
  league_playoffs: 'Liga + Playoffs',
  groups_playoffs: 'Grupos + Playoffs',
}

export const TOURNAMENT_STATUS_LABELS: Record<TournamentStatus, string> = {
  draft: 'Inscripción',
  in_progress: 'En curso',
  completed: 'Finalizado',
  cancelled: 'Cancelado',
}

export const MATCH_STATUS_LABELS: Record<TournamentMatchStatus, string> = {
  unscheduled: 'Sin cancha',
  scheduled: 'Programado',
  completed: 'Finalizado',
  walkover: 'Walkover',
  cancelled: 'Cancelado',
}

export const TEAM_STATUS_LABELS: Record<TournamentTeamStatus, string> = {
  active: 'Activo',
  withdrawn: 'Baja',
  replaced: 'Reemplazado',
}

export const PAYMENT_STATUS_LABELS: Record<PaymentStatus, string> = {
  paid: 'Abonado',
  partial: 'Parcial',
  pending: 'Pendiente',
}

export const PAYMENT_METHOD_LABELS: Record<TournamentPaymentMethod, string> = {
  cash: 'Efectivo',
  transfer: 'Transferencia',
  card: 'Tarjeta',
  mercadopago: 'Mercado Pago',
}

export const PAYMENT_TYPE_LABELS: Record<TournamentPaymentType, string> = {
  payment: 'Cobro',
  refund: 'Reembolso',
  adjustment: 'Ajuste',
}

export const CHARGE_CONCEPT_LABELS: Record<ChargeConcept, string> = {
  registration: 'Inscripción',
  match_fee: 'Canon de partido',
}

export const EVENT_TYPE_LABELS: Record<MatchEventType, string> = {
  goal: 'Gol',
  own_goal: 'Gol en contra',
  point: 'Punto',
  yellow_card: 'Tarjeta amarilla',
  red_card: 'Tarjeta roja',
}

const FOOTBALL_AND_HANDBALL_EVENTS: MatchEventType[] = ['goal', 'own_goal', 'yellow_card', 'red_card']
const POINT_ONLY_EVENTS: MatchEventType[] = ['point']

function normalizeSportName(sportName: string): string {
  return sportName
    .trim()
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
}

export function getAllowedEventTypesForSport(sportName: string): MatchEventType[] {
  const normalized = normalizeSportName(sportName)
  if (!normalized) return []

  if (
    normalized.includes('futbol') ||
    normalized.includes('futsal') ||
    normalized.includes('football') ||
    normalized.includes('handball') ||
    normalized.includes('balonmano')
  ) {
    return FOOTBALL_AND_HANDBALL_EVENTS
  }

  if (
    normalized.includes('voley') ||
    normalized.includes('volley') ||
    normalized.includes('voleibol') ||
    normalized.includes('basket') ||
    normalized.includes('basquet') ||
    normalized.includes('baloncesto') ||
    normalized.includes('padel') ||
    normalized.includes('tenis') ||
    normalized.includes('tennis')
  ) {
    return POINT_ONLY_EVENTS
  }

  return []
}

export function resolveAllowedEventTypes(tournament: {
  sportName: string
  allowedEventTypes?: MatchEventType[]
}): MatchEventType[] {
  if (Array.isArray(tournament.allowedEventTypes)) {
    return tournament.allowedEventTypes
  }
  return getAllowedEventTypesForSport(tournament.sportName)
}

export const SUSPENSION_STATUS_LABELS: Record<SuspensionStatus, string> = {
  active: 'Activa',
  served: 'Cumplida',
  lifted: 'Levantada',
}

export const SUSPENSION_REASON_LABELS: Record<'red_card' | 'yellow_accumulation' | 'manual', string> = {
  red_card: 'Tarjeta roja',
  yellow_accumulation: 'Acumulación amarillas',
  manual: 'Manual',
}

export const QUARTER_HOUR_START_OPTIONS: string[] = Array.from({ length: 96 }, (_, i) => {
  const h = Math.floor(i / 4).toString().padStart(2, '0')
  const m = ((i % 4) * 15).toString().padStart(2, '0')
  return `${h}:${m}`
})

export const QUARTER_HOUR_END_OPTIONS: string[] = [...QUARTER_HOUR_START_OPTIONS.slice(1), '24:00']

export const DURATION_OPTIONS = [30, 45, 60, 75, 90, 105, 120, 150, 180]

const SETS_SPORTS = new Set(['padel', 'pádel', 'tenis', 'tennis', 'voley', 'vóley', 'volley'])

export function isSetsSportName(sportName: string): boolean {
  return SETS_SPORTS.has(sportName.trim().toLowerCase())
}

// Convierte fecha local (YYYY-MM-DD) y hora local (HH:mm) del complejo (UTC-3) a ISO UTC.
export function complexLocalToUtcIso(dateStr: string, timeStr: string): string {
  return new Date(`${dateStr}T${timeStr}:00-03:00`).toISOString()
}

export function utcIsoToComplexLocalParts(isoUtc: string): { dateStr: string; timeStr: string } {
  const date = new Date(isoUtc)
  const shifted = new Date(date.getTime() - 3 * 60 * 60 * 1000)
  const y = shifted.getUTCFullYear()
  const m = String(shifted.getUTCMonth() + 1).padStart(2, '0')
  const d = String(shifted.getUTCDate()).padStart(2, '0')
  const hh = String(shifted.getUTCHours()).padStart(2, '0')
  const mm = String(shifted.getUTCMinutes()).padStart(2, '0')
  return { dateStr: `${y}-${m}-${d}`, timeStr: `${hh}:${mm}` }
}

export function formatMoneyArs(amount: number): string {
  const sign = amount < 0 ? '-' : ''
  return `${sign}$${Math.abs(amount).toLocaleString('es-AR')}`
}

export function formatShortDate(dateStr: string): string {
  const [y, m, d] = dateStr.split('-')
  if (!y || !m || !d) return dateStr
  return `${d}/${m}/${y}`
}

export function getTodayComplexDate(): string {
  return utcIsoToComplexLocalParts(new Date().toISOString()).dateStr
}

export interface OperatingWindowInput {
  dayOfWeek: number
  startTime: string
  endTime: string
}

export interface OccupiedBookingIntervalInput {
  id: string
  startTimeUtc: string
  endTimeUtc: string
  status: string
}

export interface MinuteInterval {
  startMin: number
  endMin: number
}

export function parseTimeToMinutes(timeStr: string): number {
  const [hStr, mStr] = (timeStr || '00:00').split(':')
  const h = Number(hStr) || 0
  const m = Number(mStr) || 0
  return h * 60 + m
}

export function formatMinutesToTime(minutes: number): string {
  const normalized = Math.max(0, Math.min(1440, minutes))
  if (normalized === 1440) return '24:00'
  const h = Math.floor(normalized / 60).toString().padStart(2, '0')
  const m = (normalized % 60).toString().padStart(2, '0')
  return `${h}:${m}`
}

export function getComplexLocalDayOfWeek(dateStr: string): number {
  return new Date(`${dateStr}T12:00:00-03:00`).getUTCDay()
}

export function addDaysToDateStr(dateStr: string, days: number): string {
  const base = new Date(`${dateStr}T12:00:00-03:00`)
  const shifted = new Date(base.getTime() + days * 24 * 60 * 60 * 1000)
  return utcIsoToComplexLocalParts(shifted.toISOString()).dateStr
}

export function projectOperatingWindowsForDay(
  windows: OperatingWindowInput[],
  targetDayOfWeek: number
): MinuteInterval[] {
  const previousDayOfWeek = (targetDayOfWeek + 6) % 7
  const raw: MinuteInterval[] = []

  for (const w of windows) {
    const startMin = parseTimeToMinutes(w.startTime)
    const rawEndMin = parseTimeToMinutes(w.endTime)
    const endMin = rawEndMin === 0 ? 1440 : rawEndMin

    if (w.dayOfWeek === targetDayOfWeek) {
      if (endMin > startMin) {
        raw.push({ startMin, endMin })
      } else if (endMin < startMin) {
        // Regla que cruza medianoche: tramo del día actual [startMin, 1440]
        raw.push({ startMin, endMin: 1440 })
      }
    } else if (w.dayOfWeek === previousDayOfWeek && endMin < startMin && endMin > 0) {
      // Continuación trasnoche del día anterior: [0, endMin]
      raw.push({ startMin: 0, endMin })
    }
  }

  if (raw.length === 0) return []

  raw.sort((a, b) => a.startMin - b.startMin || a.endMin - b.endMin)
  const merged: MinuteInterval[] = [{ ...raw[0] }]

  for (let i = 1; i < raw.length; i++) {
    const prev = merged[merged.length - 1]
    const curr = raw[i]
    if (curr.startMin <= prev.endMin) {
      prev.endMin = Math.max(prev.endMin, curr.endMin)
    } else {
      merged.push({ ...curr })
    }
  }

  return merged
}

export function isMinuteRangeCovered(
  startMin: number,
  endMin: number,
  mergedIntervals: MinuteInterval[]
): boolean {
  return mergedIntervals.some((iv) => iv.startMin <= startMin && iv.endMin >= endMin)
}

export function formatOperatingWindowsSummary(
  windows: OperatingWindowInput[],
  dayOfWeek: number
): string {
  const intervals = projectOperatingWindowsForDay(windows, dayOfWeek)
  if (intervals.length === 0) return 'Cerrada este día'
  return intervals
    .map((iv) => `${formatMinutesToTime(iv.startMin)} a ${formatMinutesToTime(iv.endMin)}`)
    .join(' · ')
}

export function getAvailableMatchStartTimes(params: {
  operatingWindows: OperatingWindowInput[]
  dateStr: string
  durationMinutes: number
  occupiedBookings: OccupiedBookingIntervalInput[]
  excludeBookingId?: string | null
}): string[] {
  const { operatingWindows, dateStr, durationMinutes, occupiedBookings, excludeBookingId } = params
  if (!dateStr || durationMinutes <= 0 || operatingWindows.length === 0) {
    return []
  }

  const dayOfWeek = getComplexLocalDayOfWeek(dateStr)
  const nextDayOfWeek = (dayOfWeek + 1) % 7
  const todayIntervals = projectOperatingWindowsForDay(operatingWindows, dayOfWeek)
  if (todayIntervals.length === 0) {
    return []
  }

  const nextDayIntervals = projectOperatingWindowsForDay(operatingWindows, nextDayOfWeek)

  const activeConflicts = occupiedBookings
    .filter(
      (b) =>
        b.status !== 'cancelled' &&
        b.status !== 'expired' &&
        (!excludeBookingId || b.id !== excludeBookingId)
    )
    .map((b) => ({
      startMs: new Date(b.startTimeUtc).getTime(),
      endMs: new Date(b.endTimeUtc).getTime(),
    }))

  return QUARTER_HOUR_START_OPTIONS.filter((timeStr) => {
    const startMin = parseTimeToMinutes(timeStr)
    const endMin = startMin + durationMinutes

    if (endMin <= 1440) {
      if (!isMinuteRangeCovered(startMin, endMin, todayIntervals)) {
        return false
      }
    } else {
      // Cruce de medianoche: requiere cobertura continua hasta las 24:00 del día actual y desde 00:00 del día siguiente
      const overflowMin = endMin - 1440
      if (
        !isMinuteRangeCovered(startMin, 1440, todayIntervals) ||
        !isMinuteRangeCovered(0, overflowMin, nextDayIntervals)
      ) {
        return false
      }
    }

    const candidateStartMs = new Date(`${dateStr}T${timeStr}:00-03:00`).getTime()
    const candidateEndMs = candidateStartMs + durationMinutes * 60 * 1000

    const hasConflict = activeConflicts.some(
      (c) => candidateStartMs < c.endMs && candidateEndMs > c.startMs
    )
    return !hasConflict
  })
}

export function sanitizePersonName(value: string): string {
  return value.replace(/[^a-zA-ZáéíóúÁÉÍÓÚüÜñÑ\s'-]/g, '')
}

export function sanitizePhone(value: string): string {
  const startsWithPlus = value.startsWith('+')
  const digits = value.replace(/\D/g, '')
  return startsWithPlus ? `+${digits}` : digits
}

export function sanitizeEmail(value: string): string {
  return value.replace(/[^a-zA-Z0-9@._+-]/g, '')
}

export function normalizeDni(raw: string): string {
  return raw.trim().replace(/[.\s-]+/g, '').toUpperCase()
}

export function isValidStrictDni(raw: string): boolean {
  return /^\d{8}$/.test(normalizeDni(raw))
}
