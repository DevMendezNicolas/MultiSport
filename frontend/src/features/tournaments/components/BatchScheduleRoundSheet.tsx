import React, { useState } from 'react'
import { CalendarRange, CheckCircle2, AlertCircle } from 'lucide-react'
import { toast } from 'sonner'
import { Sheet, SheetBody, SheetFooter, SheetHeader } from '@/components/ui/sheet'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import { extractTournamentError } from '../api/tournamentsApi'
import {
  useBatchScheduleRound,
  useTournamentCompatibleCourts,
} from '../hooks/useTournaments'
import type {
  BatchScheduleResponse,
  CompatibleCourtResponse,
  TournamentDetailResponse,
} from '../types'
import {
  getTodayComplexDate,
  QUARTER_HOUR_END_OPTIONS,
  QUARTER_HOUR_START_OPTIONS,
  utcIsoToComplexLocalParts,
} from '../utils/tournamentLabels'

interface BatchScheduleRoundSheetProps {
  isOpen: boolean
  tournament: TournamentDetailResponse
  stageId: string | null
  roundNumber: number | null
  roundLabel: string
  pendingCount: number
  onClose: () => void
}

const BatchScheduleForm: React.FC<{
  tournament: TournamentDetailResponse
  stageId: string
  roundNumber: number
  roundLabel: string
  pendingCount: number
  courts: CompatibleCourtResponse[]
  onClose: () => void
}> = ({ tournament, stageId, roundNumber, roundLabel, pendingCount, courts, onClose }) => {
  const [selectedCourtIds, setSelectedCourtIds] = useState<string[]>(() => courts.map((c) => c.courtId))
  const [dateStr, setDateStr] = useState(tournament.startDate || getTodayComplexDate())
  const [windowStart, setWindowStart] = useState('16:00')
  const [windowEnd, setWindowEnd] = useState('22:00')
  const [result, setResult] = useState<BatchScheduleResponse | null>(null)
  const [errorMessage, setErrorMessage] = useState<string | null>(null)

  const batchMutation = useBatchScheduleRound(tournament.id)

  const toggleCourt = (id: string) => {
    setSelectedCourtIds((prev) =>
      prev.includes(id) ? prev.filter((item) => item !== id) : [...prev, id]
    )
  }

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setErrorMessage(null)
    if (selectedCourtIds.length === 0) {
      setErrorMessage('Seleccioná al menos una cancha compatible.')
      return
    }
    try {
      const response = await batchMutation.mutateAsync({
        stageId,
        roundNumber,
        payload: {
          courtIds: selectedCourtIds,
          date: dateStr,
          windowStartLocal: windowStart,
          windowEndLocal: windowEnd,
        },
      })
      setResult(response)
      if (response.scheduledCount > 0) {
        toast.success(`Se programaron ${response.scheduledCount} partido(s).`)
      } else {
        toast.error('No se encontraron franjas libres para los partidos pendientes.')
      }
    } catch (error) {
      setErrorMessage(extractTournamentError(error, 'Error al asignar horarios en lote.').message)
    }
  }

  return (
    <form onSubmit={handleSubmit} className="flex flex-col h-full">
      <SheetHeader onClose={onClose}>
        <div className="flex items-center gap-3">
          <div className="h-10 w-10 rounded-xl bg-[#22242B] border border-[#31343E] flex items-center justify-center text-[#258653]">
            <CalendarRange className="h-5 w-5" strokeWidth={1.75} />
          </div>
          <div>
            <h2 className="text-lg font-headline font-bold text-[#F2F3F5]">Asignar Jornada en Lote</h2>
            <p className="text-xs text-[#9497A1]">
              {roundLabel} · {pendingCount} partido(s) sin cancha ({tournament.matchDurationMinutes} min c/u)
            </p>
          </div>
        </div>
      </SheetHeader>

      <SheetBody className="space-y-4">
        {errorMessage && (
          <div className="p-3.5 rounded-xl bg-red-950/30 border border-red-500/40 text-xs text-red-300">
            {errorMessage}
          </div>
        )}

        <div>
          <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Día de disputa</label>
          <input
            type="date"
            required
            value={dateStr}
            onChange={(e) => setDateStr(e.target.value)}
            className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
          />
        </div>

        <div className="grid grid-cols-2 gap-3">
          <div>
            <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Desde</label>
            <select
              value={windowStart}
              onChange={(e) => setWindowStart(e.target.value)}
              className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden cursor-pointer"
            >
              {QUARTER_HOUR_START_OPTIONS.map((t) => (
                <option key={t} value={t}>
                  {t} hs
                </option>
              ))}
            </select>
          </div>
          <div>
            <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Hasta</label>
            <select
              value={windowEnd}
              onChange={(e) => setWindowEnd(e.target.value)}
              className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3 py-2.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden cursor-pointer"
            >
              {QUARTER_HOUR_END_OPTIONS.map((t) => (
                <option key={t} value={t}>
                  {t} hs
                </option>
              ))}
            </select>
          </div>
        </div>

        <div className="space-y-2">
          <label className="block text-xs font-semibold text-[#9497A1]">
            Canchas habilitadas ({tournament.sportName})
          </label>
          <div className="grid grid-cols-1 gap-2">
            {courts.map((c) => {
              const checked = selectedCourtIds.includes(c.courtId)
              return (
                <button
                  key={c.courtId}
                  type="button"
                  onClick={() => toggleCourt(c.courtId)}
                  className={cn(
                    'min-h-[44px] px-3.5 py-2.5 rounded-xl border text-left flex items-center justify-between transition-colors cursor-pointer',
                    checked
                      ? 'border-[#258653] bg-[#258653]/15 text-[#F2F3F5]'
                      : 'border-[#31343E] bg-[#22242B] text-[#9497A1] hover:text-[#F2F3F5]'
                  )}
                >
                  <span className="text-sm font-semibold">{c.courtName}</span>
                  <span className="text-xs">
                    {c.surfaceType}{c.isCovered ? ' · Techada' : ''}
                  </span>
                </button>
              )
            })}
          </div>
        </div>

        {result && (
          <div className="space-y-3 pt-3 border-t border-[#31343E]">
            {result.scheduled.length > 0 && (
              <div className="space-y-1.5">
                <div className="flex items-center gap-1.5 text-xs font-bold text-[#4ADE80]">
                  <CheckCircle2 className="h-4 w-4" strokeWidth={2} />
                  <span>Asignados ({result.scheduledCount})</span>
                </div>
                {result.scheduled.map((item) => {
                  const start = utcIsoToComplexLocalParts(item.startTimeUtc)
                  const end = utcIsoToComplexLocalParts(item.endTimeUtc)
                  return (
                    <div
                      key={item.matchId}
                      className="p-2.5 rounded-lg bg-[#22242B] border border-[#258653]/40 text-xs flex items-center justify-between gap-2"
                    >
                      <span className="font-medium text-[#F2F3F5] truncate">{item.matchLabel}</span>
                      <span className="font-mono text-[#A7B9A5] shrink-0">
                        {item.courtName} · {start.timeStr}-{end.timeStr}
                      </span>
                    </div>
                  )
                })}
              </div>
            )}

            {result.unscheduled.length > 0 && (
              <div className="space-y-1.5">
                <div className="flex items-center gap-1.5 text-xs font-bold text-amber-300">
                  <AlertCircle className="h-4 w-4" strokeWidth={2} />
                  <span>Sin espacio ({result.unscheduledCount})</span>
                </div>
                {result.unscheduled.map((item) => (
                  <div
                    key={item.matchId}
                    className="p-2.5 rounded-lg bg-amber-950/20 border border-amber-700/40 text-xs text-amber-200"
                  >
                    <p className="font-semibold">{item.matchLabel}</p>
                    <p className="text-[11px] opacity-85">{item.reason}</p>
                  </div>
                ))}
              </div>
            )}
          </div>
        )}
      </SheetBody>

      <SheetFooter>
        <button
          type="button"
          onClick={onClose}
          className="min-h-[44px] px-4 rounded-xl border border-[#31343E] bg-[#22242B] text-xs font-bold text-[#9497A1] hover:text-white cursor-pointer"
        >
          Cerrar
        </button>
        <button
          type="submit"
          disabled={batchMutation.isPending || selectedCourtIds.length === 0 || pendingCount === 0}
          className="min-h-[44px] px-5 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-xs font-bold disabled:opacity-50 cursor-pointer"
        >
          {batchMutation.isPending ? 'Asignando...' : 'Autocompletar horarios'}
        </button>
      </SheetFooter>
    </form>
  )
}

export const BatchScheduleRoundSheet: React.FC<BatchScheduleRoundSheetProps> = ({
  isOpen,
  tournament,
  stageId,
  roundNumber,
  roundLabel,
  pendingCount,
  onClose,
}) => {
  const { data: courts = [], isLoading } = useTournamentCompatibleCourts(tournament.id, isOpen)

  return (
    <Sheet isOpen={isOpen} onClose={onClose} side="right">
      {isOpen && stageId && roundNumber !== null && (
        isLoading ? (
          <div className="p-6 space-y-4">
            <Skeleton className="h-10 w-3/4 bg-[#22242B]" />
            <Skeleton className="h-32 w-full bg-[#22242B]" />
          </div>
        ) : (
          <BatchScheduleForm
            key={`${stageId}-${roundNumber}-${courts.length}`}
            tournament={tournament}
            stageId={stageId}
            roundNumber={roundNumber}
            roundLabel={roundLabel}
            pendingCount={pendingCount}
            courts={courts}
            onClose={onClose}
          />
        )
      )}
    </Sheet>
  )
}
