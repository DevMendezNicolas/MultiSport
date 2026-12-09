import React, { useMemo, useState } from 'react'
import {
  Award,
  Calendar,
  CalendarRange,
  Pencil,
  Plus,
  Shuffle,
  Trash2,
  Trophy,
} from 'lucide-react'
import { toast } from 'sonner'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import { extractTournamentError } from '../api/tournamentsApi'
import { useDeleteManualMatch, useGenerateFixture } from '../hooks/useTournaments'
import type {
  TournamentDetailResponse,
  TournamentFixtureResponse,
  TournamentMatchResponse,
  TournamentStageType,
} from '../types'
import {
  formatShortDate,
  MATCH_STATUS_LABELS,
  utcIsoToComplexLocalParts,
} from '../utils/tournamentLabels'

interface FixtureTabProps {
  tournament: TournamentDetailResponse
  fixture: TournamentFixtureResponse | undefined
  isLoading: boolean
  onScheduleMatch: (match: TournamentMatchResponse) => void
  onBatchScheduleRound: (stageId: string, roundNumber: number, roundLabel: string, pendingCount: number) => void
  onRecordResult: (match: TournamentMatchResponse, stageType: TournamentStageType) => void
  onOpenManualMatch: (stageId: string, roundNumber: number, editing: TournamentMatchResponse | null) => void
  onOpenPublishPlayoffs: (playoffStageId: string) => void
}

export const FixtureTab: React.FC<FixtureTabProps> = ({
  tournament,
  fixture,
  isLoading,
  onScheduleMatch,
  onBatchScheduleRound,
  onRecordResult,
  onOpenManualMatch,
  onOpenPublishPlayoffs,
}) => {
  const [selectedStageId, setSelectedStageId] = useState<string>('')
  const [selectedGroupId, setSelectedGroupId] = useState<string>('all')
  const [confirmRegenerate, setConfirmRegenerate] = useState(false)
  const [assignGroupsRandomly, setAssignGroupsRandomly] = useState(true)

  const generateMutation = useGenerateFixture(tournament.id)
  const deleteMatchMutation = useDeleteManualMatch(tournament.id)

  const stages = fixture?.stages ?? tournament.stages
  const activeStage = stages.find((s) => s.id === selectedStageId) ?? stages[0]
  const matches = useMemo(() => fixture?.matches ?? [], [fixture])
  const isClosed = tournament.status === 'completed' || tournament.status === 'cancelled'
  const playoffStage = stages.find((s) => s.stageType === 'knockout' && s.stageOrder > 1)
  const regularStage = stages.find((s) => s.stageType === 'league' || s.stageType === 'groups')
  const hasPlayoffMatches = playoffStage ? matches.some((m) => m.stageId === playoffStage.id) : false
  const regularMatches = regularStage
    ? matches.filter((m) => m.stageId === regularStage.id && !m.isBye && m.status !== 'cancelled')
    : []
  const isRegularStageDone =
    regularMatches.length > 0 && regularMatches.every((m) => m.status === 'completed' || m.status === 'walkover')

  const stageMatches = useMemo(() => {
    if (!activeStage) return []
    return matches.filter((m) => {
      if (m.stageId !== activeStage.id) return false
      if (selectedGroupId !== 'all' && m.groupId !== selectedGroupId) return false
      return true
    })
  }, [matches, activeStage, selectedGroupId])

  const rounds = useMemo(() => {
    const grouped = new Map<number, TournamentMatchResponse[]>()
    for (const m of stageMatches) {
      const list = grouped.get(m.roundNumber) ?? []
      list.push(m)
      grouped.set(m.roundNumber, list)
    }
    return Array.from(grouped.entries()).sort((a, b) => a[0] - b[0])
  }, [stageMatches])

  const handleGenerateRandom = async (replaceExisting: boolean) => {
    try {
      await generateMutation.mutateAsync({
        mode: 'random',
        assignGroupsRandomly,
        replaceExistingUnplayed: replaceExisting,
      })
      toast.success('Fixture generado correctamente.')
      setConfirmRegenerate(false)
    } catch (error) {
      toast.error(extractTournamentError(error, 'No se pudo generar el fixture.').message)
    }
  }

  const handleDeleteMatch = async (matchId: string) => {
    try {
      await deleteMatchMutation.mutateAsync(matchId)
      toast.success('Cruce eliminado del fixture.')
    } catch (error) {
      toast.error(extractTournamentError(error, 'No se pudo eliminar el cruce.').message)
    }
  }

  if (isLoading) {
    return (
      <div className="space-y-4">
        <Skeleton className="h-14 rounded-2xl bg-[#22242B]" />
        <Skeleton className="h-44 rounded-2xl bg-[#22242B]" />
      </div>
    )
  }

  const nextManualRound = rounds.length > 0 ? rounds[rounds.length - 1][0] : 1

  return (
    <div className="space-y-5">
      {/* Barra de controles de fase y generación */}
      <div className="rounded-2xl border border-[#31343E] bg-[#16181D] p-4 flex flex-col lg:flex-row lg:items-center lg:justify-between gap-3">
        <div className="flex flex-wrap items-center gap-2">
          {stages.map((stage) => (
            <button
              key={stage.id}
              type="button"
              onClick={() => {
                setSelectedStageId(stage.id)
                setSelectedGroupId('all')
              }}
              className={cn(
                'min-h-[40px] px-3.5 rounded-xl border text-xs font-bold transition-colors cursor-pointer',
                activeStage?.id === stage.id
                  ? 'border-[#258653] bg-[#258653]/20 text-white'
                  : 'border-[#31343E] bg-[#22242B] text-[#9497A1] hover:text-white'
              )}
            >
              {stage.name}
            </button>
          ))}

          {activeStage?.stageType === 'groups' && tournament.groups.length > 0 && (
            <select
              value={selectedGroupId}
              onChange={(e) => setSelectedGroupId(e.target.value)}
              className="min-h-[40px] text-base sm:text-xs rounded-xl border border-[#31343E] bg-[#22242B] px-3 text-[#F2F3F5] outline-hidden"
            >
              <option value="all">Todas las zonas</option>
              {tournament.groups.map((g) => (
                <option key={g.id} value={g.id}>
                  {g.name}
                </option>
              ))}
            </select>
          )}
        </div>

        {!isClosed && activeStage && (
          <div className="flex flex-wrap items-center gap-2">
            {!tournament.hasCompletedMatches && (
              <>
                {tournament.format === 'groups_playoffs' && (
                  <label className="inline-flex items-center gap-1.5 text-xs text-[#9497A1] mr-1 cursor-pointer">
                    <input
                      type="checkbox"
                      checked={assignGroupsRandomly}
                      onChange={(e) => setAssignGroupsRandomly(e.target.checked)}
                      className="h-4 w-4 accent-[#258653]"
                    />
                    <span>Sortear zonas</span>
                  </label>
                )}
                <button
                  type="button"
                  disabled={generateMutation.isPending}
                  onClick={() => {
                    if (matches.length > 0) {
                      setConfirmRegenerate(true)
                    } else {
                      handleGenerateRandom(false)
                    }
                  }}
                  className="min-h-[44px] px-4 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-xs font-bold inline-flex items-center gap-1.5 disabled:opacity-50 cursor-pointer"
                >
                  <Shuffle className="h-4 w-4" strokeWidth={2} />
                  <span>{matches.length > 0 ? 'Regenerar sorteo' : 'Sortear fixture'}</span>
                </button>
              </>
            )}

            <button
              type="button"
              onClick={() => onOpenManualMatch(activeStage.id, nextManualRound, null)}
              className="min-h-[44px] px-3.5 rounded-xl border border-[#31343E] bg-[#22242B] hover:border-[#258653] text-xs font-bold text-[#F2F3F5] inline-flex items-center gap-1.5 cursor-pointer"
            >
              <Plus className="h-4 w-4 text-[#258653]" strokeWidth={2} />
              <span>Cruce manual</span>
            </button>

            {playoffStage && isRegularStageDone && !hasPlayoffMatches && (
              <button
                type="button"
                onClick={() => onOpenPublishPlayoffs(playoffStage.id)}
                className="min-h-[44px] px-4 rounded-xl bg-[#164734] hover:bg-[#258653] border border-[#258653] text-white text-xs font-bold inline-flex items-center gap-1.5 cursor-pointer"
              >
                <Trophy className="h-4 w-4" strokeWidth={2} />
                <span>Publicar Playoffs</span>
              </button>
            )}
          </div>
        )}
      </div>

      {confirmRegenerate && (
        <div className="p-4 rounded-2xl bg-red-950/30 border border-red-500/40 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
          <p className="text-xs text-red-200">
            Se eliminarán los cruces sin disputar actuales y se liberarán sus canchas asignadas para generar un nuevo sorteo.
          </p>
          <div className="flex items-center gap-2 shrink-0">
            <button
              type="button"
              onClick={() => setConfirmRegenerate(false)}
              className="min-h-[40px] px-3.5 rounded-xl border border-[#31343E] bg-[#22242B] text-xs font-semibold text-[#F2F3F5] cursor-pointer"
            >
              Cancelar
            </button>
            <button
              type="button"
              disabled={generateMutation.isPending}
              onClick={() => handleGenerateRandom(true)}
              className="min-h-[40px] px-4 rounded-xl bg-red-600 hover:bg-red-700 text-white text-xs font-bold cursor-pointer"
            >
              Confirmar regeneración
            </button>
          </div>
        </div>
      )}

      {rounds.length === 0 ? (
        <div className="rounded-2xl border border-[#31343E] bg-[#16181D] p-10 text-center space-y-2">
          <Calendar className="h-8 w-8 text-[#9497A1] mx-auto" strokeWidth={1.75} />
          <p className="text-sm font-semibold text-[#F2F3F5]">No hay partidos generados en esta fase</p>
          <p className="text-xs text-[#9497A1] max-w-md mx-auto">
            {activeStage?.stageType === 'knockout' && playoffStage?.id === activeStage.id
              ? 'Completá los partidos de la fase regular para pre-armar y publicar las llaves de Playoffs.'
              : 'Usá "Sortear fixture" para generar las fechas automáticamente o cargá cruces con "Cruce manual".'}
          </p>
        </div>
      ) : (
        <div className="space-y-5">
          {rounds.map(([roundNumber, roundMatches]) => {
            const label = roundMatches[0]?.roundLabel ?? `Fecha ${roundNumber}`
            const pendingSchedule = roundMatches.filter((m) => !m.isBye && m.status === 'unscheduled').length

            return (
              <section key={roundNumber} className="rounded-2xl border border-[#31343E] bg-[#16181D] overflow-hidden">
                <div className="px-5 py-3.5 bg-[#111215] border-b border-[#31343E] flex flex-wrap items-center justify-between gap-2">
                  <h3 className="text-sm font-headline font-bold text-[#F2F3F5]">{label}</h3>
                  {!isClosed && activeStage && pendingSchedule > 0 && (
                    <button
                      type="button"
                      onClick={() => onBatchScheduleRound(activeStage.id, roundNumber, label, pendingSchedule)}
                      className="min-h-[40px] px-3 rounded-lg bg-[#22242B] border border-[#31343E] hover:border-[#258653] text-xs font-semibold text-[#F2F3F5] inline-flex items-center gap-1.5 cursor-pointer"
                    >
                      <CalendarRange className="h-3.5 w-3.5 text-[#258653]" />
                      <span>Asignar jornada ({pendingSchedule})</span>
                    </button>
                  )}
                </div>

                <div className="divide-y divide-[#31343E]/60">
                  {roundMatches.map((match) => {
                    const homeLabel = match.homeTeamName ?? match.homePlaceholder ?? 'A definir'
                    const awayLabel = match.awayTeamName ?? match.awayPlaceholder ?? 'A definir'
                    const startParts = match.startTimeUtc ? utcIsoToComplexLocalParts(match.startTimeUtc) : null
                    const endParts = match.endTimeUtc ? utcIsoToComplexLocalParts(match.endTimeUtc) : null

                    if (match.isBye) {
                      return (
                        <div key={match.id} className="px-5 py-3 flex items-center justify-between text-xs text-[#9497A1]">
                          <div className="flex items-center gap-2">
                            {match.groupName && <span className="font-semibold text-[#A7B9A5]">{match.groupName}</span>}
                            <span className="font-bold text-[#F2F3F5]">{homeLabel}</span>
                          </div>
                          <span className="px-2 py-0.5 rounded bg-[#22242B] border border-[#31343E]">Fecha libre (BYE)</span>
                        </div>
                      )
                    }

                    const isFinished = match.status === 'completed' || match.status === 'walkover'
                    const canPlay = Boolean(match.homeTeamId && match.awayTeamId) && match.status !== 'cancelled'

                    return (
                      <div
                        key={match.id}
                        className="px-5 py-3.5 flex flex-col lg:flex-row lg:items-center justify-between gap-3"
                      >
                        <div className="space-y-1 min-w-0 flex-1">
                          <div className="flex flex-wrap items-center gap-2 text-[11px] text-[#9497A1]">
                            {match.groupName && (
                              <span className="px-1.5 py-0.5 rounded bg-[#164734]/50 text-[#A7B9A5] font-semibold">
                                {match.groupName}
                              </span>
                            )}
                            {match.legNumber === 2 && (
                              <span className="px-1.5 py-0.5 rounded bg-[#22242B] border border-[#31343E] font-semibold">
                                Vuelta
                              </span>
                            )}
                            <span
                              className={cn(
                                'px-1.5 py-0.5 rounded font-semibold border',
                                isFinished
                                  ? 'bg-[#258653]/20 text-[#4ADE80] border-[#258653]/40'
                                  : match.status === 'scheduled'
                                    ? 'bg-[#22242B] text-[#F2F3F5] border-[#258653]/50'
                                    : match.status === 'cancelled'
                                      ? 'bg-red-950/30 text-red-300 border-red-500/40'
                                      : 'bg-[#22242B] text-[#9497A1] border-[#31343E]'
                              )}
                            >
                              {MATCH_STATUS_LABELS[match.status]}
                            </span>
                            {match.courtName && startParts && endParts && (
                              <span className="font-mono text-[#A7B9A5]">
                                {match.courtName} · {formatShortDate(startParts.dateStr)} {startParts.timeStr}-{endParts.timeStr}
                              </span>
                            )}
                          </div>

                          <div className="flex items-center gap-3 text-sm">
                            <span
                              className={cn(
                                'font-bold truncate',
                                match.winnerTeamId && match.winnerTeamId === match.homeTeamId
                                  ? 'text-[#4ADE80]'
                                  : 'text-[#F2F3F5]'
                              )}
                            >
                              {homeLabel}
                            </span>

                            {isFinished ? (
                              <span className="px-2.5 py-0.5 rounded-lg bg-[#111215] border border-[#31343E] font-mono font-black text-[#F2F3F5] shrink-0">
                                {match.homeScore ?? 0} - {match.awayScore ?? 0}
                                {match.homePenaltyScore !== null && match.awayPenaltyScore !== null
                                  ? ` (${match.homePenaltyScore}-${match.awayPenaltyScore} pen.)`
                                  : ''}
                              </span>
                            ) : (
                              <span className="text-xs font-mono text-[#9497A1] shrink-0">vs</span>
                            )}

                            <span
                              className={cn(
                                'font-bold truncate',
                                match.winnerTeamId && match.winnerTeamId === match.awayTeamId
                                  ? 'text-[#4ADE80]'
                                  : 'text-[#F2F3F5]'
                              )}
                            >
                              {awayLabel}
                            </span>
                          </div>

                          {match.sets.length > 0 && (
                            <p className="text-xs font-mono text-[#9497A1]">
                              Sets:{' '}
                              {match.sets
                                .map((s) => `${s.homeGames}-${s.awayGames}`)
                                .join(' / ')}
                            </p>
                          )}
                        </div>

                        {!isClosed && activeStage && match.status !== 'cancelled' && (
                          <div className="flex flex-wrap items-center gap-1.5 shrink-0">
                            {!isFinished && (
                              <button
                                type="button"
                                onClick={() => onScheduleMatch(match)}
                                className="min-h-[40px] px-3 rounded-lg bg-[#22242B] border border-[#31343E] hover:border-[#258653] text-xs font-semibold text-[#F2F3F5] inline-flex items-center gap-1.5 cursor-pointer"
                              >
                                <Calendar className="h-3.5 w-3.5 text-[#258653]" />
                                <span>{match.bookingId ? 'Reprogramar' : 'Asignar cancha'}</span>
                              </button>
                            )}

                            {canPlay && (
                              <button
                                type="button"
                                onClick={() => onRecordResult(match, activeStage.stageType)}
                                className={cn(
                                  'min-h-[40px] px-3 rounded-lg text-xs font-bold inline-flex items-center gap-1.5 cursor-pointer transition-colors',
                                  isFinished
                                    ? 'bg-[#22242B] border border-[#31343E] hover:border-[#258653] text-[#F2F3F5]'
                                    : 'bg-[#258653] hover:bg-[#1E6E44] text-white'
                                )}
                              >
                                <Award className="h-3.5 w-3.5" />
                                <span>{isFinished ? 'Editar resultado' : 'Resultado'}</span>
                              </button>
                            )}

                            {!isFinished && (
                              <>
                                <button
                                  type="button"
                                  onClick={() => onOpenManualMatch(activeStage.id, match.roundNumber, match)}
                                  className="min-h-[40px] px-2.5 rounded-lg bg-[#22242B] border border-[#31343E] text-[#9497A1] hover:text-white cursor-pointer"
                                  aria-label="Editar cruce"
                                >
                                  <Pencil className="h-3.5 w-3.5" />
                                </button>
                                <button
                                  type="button"
                                  onClick={() => handleDeleteMatch(match.id)}
                                  className="min-h-[40px] px-2.5 rounded-lg bg-[#22242B] border border-[#31343E] text-[#9497A1] hover:text-red-400 cursor-pointer"
                                  aria-label="Eliminar cruce"
                                >
                                  <Trash2 className="h-3.5 w-3.5" />
                                </button>
                              </>
                            )}
                          </div>
                        )}
                      </div>
                    )
                  })}
                </div>
              </section>
            )
          })}
        </div>
      )}
    </div>
  )
}
