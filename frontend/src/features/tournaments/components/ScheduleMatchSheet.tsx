import React, { useMemo, useState } from 'react'
import { Calendar, Clock, Trash2 } from 'lucide-react'
import { toast } from 'sonner'
import { Sheet, SheetBody, SheetFooter, SheetHeader } from '@/components/ui/sheet'
import { NumericInput } from '@/components/ui/numeric-input'
import { Skeleton } from '@/components/ui/skeleton'
import { useDailyGrid } from '@/features/bookings/hooks/useBookings'
import { extractTournamentError } from '../api/tournamentsApi'
import {
  useScheduleTournamentMatch,
  useTournamentCompatibleCourts,
  useUnscheduleTournamentMatch,
} from '../hooks/useTournaments'
import type {
  CompatibleCourtResponse,
  TournamentDetailResponse,
  TournamentMatchResponse,
} from '../types'
import {
  addDaysToDateStr,
  complexLocalToUtcIso,
  DURATION_OPTIONS,
  formatOperatingWindowsSummary,
  getAvailableMatchStartTimes,
  getComplexLocalDayOfWeek,
  getTodayComplexDate,
  utcIsoToComplexLocalParts,
} from '../utils/tournamentLabels'

interface ScheduleMatchSheetProps {
  isOpen: boolean
  tournament: TournamentDetailResponse
  match: TournamentMatchResponse | null
  onClose: () => void
}

const ScheduleMatchForm: React.FC<{
  tournament: TournamentDetailResponse
  match: TournamentMatchResponse
  courts: CompatibleCourtResponse[]
  onClose: () => void
}> = ({ tournament, match, courts, onClose }) => {
  const initialLocal = match.startTimeUtc
    ? utcIsoToComplexLocalParts(match.startTimeUtc)
    : { dateStr: tournament.startDate || getTodayComplexDate(), timeStr: '19:00' }

  const [courtId, setCourtId] = useState(match.courtId ?? courts[0]?.courtId ?? '')
  const [dateStr, setDateStr] = useState(initialLocal.dateStr)
  const [timeStr, setTimeStr] = useState(initialLocal.timeStr)
  const [durationMinutes, setDurationMinutes] = useState(match.effectiveDurationMinutes)
  const [useCustomFee, setUseCustomFee] = useState(
    match.effectiveMatchFeePerTeam !== tournament.matchFeePerTeam
  )
  const [matchFeePerTeam, setMatchFeePerTeam] = useState(match.effectiveMatchFeePerTeam)
  const [confirmUnschedule, setConfirmUnschedule] = useState(false)
  const [errorMessage, setErrorMessage] = useState<string | null>(null)

  const scheduleMutation = useScheduleTournamentMatch(tournament.id)
  const unscheduleMutation = useUnscheduleTournamentMatch(tournament.id)
  const isPending = scheduleMutation.isPending || unscheduleMutation.isPending

  const selectedCourt = useMemo(
    () => courts.find((c) => c.courtId === courtId) ?? null,
    [courts, courtId]
  )

  const nextDateStr = useMemo(() => addDaysToDateStr(dateStr, 1), [dateStr])
  const { data: todayGrid, isLoading: isLoadingTodayGrid } = useDailyGrid(dateStr)
  const { data: nextDayGrid } = useDailyGrid(nextDateStr)

  const occupiedBookings = useMemo(() => {
    if (!courtId) return []
    const todayCourt = todayGrid?.courts.find((c) => c.courtId === courtId)
    const nextCourt = nextDayGrid?.courts.find((c) => c.courtId === courtId)
    const combined = [...(todayCourt?.bookings ?? []), ...(nextCourt?.bookings ?? [])]
    const seen = new Set<string>()
    return combined.filter((b) => {
      if (seen.has(b.id)) return false
      seen.add(b.id)
      return true
    })
  }, [courtId, todayGrid, nextDayGrid])

  const selectedDayOfWeek = useMemo(() => getComplexLocalDayOfWeek(dateStr), [dateStr])

  const operatingWindowsSummary = useMemo(
    () =>
      selectedCourt
        ? formatOperatingWindowsSummary(selectedCourt.operatingWindows, selectedDayOfWeek)
        : '',
    [selectedCourt, selectedDayOfWeek]
  )

  const availableStartTimes = useMemo(() => {
    if (!selectedCourt) return []
    return getAvailableMatchStartTimes({
      operatingWindows: selectedCourt.operatingWindows,
      dateStr,
      durationMinutes,
      occupiedBookings,
      excludeBookingId: match.bookingId,
    })
  }, [selectedCourt, dateStr, durationMinutes, occupiedBookings, match.bookingId])

  const effectiveTimeStr = availableStartTimes.includes(timeStr)
    ? timeStr
    : (availableStartTimes[0] ?? '')

  const homeLabel = match.homeTeamName ?? match.homePlaceholder ?? 'A definir'
  const awayLabel = match.awayTeamName ?? match.awayPlaceholder ?? 'A definir'

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setErrorMessage(null)
    if (!courtId) {
      setErrorMessage('No hay una cancha compatible seleccionada.')
      return
    }
    if (!effectiveTimeStr) {
      setErrorMessage(
        'No hay horarios disponibles dentro del horario operativo de la cancha para la fecha y duración elegidas.'
      )
      return
    }

    try {
      await scheduleMutation.mutateAsync({
        matchId: match.id,
        payload: {
          courtId,
          startTimeUtc: complexLocalToUtcIso(dateStr, effectiveTimeStr),
          durationMinutesOverride:
            durationMinutes !== tournament.matchDurationMinutes ? durationMinutes : null,
          matchFeePerTeamOverride: useCustomFee ? matchFeePerTeam : null,
        },
      })
      toast.success('Cancha y horario asignados al partido.')
      onClose()
    } catch (error) {
      setErrorMessage(extractTournamentError(error, 'No se pudo asignar el horario.').message)
    }
  }

  const handleUnschedule = async () => {
    setErrorMessage(null)
    try {
      await unscheduleMutation.mutateAsync(match.id)
      toast.success('Reserva liberada. El partido volvió a estado sin cancha.')
      onClose()
    } catch (error) {
      setErrorMessage(extractTournamentError(error, 'No se pudo liberar la cancha.').message)
    }
  }

  return (
    <form onSubmit={handleSubmit} className="flex flex-col h-full">
      <SheetHeader onClose={onClose}>
        <div className="flex items-center gap-3">
          <div className="h-10 w-10 rounded-xl bg-[#22242B] border border-[#31343E] flex items-center justify-center text-[#258653]">
            <Calendar className="h-5 w-5" strokeWidth={1.75} />
          </div>
          <div className="min-w-0">
            <h2 className="text-lg font-headline font-bold text-[#F2F3F5] truncate">
              {match.bookingId ? 'Reprogramar Partido' : 'Asignar Cancha y Horario'}
            </h2>
            <p className="text-xs text-[#9497A1] truncate">
              {match.roundLabel ?? `Fecha ${match.roundNumber}`} · {homeLabel} vs {awayLabel}
            </p>
          </div>
        </div>
      </SheetHeader>

      <SheetBody className="space-y-4">
        {courts.length === 0 ? (
          <div className="p-4 rounded-xl bg-red-950/30 border border-red-500/40 text-sm text-red-200">
            No existen canchas activas configuradas para <strong>{tournament.sportName}</strong>. Habilitá el deporte
            en al menos una cancha antes de programar partidos.
          </div>
        ) : (
          <>
            {errorMessage && (
              <div className="p-3.5 rounded-xl bg-red-950/30 border border-red-500/40 text-xs text-red-300 font-medium">
                {errorMessage}
              </div>
            )}

            <div>
              <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">
                Cancha compatible ({tournament.sportName}) *
              </label>
              <select
                required
                value={courtId}
                onChange={(e) => setCourtId(e.target.value)}
                className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden cursor-pointer"
              >
                {courts.map((c) => (
                  <option key={c.courtId} value={c.courtId}>
                    {c.courtName} ({c.surfaceType}{c.isCovered ? ' · Techada' : ''})
                  </option>
                ))}
              </select>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div>
                <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Fecha *</label>
                <input
                  type="date"
                  required
                  value={dateStr}
                  onChange={(e) => setDateStr(e.target.value)}
                  className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
                />
              </div>
              <div>
                <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Hora de inicio *</label>
                <select
                  value={effectiveTimeStr}
                  disabled={availableStartTimes.length === 0}
                  onChange={(e) => setTimeStr(e.target.value)}
                  className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden cursor-pointer disabled:opacity-50 disabled:cursor-not-allowed"
                >
                  {availableStartTimes.length === 0 ? (
                    <option value="">
                      {isLoadingTodayGrid ? 'Cargando horarios...' : 'Sin horarios disponibles'}
                    </option>
                  ) : (
                    availableStartTimes.map((t) => (
                      <option key={t} value={t}>
                        {t} hs
                      </option>
                    ))
                  )}
                </select>
              </div>
            </div>

            {selectedCourt && (
              <div className="flex items-start gap-2 rounded-xl border border-[#31343E] bg-[#1D1F26] px-3.5 py-2.5 text-xs text-[#9497A1]">
                <Clock className="h-4 w-4 text-[#258653] shrink-0 mt-0.5" strokeWidth={1.75} />
                <div className="space-y-0.5">
                  <p>
                    <span className="font-semibold text-[#F2F3F5]">Horario operativo:</span>{' '}
                    <span className="font-mono">{operatingWindowsSummary}</span>
                  </p>
                  {availableStartTimes.length === 0 && !isLoadingTodayGrid && (
                    <p className="text-red-300 font-medium">
                      No hay bloques continuos disponibles de {durationMinutes} min para esta cancha y fecha.
                    </p>
                  )}
                </div>
              </div>
            )}

            <div>
              <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">
                Duración del turno en cancha
              </label>
              <select
                value={durationMinutes}
                onChange={(e) => setDurationMinutes(Number(e.target.value))}
                className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden cursor-pointer"
              >
                {DURATION_OPTIONS.map((min) => (
                  <option key={min} value={min}>
                    {min} minutos {min === tournament.matchDurationMinutes ? '(estándar del torneo)' : ''}
                  </option>
                ))}
              </select>
            </div>

            <div className="p-3.5 rounded-xl bg-[#22242B] border border-[#31343E] space-y-2.5">
              <label className="flex items-center gap-2.5 text-sm text-[#F2F3F5] cursor-pointer">
                <input
                  type="checkbox"
                  checked={useCustomFee}
                  onChange={(e) => setUseCustomFee(e.target.checked)}
                  className="h-4 w-4 accent-[#258653] cursor-pointer"
                />
                <span>
                  Tarifa especial por equipo para este partido (estándar: ${tournament.matchFeePerTeam.toLocaleString('es-AR')})
                </span>
              </label>
              {useCustomFee && (
                <NumericInput
                  min={0}
                  allowZero
                  value={matchFeePerTeam}
                  onChange={(val) => setMatchFeePerTeam(Math.max(0, val))}
                  className="w-full text-base sm:text-sm font-mono font-bold rounded-xl border border-[#31343E] bg-[#17181C] px-3.5 py-2 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
                />
              )}
              <p className="text-xs text-[#9497A1]">
                Valor total reflejado en agenda: ${( (useCustomFee ? matchFeePerTeam : tournament.matchFeePerTeam) * 2 ).toLocaleString('es-AR')} (2 equipos).
              </p>
            </div>

            {match.status === 'scheduled' && confirmUnschedule && (
              <div className="p-3.5 rounded-xl bg-red-950/30 border border-red-500/40 space-y-3">
                <p className="text-xs text-[#F2F3F5]">
                  Se liberará el slot en el calendario diario y el partido volverá a quedar sin cancha asignada.
                </p>
                <div className="flex items-center justify-end gap-2">
                  <button
                    type="button"
                    onClick={() => setConfirmUnschedule(false)}
                    className="min-h-[40px] px-3 rounded-lg border border-[#31343E] bg-[#22242B] text-xs font-semibold text-[#F2F3F5] cursor-pointer"
                  >
                    Volver
                  </button>
                  <button
                    type="button"
                    disabled={isPending}
                    onClick={handleUnschedule}
                    className="min-h-[40px] px-3.5 rounded-lg bg-red-600 hover:bg-red-700 text-white text-xs font-bold cursor-pointer"
                  >
                    Confirmar liberación
                  </button>
                </div>
              </div>
            )}
          </>
        )}
      </SheetBody>

      <SheetFooter className="justify-between">
        {match.status === 'scheduled' && !confirmUnschedule ? (
          <button
            type="button"
            onClick={() => setConfirmUnschedule(true)}
            className="min-h-[44px] px-3.5 rounded-xl border border-red-500/40 bg-red-950/30 text-red-300 hover:bg-red-950/50 text-xs font-bold inline-flex items-center gap-1.5 cursor-pointer"
          >
            <Trash2 className="h-4 w-4" strokeWidth={1.75} />
            <span>Liberar cancha</span>
          </button>
        ) : (
          <div />
        )}
        <div className="flex items-center gap-2">
          <button
            type="button"
            onClick={onClose}
            disabled={isPending}
            className="min-h-[44px] px-4 rounded-xl border border-[#31343E] bg-[#22242B] text-xs font-bold text-[#9497A1] hover:text-white cursor-pointer"
          >
            Cancelar
          </button>
          <button
            type="submit"
            disabled={isPending || courts.length === 0 || !effectiveTimeStr}
            className="min-h-[44px] px-5 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-xs font-bold disabled:opacity-50 cursor-pointer"
          >
            {isPending ? 'Guardando...' : match.bookingId ? 'Guardar horario' : 'Confirmar asignación'}
          </button>
        </div>
      </SheetFooter>
    </form>
  )
}

export const ScheduleMatchSheet: React.FC<ScheduleMatchSheetProps> = ({
  isOpen,
  tournament,
  match,
  onClose,
}) => {
  const { data: courts = [], isLoading } = useTournamentCompatibleCourts(tournament.id, isOpen)

  return (
    <Sheet isOpen={isOpen} onClose={onClose} side="right">
      {isOpen && match && (
        isLoading ? (
          <div className="p-6 space-y-4">
            <Skeleton className="h-10 w-3/4 bg-[#22242B]" />
            <Skeleton className="h-12 w-full bg-[#22242B]" />
            <Skeleton className="h-12 w-full bg-[#22242B]" />
          </div>
        ) : (
          <ScheduleMatchForm
            key={`${match.id}-${match.bookingId ?? 'none'}-${courts.length}`}
            tournament={tournament}
            match={match}
            courts={courts}
            onClose={onClose}
          />
        )
      )}
    </Sheet>
  )
}
