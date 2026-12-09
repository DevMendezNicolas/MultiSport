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
