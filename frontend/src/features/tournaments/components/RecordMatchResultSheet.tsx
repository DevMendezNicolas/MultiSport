import React, { useState } from 'react'
import { AlertTriangle, Award, Plus, Trash2 } from 'lucide-react'
import { toast } from 'sonner'
import { Sheet, SheetBody, SheetFooter, SheetHeader } from '@/components/ui/sheet'
import { cn } from '@/lib/utils'
import { extractTournamentError } from '../api/tournamentsApi'
import { useRecordMatchResult } from '../hooks/useTournaments'
import type {
  MatchEventType,
  TournamentDetailResponse,
  TournamentMatchResponse,
  TournamentStageType,
  TournamentTeamResponse,
} from '../types'
import { EVENT_TYPE_LABELS, resolveAllowedEventTypes } from '../utils/tournamentLabels'

interface EditableSetRow {
  localKey: string
  homeGames: string
  awayGames: string
  homeTiebreak: string
  awayTiebreak: string
}

interface EditableEventRow {
  localKey: string
  teamId: string
  playerId: string
  eventType: MatchEventType
  quantity: number
  minute: string
  notes: string
}

interface RecordMatchResultSheetProps {
  isOpen: boolean
  tournament: TournamentDetailResponse
  stageType: TournamentStageType
  match: TournamentMatchResponse | null
  teams: TournamentTeamResponse[]
  onClose: () => void
}

const RecordMatchResultForm: React.FC<{
  tournament: TournamentDetailResponse
  stageType: TournamentStageType
  match: TournamentMatchResponse
  teams: TournamentTeamResponse[]
  onClose: () => void
}> = ({ tournament, stageType, match, teams, onClose }) => {
  const isSetsMode = tournament.scoringMode === 'sets_games'
  const isKnockout = stageType === 'knockout'
  const homeTeam = teams.find((t) => t.id === match.homeTeamId)
  const awayTeam = teams.find((t) => t.id === match.awayTeamId)
  const homePlayers = homeTeam?.players.filter((p) => p.isActive) ?? []
  const awayPlayers = awayTeam?.players.filter((p) => p.isActive) ?? []

  const [isWalkover, setIsWalkover] = useState(match.status === 'walkover')
  const [walkoverWinnerSide, setWalkoverWinnerSide] = useState<'home' | 'away'>(
    match.walkoverWinnerSide === 'away' ? 'away' : 'home'
  )
  const [homeScore, setHomeScore] = useState<string>(
    match.homeScore !== null ? String(match.homeScore) : '0'
  )
  const [awayScore, setAwayScore] = useState<string>(
    match.awayScore !== null ? String(match.awayScore) : '0'
  )
  const [showPenalties, setShowPenalties] = useState<boolean>(
    match.homePenaltyScore !== null || match.awayPenaltyScore !== null
  )
  const [homePenaltyScore, setHomePenaltyScore] = useState<string>(
    match.homePenaltyScore !== null ? String(match.homePenaltyScore) : ''
  )
  const [awayPenaltyScore, setAwayPenaltyScore] = useState<string>(
    match.awayPenaltyScore !== null ? String(match.awayPenaltyScore) : ''
  )

  const [sets, setSets] = useState<EditableSetRow[]>(() => {
    if (match.sets.length > 0) {
      return match.sets.map((s) => ({
        localKey: s.id,
        homeGames: String(s.homeGames),
        awayGames: String(s.awayGames),
        homeTiebreak: s.homeTiebreakPoints !== null ? String(s.homeTiebreakPoints) : '',
        awayTiebreak: s.awayTiebreakPoints !== null ? String(s.awayTiebreakPoints) : '',
      }))
    }
    return [
      { localKey: crypto.randomUUID(), homeGames: '6', awayGames: '4', homeTiebreak: '', awayTiebreak: '' },
      { localKey: crypto.randomUUID(), homeGames: '6', awayGames: '3', homeTiebreak: '', awayTiebreak: '' },
    ]
  })

  const [events, setEvents] = useState<EditableEventRow[]>(() =>
    match.events.map((e) => ({
      localKey: e.id,
      teamId: e.teamId,
      playerId: e.playerId,
      eventType: e.eventType,
      quantity: e.quantity,
      minute: e.minute !== null ? String(e.minute) : '',
      notes: e.notes ?? '',
    }))
  )

  const [notes, setNotes] = useState(match.notes ?? '')
  const [suspendedOverridePrompt, setSuspendedOverridePrompt] = useState<string[] | null>(null)
  const [errorMessage, setErrorMessage] = useState<string | null>(null)

  const recordMutation = useRecordMatchResult(tournament.id)

  const allowedEventTypes = resolveAllowedEventTypes(tournament)
  const defaultEventType: MatchEventType | null = allowedEventTypes[0] ?? null

  const handleAddSet = () => {
    setSets((prev) => [
      ...prev,
      { localKey: crypto.randomUUID(), homeGames: '0', awayGames: '0', homeTiebreak: '', awayTiebreak: '' },
    ])
  }

  const handleAddEvent = (teamId: string) => {
    if (!defaultEventType) {
      toast.error(`No hay incidencias estadísticas habilitadas para ${tournament.sportName}.`)
      return
    }
    const roster = teamId === match.homeTeamId ? homePlayers : awayPlayers
    if (roster.length === 0) {
      toast.error('El equipo no tiene jugadores habilitados cargados en su lista de buena fe.')
      return
    }
    setEvents((prev) => [
      ...prev,
      {
        localKey: crypto.randomUUID(),
        teamId,
        playerId: roster[0].id,
        eventType: defaultEventType,
        quantity: 1,
        minute: '',
        notes: '',
      },
    ])
  }

  const submitResult = async (confirmOverride: boolean) => {
    setErrorMessage(null)
    setSuspendedOverridePrompt(null)

    const payload = {
      isWalkover,
      walkoverWinnerSide: isWalkover ? walkoverWinnerSide : null,
      homeScore: isWalkover || isSetsMode ? null : Math.max(0, Number(homeScore) || 0),
      awayScore: isWalkover || isSetsMode ? null : Math.max(0, Number(awayScore) || 0),
      homePenaltyScore:
        !isWalkover && isKnockout && showPenalties && homePenaltyScore.trim() !== ''
          ? Math.max(0, Number(homePenaltyScore))
          : null,
      awayPenaltyScore:
        !isWalkover && isKnockout && showPenalties && awayPenaltyScore.trim() !== ''
          ? Math.max(0, Number(awayPenaltyScore))
          : null,
      sets:
        !isWalkover && isSetsMode
          ? sets.map((s, idx) => ({
              setNumber: idx + 1,
              homeGames: Math.max(0, Number(s.homeGames) || 0),
              awayGames: Math.max(0, Number(s.awayGames) || 0),
              homeTiebreakPoints: s.homeTiebreak.trim() !== '' ? Number(s.homeTiebreak) : null,
              awayTiebreakPoints: s.awayTiebreak.trim() !== '' ? Number(s.awayTiebreak) : null,
            }))
          : null,
      events: events.map((ev) => ({
        teamId: ev.teamId,
        playerId: ev.playerId,
        eventType: ev.eventType,
        quantity: Math.max(1, ev.quantity),
        minute: ev.minute.trim() !== '' ? Number(ev.minute) : null,
        notes: ev.notes.trim() || null,
      })),
      confirmSuspendedPlayersOverride: confirmOverride,
      notes: notes.trim() || null,
    }

    try {
      await recordMutation.mutateAsync({ matchId: match.id, payload })
      toast.success('Resultado guardado. Tablas, estadísticas y llaves actualizadas.')
      onClose()
    } catch (error) {
      const parsed = extractTournamentError(error, 'No se pudo registrar el resultado.')
      if (parsed.requiresSuspendedOverride) {
        setSuspendedOverridePrompt(parsed.suspendedPlayers)
        return
      }
      if (parsed.message.toLowerCase().includes('penales')) {
        setShowPenalties(true)
      }
      setErrorMessage(parsed.message)
    }
  }

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    await submitResult(false)
  }

  const getRosterForTeam = (teamId: string) =>
    teamId === match.homeTeamId ? homePlayers : awayPlayers

  return (
    <form onSubmit={handleSubmit} className="flex flex-col h-full">
      <SheetHeader onClose={onClose}>
        <div className="flex items-center gap-3">
          <div className="h-10 w-10 rounded-xl bg-[#22242B] border border-[#31343E] flex items-center justify-center text-[#258653]">
            <Award className="h-5 w-5" strokeWidth={1.75} />
          </div>
          <div className="min-w-0">
            <h2 className="text-lg font-headline font-bold text-[#F2F3F5] truncate">
              Cargar Resultado
            </h2>
            <p className="text-xs text-[#9497A1] truncate">
              {match.roundLabel ?? `Fecha ${match.roundNumber}`} · {homeTeam?.name ?? 'Local'} vs {awayTeam?.name ?? 'Visitante'}
            </p>
          </div>
        </div>
      </SheetHeader>

      <SheetBody className="space-y-5">
        {errorMessage && (
          <div className="p-3.5 rounded-xl bg-red-950/30 border border-red-500/40 text-xs text-red-300 font-medium">
            {errorMessage}
          </div>
        )}

        {suspendedOverridePrompt && (
          <div className="p-4 rounded-xl bg-red-950/35 border border-red-500/50 space-y-3">
            <div className="flex items-start gap-2 text-xs text-red-200">
              <AlertTriangle className="h-4 w-4 text-red-400 shrink-0 mt-0.5" />
              <div>
                <p className="font-bold text-red-300">Jugador(es) con suspensión activa</p>
                <p className="mt-1">
                  {suspendedOverridePrompt.join(', ')} tiene(n) fechas de suspensión pendientes. ¿Confirmás registrar
                  estos eventos de todas formas (override administrativo)?
                </p>
              </div>
            </div>
            <div className="flex items-center justify-end gap-2">
              <button
                type="button"
                onClick={() => setSuspendedOverridePrompt(null)}
                className="min-h-[40px] px-3 rounded-lg border border-[#31343E] bg-[#22242B] text-xs font-semibold text-[#F2F3F5] cursor-pointer"
              >
                Revisar planilla
              </button>
              <button
                type="button"
                disabled={recordMutation.isPending}
                onClick={() => submitResult(true)}
                className="min-h-[40px] px-3.5 rounded-lg bg-red-600 hover:bg-red-700 text-white text-xs font-bold cursor-pointer"
              >
                Confirmar con override
              </button>
            </div>
          </div>
        )}

        <label className="flex items-center gap-2.5 p-3 rounded-xl bg-[#22242B] border border-[#31343E] text-sm font-medium text-[#F2F3F5] cursor-pointer">
          <input
            type="checkbox"
            checked={isWalkover}
            onChange={(e) => setIsWalkover(e.target.checked)}
            className="h-4 w-4 accent-[#258653] cursor-pointer"
          />
          <span>Cerrar partido por Walkover (W.O. / inasistencia)</span>
        </label>

        {isWalkover ? (
          <div className="grid grid-cols-2 gap-3">
            <button
              type="button"
              onClick={() => setWalkoverWinnerSide('home')}
              className={cn(
                'min-h-[52px] p-3 rounded-xl border text-sm font-bold transition-colors cursor-pointer',
                walkoverWinnerSide === 'home'
                  ? 'border-[#258653] bg-[#258653]/20 text-white'
                  : 'border-[#31343E] bg-[#22242B] text-[#9497A1]'
              )}
            >
              Gana {homeTeam?.name ?? 'Local'}
            </button>
            <button
              type="button"
              onClick={() => setWalkoverWinnerSide('away')}
              className={cn(
                'min-h-[52px] p-3 rounded-xl border text-sm font-bold transition-colors cursor-pointer',
                walkoverWinnerSide === 'away'
                  ? 'border-[#258653] bg-[#258653]/20 text-white'
                  : 'border-[#31343E] bg-[#22242B] text-[#9497A1]'
              )}
            >
              Gana {awayTeam?.name ?? 'Visitante'}
            </button>
          </div>
        ) : isSetsMode ? (
          <div className="space-y-3">
            <div className="flex items-center justify-between">
              <span className="text-sm font-bold text-[#F2F3F5]">Parciales por Set</span>
              <button
                type="button"
                onClick={handleAddSet}
                className="min-h-[40px] px-3 rounded-lg bg-[#22242B] border border-[#31343E] hover:border-[#258653] text-xs font-bold text-[#F2F3F5] inline-flex items-center gap-1 cursor-pointer"
              >
                <Plus className="h-3.5 w-3.5" />
                <span>Agregar set</span>
              </button>
            </div>

            <div className="grid grid-cols-12 gap-2 text-[11px] font-semibold text-[#9497A1] px-1">
              <span className="col-span-2">Set</span>
              <span className="col-span-3 truncate text-center">{homeTeam?.name ?? 'Local'}</span>
              <span className="col-span-3 truncate text-center">{awayTeam?.name ?? 'Visitante'}</span>
              <span className="col-span-3 text-center">Tiebreak</span>
              <span className="col-span-1" />
            </div>

            {sets.map((s, idx) => (
              <div key={s.localKey} className="grid grid-cols-12 gap-2 items-center">
                <span className="col-span-2 text-xs font-mono font-bold text-[#9497A1] pl-1">
                  Set {idx + 1}
                </span>
                <input
                  type="number"
                  min={0}
                  value={s.homeGames}
                  onChange={(e) =>
                    setSets((prev) =>
                      prev.map((row) => (row.localKey === s.localKey ? { ...row, homeGames: e.target.value } : row))
                    )
                  }
                  className="col-span-3 text-center font-mono text-base font-bold rounded-xl border border-[#31343E] bg-[#22242B] py-2 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
                />
                <input
                  type="number"
                  min={0}
                  value={s.awayGames}
                  onChange={(e) =>
                    setSets((prev) =>
                      prev.map((row) => (row.localKey === s.localKey ? { ...row, awayGames: e.target.value } : row))
                    )
                  }
                  className="col-span-3 text-center font-mono text-base font-bold rounded-xl border border-[#31343E] bg-[#22242B] py-2 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
                />
                <div className="col-span-3 flex items-center gap-1">
                  <input
                    type="number"
                    min={0}
                    placeholder="-"
                    value={s.homeTiebreak}
                    onChange={(e) =>
                      setSets((prev) =>
                        prev.map((row) => (row.localKey === s.localKey ? { ...row, homeTiebreak: e.target.value } : row))
                      )
                    }
                    className="w-full text-center font-mono text-base sm:text-xs rounded-lg border border-[#31343E] bg-[#22242B] py-2 text-[#F2F3F5] outline-hidden"
                  />
                  <span className="text-[#9497A1]">-</span>
                  <input
                    type="number"
                    min={0}
                    placeholder="-"
                    value={s.awayTiebreak}
                    onChange={(e) =>
                      setSets((prev) =>
                        prev.map((row) => (row.localKey === s.localKey ? { ...row, awayTiebreak: e.target.value } : row))
                      )
                    }
                    className="w-full text-center font-mono text-base sm:text-xs rounded-lg border border-[#31343E] bg-[#22242B] py-2 text-[#F2F3F5] outline-hidden"
                  />
                </div>
                <button
                  type="button"
                  disabled={sets.length <= 1}
                  onClick={() => setSets((prev) => prev.filter((row) => row.localKey !== s.localKey))}
                  className="col-span-1 flex justify-center text-[#9497A1] hover:text-red-400 disabled:opacity-30 cursor-pointer"
                  aria-label="Eliminar set"
                >
                  <Trash2 className="h-4 w-4" />
                </button>
              </div>
            ))}
          </div>
        ) : (
          <div className="space-y-3">
            <div className="grid grid-cols-2 gap-4 p-4 rounded-xl bg-[#22242B] border border-[#31343E]">
              <div className="space-y-1.5 text-center">
                <label className="block text-xs font-bold text-[#F2F3F5] truncate">
                  {homeTeam?.name ?? 'Local'}
                </label>
                <input
                  type="number"
                  min={0}
                  required
                  value={homeScore}
                  onChange={(e) => setHomeScore(e.target.value)}
                  className="w-full text-center text-3xl font-mono font-black rounded-xl border border-[#31343E] bg-[#17181C] py-3 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
                />
              </div>
              <div className="space-y-1.5 text-center">
                <label className="block text-xs font-bold text-[#F2F3F5] truncate">
                  {awayTeam?.name ?? 'Visitante'}
                </label>
                <input
                  type="number"
                  min={0}
                  required
                  value={awayScore}
                  onChange={(e) => setAwayScore(e.target.value)}
                  className="w-full text-center text-3xl font-mono font-black rounded-xl border border-[#31343E] bg-[#17181C] py-3 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
                />
              </div>
            </div>

            {isKnockout && (
              <div className="space-y-2.5">
                <label className="inline-flex items-center gap-2 text-xs font-semibold text-[#9497A1] cursor-pointer">
                  <input
                    type="checkbox"
                    checked={showPenalties}
                    onChange={(e) => setShowPenalties(e.target.checked)}
                    className="h-4 w-4 accent-[#258653] cursor-pointer"
                  />
                  <span>Registrar definición por penales</span>
                </label>
                {showPenalties && (
                  <div className="grid grid-cols-2 gap-4 p-3 rounded-xl bg-[#22242B] border border-[#31343E]">
                    <div>
                      <label className="block text-[11px] text-[#9497A1] mb-1 text-center">
                        Penales {homeTeam?.name ?? 'Local'}
                      </label>
                      <input
                        type="number"
                        min={0}
                        value={homePenaltyScore}
                        onChange={(e) => setHomePenaltyScore(e.target.value)}
                        className="w-full text-center text-lg font-mono font-bold rounded-lg border border-[#31343E] bg-[#17181C] py-2 text-[#F2F3F5] outline-hidden"
                      />
                    </div>
                    <div>
                      <label className="block text-[11px] text-[#9497A1] mb-1 text-center">
                        Penales {awayTeam?.name ?? 'Visitante'}
                      </label>
                      <input
                        type="number"
                        min={0}
                        value={awayPenaltyScore}
                        onChange={(e) => setAwayPenaltyScore(e.target.value)}
                        className="w-full text-center text-lg font-mono font-bold rounded-lg border border-[#31343E] bg-[#17181C] py-2 text-[#F2F3F5] outline-hidden"
                      />
                    </div>
                  </div>
                )}
              </div>
            )}
          </div>
        )}

        {/* Eventos de jugadores (goleadores / tarjetas / sanciones) */}
        <div className="space-y-3 pt-4 border-t border-[#31343E]">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div>
              <h3 className="text-sm font-bold text-[#F2F3F5]">Incidencias por Jugador</h3>
              <p className="text-xs text-[#9497A1]">
                Actualiza tabla de goleadores y sanciones automáticas.
              </p>
            </div>
            <div className="flex items-center gap-2">
              {match.homeTeamId && allowedEventTypes.length > 0 && (
                <button
                  type="button"
                  onClick={() => handleAddEvent(match.homeTeamId!)}
                  className="min-h-[40px] px-3 rounded-lg bg-[#22242B] border border-[#31343E] hover:border-[#258653] text-xs font-semibold text-[#F2F3F5] inline-flex items-center gap-1 cursor-pointer"
                >
                  <Plus className="h-3.5 w-3.5 text-[#258653]" />
                  <span className="max-w-[110px] truncate">{homeTeam?.name ?? 'Local'}</span>
                </button>
              )}
              {match.awayTeamId && allowedEventTypes.length > 0 && (
                <button
                  type="button"
                  onClick={() => handleAddEvent(match.awayTeamId!)}
                  className="min-h-[40px] px-3 rounded-lg bg-[#22242B] border border-[#31343E] hover:border-[#258653] text-xs font-semibold text-[#F2F3F5] inline-flex items-center gap-1 cursor-pointer"
                >
                  <Plus className="h-3.5 w-3.5 text-[#258653]" />
                  <span className="max-w-[110px] truncate">{awayTeam?.name ?? 'Visitante'}</span>
                </button>
              )}
            </div>
          </div>

          {events.length === 0 ? (
            <p className="text-xs text-[#9497A1] bg-[#22242B]/60 border border-[#31343E] rounded-xl p-3">
              {allowedEventTypes.length === 0
                ? `Este deporte (${tournament.sportName}) no tiene incidencias estadísticas individuales configuradas.`
                : 'Sin eventos individuales cargados para este partido.'}
            </p>
          ) : (
            <div className="space-y-2">
              {events.map((ev) => {
                const roster = getRosterForTeam(ev.teamId)
                const selectedPlayer = roster.find((p) => p.id === ev.playerId)
                const isLegacyUnsupportedEvent = !allowedEventTypes.includes(ev.eventType)
                return (
                  <div
                    key={ev.localKey}
                    className={cn(
                      'p-2.5 rounded-xl border grid grid-cols-1 sm:grid-cols-12 gap-2 items-center',
                      selectedPlayer?.isSuspended || isLegacyUnsupportedEvent
                        ? 'bg-red-950/20 border-red-500/40'
                        : 'bg-[#22242B] border-[#31343E]'
                    )}
                  >
                    <select
                      value={ev.playerId}
                      onChange={(e) =>
                        setEvents((prev) =>
                          prev.map((row) => (row.localKey === ev.localKey ? { ...row, playerId: e.target.value } : row))
                        )
                      }
                      className="sm:col-span-5 text-base sm:text-xs rounded-lg border border-[#31343E] bg-[#17181C] px-2.5 py-2 text-[#F2F3F5] outline-hidden"
                    >
                      {roster.map((p) => (
                        <option key={p.id} value={p.id}>
                          {p.jerseyNumber !== null ? `#${p.jerseyNumber} ` : ''}
                          {p.fullName}
                          {p.isSuspended ? ' (SUSPENDIDO)' : ''}
                        </option>
                      ))}
                    </select>
                    <select
                      value={ev.eventType}
                      onChange={(e) =>
                        setEvents((prev) =>
                          prev.map((row) =>
                            row.localKey === ev.localKey
                              ? { ...row, eventType: e.target.value as MatchEventType }
                              : row
                          )
                        )
                      }
                      className="sm:col-span-4 text-base sm:text-xs rounded-lg border border-[#31343E] bg-[#17181C] px-2.5 py-2 text-[#F2F3F5] outline-hidden"
                    >
                      {isLegacyUnsupportedEvent && (
                        <option value={ev.eventType} disabled>
                          {EVENT_TYPE_LABELS[ev.eventType]} (histórico no válido)
                        </option>
                      )}
                      {allowedEventTypes.map((key) => (
                        <option key={key} value={key}>
                          {EVENT_TYPE_LABELS[key]}
                        </option>
                      ))}
                    </select>
                    <input
                      type="number"
                      min={1}
                      max={99}
                      value={ev.quantity}
                      onChange={(e) =>
                        setEvents((prev) =>
                          prev.map((row) =>
                            row.localKey === ev.localKey
                              ? { ...row, quantity: Math.max(1, Number(e.target.value) || 1) }
                              : row
                          )
                        )
                      }
                      className="sm:col-span-2 text-center font-mono text-base sm:text-xs rounded-lg border border-[#31343E] bg-[#17181C] py-2 text-[#F2F3F5] outline-hidden"
                      title="Cantidad"
                    />
                    <button
                      type="button"
                      onClick={() => setEvents((prev) => prev.filter((row) => row.localKey !== ev.localKey))}
                      className="sm:col-span-1 flex justify-center text-[#9497A1] hover:text-red-400 cursor-pointer"
                      aria-label="Eliminar incidencia"
                    >
                      <Trash2 className="h-4 w-4" />
                    </button>
                  </div>
                )
              })}
            </div>
          )}
        </div>

        <div>
          <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Observaciones del partido</label>
          <textarea
            rows={2}
            value={notes}
            onChange={(e) => setNotes(e.target.value)}
            placeholder="Informe arbitral, motivo de walkover..."
            className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] p-3 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
          />
        </div>
      </SheetBody>

      <SheetFooter>
        <button
          type="button"
          onClick={onClose}
          disabled={recordMutation.isPending}
          className="min-h-[44px] px-4 rounded-xl border border-[#31343E] bg-[#22242B] text-xs font-bold text-[#9497A1] hover:text-white cursor-pointer"
        >
          Cancelar
        </button>
        <button
          type="submit"
          disabled={recordMutation.isPending}
          className="min-h-[44px] px-6 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-xs font-bold disabled:opacity-50 cursor-pointer"
        >
          {recordMutation.isPending ? 'Guardando...' : 'Guardar resultado'}
        </button>
      </SheetFooter>
    </form>
  )
}

export const RecordMatchResultSheet: React.FC<RecordMatchResultSheetProps> = ({
  isOpen,
  tournament,
  stageType,
  match,
  teams,
  onClose,
}) => (
  <Sheet isOpen={isOpen} onClose={onClose} side="right" className="lg:max-w-2xl">
    {isOpen && match && (
      <RecordMatchResultForm
        key={`${match.id}-${match.completedAtUtc ?? 'pending'}`}
        tournament={tournament}
        stageType={stageType}
        match={match}
        teams={teams}
        onClose={onClose}
      />
    )}
  </Sheet>
)
