import React, { useState } from 'react'
import { useNavigate, useParams, useSearchParams } from 'react-router-dom'
import {
  ArrowLeft,
  Ban,
  BarChart3,
  Calendar,
  DollarSign,
  Settings,
  Trophy,
  Users,
} from 'lucide-react'
import { toast } from 'sonner'
import { NumericInput } from '@/components/ui/numeric-input'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import { extractTournamentError } from '../api/tournamentsApi'
import {
  useCancelTournament,
  useTournamentDetail,
  useTournamentFixture,
  useTournamentLedger,
  useTournamentStandings,
  useTournamentStats,
  useTournamentTeams,
  useUpdateTournament,
} from '../hooks/useTournaments'
import type {
  ChargeConcept,
  TeamAccountSummaryResponse,
  TournamentDetailResponse,
  TournamentMatchResponse,
  TournamentStageType,
  TournamentTeamResponse,
} from '../types'
import {
  DURATION_OPTIONS,
  FORMAT_LABELS,
  formatShortDate,
  TOURNAMENT_STATUS_LABELS,
} from '../utils/tournamentLabels'
import { BatchScheduleRoundSheet } from '../components/BatchScheduleRoundSheet'
import { FixtureTab } from '../components/FixtureTab'
import { ManualMatchSheet } from '../components/ManualMatchSheet'
import { PublishPlayoffsSheet } from '../components/PublishPlayoffsSheet'
import { RecordMatchResultSheet } from '../components/RecordMatchResultSheet'
import { ScheduleMatchSheet } from '../components/ScheduleMatchSheet'
import { StandingsAndBracketTab } from '../components/StandingsAndBracketTab'
import { StatsAndSuspensionsTab } from '../components/StatsAndSuspensionsTab'
import { TeamRosterSheet, type TeamSheetMode } from '../components/TeamRosterSheet'
import { TeamsTab } from '../components/TeamsTab'
import { TournamentCashTab } from '../components/TournamentCashTab'
import { TournamentPaymentSheet } from '../components/TournamentPaymentSheet'

type DetailTabKey = 'teams' | 'fixture' | 'standings' | 'stats' | 'cash' | 'settings'

const VALID_TABS: DetailTabKey[] = ['teams', 'fixture', 'standings', 'stats', 'cash', 'settings']

const TournamentSettingsForm: React.FC<{ tournament: TournamentDetailResponse }> = ({ tournament }) => {
  const [name, setName] = useState(tournament.name)
  const [description, setDescription] = useState(tournament.description ?? '')
  const [startDate, setStartDate] = useState(tournament.startDate)
  const [endDate, setEndDate] = useState(tournament.endDate ?? '')
  const [matchDurationMinutes, setMatchDurationMinutes] = useState(tournament.matchDurationMinutes)
  const [minPlayersPerTeam, setMinPlayersPerTeam] = useState(tournament.minPlayersPerTeam)
  const [maxPlayersPerTeam, setMaxPlayersPerTeam] = useState(tournament.maxPlayersPerTeam)
  const [pointsWin, setPointsWin] = useState(tournament.pointsWin)
  const [pointsDraw, setPointsDraw] = useState(tournament.pointsDraw)
  const [pointsLoss, setPointsLoss] = useState(tournament.pointsLoss)
  const [yellowCardsForSuspension, setYellowCardsForSuspension] = useState(
    tournament.yellowCardsForSuspension
  )
  const [resetYellowCardsOnPlayoffs, setResetYellowCardsOnPlayoffs] = useState(
    tournament.resetYellowCardsOnPlayoffs
  )
  const [registrationFeePerTeam, setRegistrationFeePerTeam] = useState(
    tournament.registrationFeePerTeam
  )
  const [matchFeePerTeam, setMatchFeePerTeam] = useState(tournament.matchFeePerTeam)

  const [showCancelConfirm, setShowCancelConfirm] = useState(false)
  const [cancelReason, setCancelReason] = useState('')

  const updateMutation = useUpdateTournament(tournament.id)
  const cancelMutation = useCancelTournament(tournament.id)
  const isClosed = tournament.status === 'completed' || tournament.status === 'cancelled'
  const isSets = tournament.scoringMode === 'sets_games'

  const handleSave = async (e: React.FormEvent) => {
    e.preventDefault()
    try {
      await updateMutation.mutateAsync({
        name: name.trim(),
        description: description.trim() || null,
        startDate,
        endDate: endDate || null,
        matchDurationMinutes,
        minPlayersPerTeam,
        maxPlayersPerTeam,
        pointsWin,
        pointsDraw: isSets ? 0 : pointsDraw,
        pointsLoss,
        setsToWin: tournament.setsToWin,
        yellowCardsForSuspension,
        resetYellowCardsOnPlayoffs,
        registrationFeePerTeam,
        matchFeePerTeam,
      })
      toast.success('Configuración del torneo actualizada.')
    } catch (error) {
      toast.error(extractTournamentError(error, 'No se pudo actualizar la configuración.').message)
    }
  }

  const handleCancelTournament = async () => {
    if (!cancelReason.trim()) {
      toast.error('Indicá el motivo de cancelación del torneo.')
      return
    }
    try {
      await cancelMutation.mutateAsync({ reason: cancelReason.trim() })
      toast.success('Torneo cancelado y reservas futuras liberadas.')
      setShowCancelConfirm(false)
    } catch (error) {
      toast.error(extractTournamentError(error, 'No se pudo cancelar el torneo.').message)
    }
  }

  return (
    <div className="space-y-6 max-w-3xl">
      <form onSubmit={handleSave} className="rounded-2xl border border-[#31343E] bg-[#16181D] p-6 space-y-4">
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
          <div className="sm:col-span-2">
            <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Nombre</label>
            <input
              type="text"
              required
              disabled={isClosed}
              value={name}
              onChange={(e) => setName(e.target.value)}
              className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] disabled:opacity-60"
            />
          </div>
          <div>
            <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Inicio</label>
            <input
              type="date"
              disabled={isClosed}
              value={startDate}
              onChange={(e) => setStartDate(e.target.value)}
              className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] disabled:opacity-60"
            />
          </div>
          <div>
            <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Fin estimado</label>
            <input
              type="date"
              disabled={isClosed}
              value={endDate}
              onChange={(e) => setEndDate(e.target.value)}
              className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] disabled:opacity-60"
            />
          </div>
          <div>
            <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Duración estándar</label>
            <select
              disabled={isClosed}
              value={matchDurationMinutes}
              onChange={(e) => setMatchDurationMinutes(Number(e.target.value))}
              className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] disabled:opacity-60"
            >
              {DURATION_OPTIONS.map((m) => (
                <option key={m} value={m}>
                  {m} min
                </option>
              ))}
            </select>
          </div>
          <div>
            <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">
              Amarillas para suspensión
            </label>
            <input
              type="number"
              min={0}
              max={20}
              disabled={isClosed}
              value={yellowCardsForSuspension}
              onChange={(e) => setYellowCardsForSuspension(Math.max(0, Number(e.target.value) || 0))}
              className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] disabled:opacity-60"
            />
          </div>
          <div>
            <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Mín. jugadores</label>
            <input
              type="number"
              min={1}
              max={50}
              disabled={isClosed}
              value={minPlayersPerTeam}
              onChange={(e) => setMinPlayersPerTeam(Math.max(1, Number(e.target.value) || 1))}
              className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] disabled:opacity-60"
            />
          </div>
          <div>
            <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Máx. jugadores</label>
            <input
              type="number"
              min={minPlayersPerTeam}
              max={50}
              disabled={isClosed}
              value={maxPlayersPerTeam}
              onChange={(e) => setMaxPlayersPerTeam(Math.max(1, Number(e.target.value) || 1))}
              className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] disabled:opacity-60"
            />
          </div>
          <div>
            <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Inscripción por equipo</label>
            <NumericInput
              min={0}
              allowZero
              disabled={isClosed}
              value={registrationFeePerTeam}
              onChange={(val) => setRegistrationFeePerTeam(Math.max(0, val))}
              className="w-full text-base sm:text-sm font-mono font-bold rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] disabled:opacity-60"
            />
          </div>
          <div>
            <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Canon partido por equipo</label>
            <NumericInput
              min={0}
              allowZero
              disabled={isClosed}
              value={matchFeePerTeam}
              onChange={(val) => setMatchFeePerTeam(Math.max(0, val))}
              className="w-full text-base sm:text-sm font-mono font-bold rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] disabled:opacity-60"
            />
          </div>
        </div>

        <div className="grid grid-cols-3 gap-3">
          <div>
            <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Pts. victoria</label>
            <input
              type="number"
              disabled={isClosed}
              value={pointsWin}
              onChange={(e) => setPointsWin(Number(e.target.value) || 0)}
              className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3 py-2 text-[#F2F3F5] disabled:opacity-60"
            />
          </div>
          {!isSets && (
            <div>
              <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Pts. empate</label>
              <input
                type="number"
                disabled={isClosed}
                value={pointsDraw}
                onChange={(e) => setPointsDraw(Number(e.target.value) || 0)}
                className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3 py-2 text-[#F2F3F5] disabled:opacity-60"
              />
            </div>
          )}
          <div>
            <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Pts. derrota</label>
            <input
              type="number"
              disabled={isClosed}
              value={pointsLoss}
              onChange={(e) => setPointsLoss(Number(e.target.value) || 0)}
              className="w-full text-base sm:text-sm font-mono rounded-xl border border-[#31343E] bg-[#22242B] px-3 py-2 text-[#F2F3F5] disabled:opacity-60"
            />
          </div>
        </div>

        {tournament.format !== 'league' && (
          <label className="flex items-center gap-2.5 text-sm text-[#F2F3F5] cursor-pointer">
            <input
              type="checkbox"
              disabled={isClosed}
              checked={resetYellowCardsOnPlayoffs}
              onChange={(e) => setResetYellowCardsOnPlayoffs(e.target.checked)}
              className="h-4 w-4 accent-[#258653]"
            />
            <span>Limpiar amarillas acumuladas al iniciar Playoffs</span>
          </label>
        )}

        <div>
          <label className="block text-xs font-semibold text-[#9497A1] mb-1.5">Descripción</label>
          <textarea
            rows={2}
            disabled={isClosed}
            value={description}
            onChange={(e) => setDescription(e.target.value)}
            className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] p-3 text-[#F2F3F5] disabled:opacity-60"
          />
        </div>

        {!isClosed && (
          <div className="flex justify-end pt-2">
            <button
              type="submit"
              disabled={updateMutation.isPending}
              className="min-h-[44px] px-5 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-xs font-bold disabled:opacity-50 cursor-pointer"
            >
              {updateMutation.isPending ? 'Guardando...' : 'Guardar cambios'}
            </button>
          </div>
        )}
      </form>

      {!isClosed && (
        <div className="rounded-2xl border border-red-500/40 bg-red-950/20 p-5 space-y-3">
          {!showCancelConfirm ? (
            <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
              <div>
                <h3 className="text-sm font-bold text-red-300">Cancelar torneo</h3>
                <p className="text-xs text-[#9497A1] mt-0.5">
                  Liberará automáticamente todas las reservas futuras asociadas en el calendario diario.
                </p>
              </div>
              <button
                type="button"
                onClick={() => setShowCancelConfirm(true)}
                className="min-h-[44px] px-4 rounded-xl bg-red-600 hover:bg-red-700 text-white text-xs font-bold inline-flex items-center gap-1.5 cursor-pointer shrink-0"
              >
                <Ban className="h-4 w-4" />
                <span>Cancelar torneo</span>
              </button>
            </div>
          ) : (
            <div className="space-y-3">
              <p className="text-xs text-red-200 font-medium">
                Confirmá la cancelación de <strong>{tournament.name}</strong> indicando el motivo:
              </p>
              <input
                type="text"
                value={cancelReason}
                onChange={(e) => setCancelReason(e.target.value)}
                placeholder="Ej: Falta de cupo mínimo / suspensión climática"
                className="w-full text-base sm:text-sm rounded-xl border border-red-500/40 bg-[#17181C] px-3.5 py-2 text-[#F2F3F5] outline-hidden"
              />
              <div className="flex items-center justify-end gap-2">
                <button
                  type="button"
                  onClick={() => setShowCancelConfirm(false)}
                  className="min-h-[40px] px-3.5 rounded-lg border border-[#31343E] bg-[#22242B] text-xs font-semibold text-[#F2F3F5] cursor-pointer"
                >
                  Volver
                </button>
                <button
                  type="button"
                  disabled={cancelMutation.isPending}
                  onClick={handleCancelTournament}
                  className="min-h-[40px] px-4 rounded-lg bg-red-600 hover:bg-red-700 text-white text-xs font-bold cursor-pointer"
                >
                  {cancelMutation.isPending ? 'Cancelando...' : 'Confirmar cancelación'}
                </button>
              </div>
            </div>
          )}
        </div>
      )}
    </div>
  )
}

export const TournamentDetailPage: React.FC = () => {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const [searchParams, setSearchParams] = useSearchParams()

  const rawTab = searchParams.get('tab') as DetailTabKey | null
  const activeTab: DetailTabKey = rawTab && VALID_TABS.includes(rawTab) ? rawTab : 'fixture'

  const setActiveTab = (tab: DetailTabKey) => {
    setSearchParams({ tab })
  }

  const { data: tournament, isLoading: loadingDetail, isError } = useTournamentDetail(id)
  const { data: teams = [], isLoading: loadingTeams } = useTournamentTeams(id)
  const { data: fixture, isLoading: loadingFixture } = useTournamentFixture(id)
  const { data: standings, isLoading: loadingStandings } = useTournamentStandings(id)
  const { data: stats, isLoading: loadingStats } = useTournamentStats(id)
  const { data: ledger, isLoading: loadingLedger } = useTournamentLedger(id)

  // Estados de Slide-over Sheets
  const [teamSheet, setTeamSheet] = useState<{ open: boolean; mode: TeamSheetMode; team: TournamentTeamResponse | null }>({
    open: false,
    mode: 'create',
    team: null,
  })
  const [scheduleMatch, setScheduleMatch] = useState<TournamentMatchResponse | null>(null)
  const [batchRound, setBatchRound] = useState<{
    stageId: string
    roundNumber: number
    roundLabel: string
    pendingCount: number
  } | null>(null)
  const [resultModal, setResultModal] = useState<{
    match: TournamentMatchResponse
    stageType: TournamentStageType
  } | null>(null)
  const [manualMatchState, setManualMatchState] = useState<{
    stageId: string
    roundNumber: number
    editing: TournamentMatchResponse | null
  } | null>(null)
  const [publishPlayoffStageId, setPublishPlayoffStageId] = useState<string | null>(null)
  const [paymentSheet, setPaymentSheet] = useState<{
    account: TeamAccountSummaryResponse
    concept: ChargeConcept
    matchId: string | null
  } | null>(null)

  if (loadingDetail) {
    return (
      <div className="space-y-4">
        <Skeleton className="h-32 rounded-2xl bg-[#22242B]" />
        <Skeleton className="h-12 rounded-xl bg-[#22242B]" />
        <Skeleton className="h-72 rounded-2xl bg-[#22242B]" />
      </div>
    )
  }

  if (isError || !tournament) {
    return (
      <div className="rounded-2xl border border-[#31343E] bg-[#16181D] p-10 text-center space-y-4">
        <p className="text-base font-bold text-[#F2F3F5]">No se encontró el torneo solicitado.</p>
        <button
          type="button"
          onClick={() => navigate('/admin/tournaments')}
          className="min-h-[44px] px-5 rounded-xl bg-[#258653] text-white text-xs font-bold cursor-pointer"
        >
          Volver al listado
        </button>
      </div>
    )
  }

  const tabs: Array<{ key: DetailTabKey; label: string; icon: React.ComponentType<{ className?: string }> }> = [
    { key: 'teams', label: `Equipos (${tournament.teamsCount})`, icon: Users },
    { key: 'fixture', label: 'Fixture', icon: Calendar },
    { key: 'standings', label: tournament.format === 'knockout' ? 'Llaves' : 'Tablas y Llaves', icon: Trophy },
    { key: 'stats', label: 'Estadísticas', icon: BarChart3 },
    { key: 'cash', label: 'Caja', icon: DollarSign },
    { key: 'settings', label: 'Configuración', icon: Settings },
  ]

  const handleOpenPaymentByTeamId = (teamId: string) => {
    const found = ledger?.teams.find((t) => t.teamId === teamId)
    if (found) {
      setPaymentSheet({ account: found, concept: 'registration', matchId: null })
    } else {
      setActiveTab('cash')
    }
  }

  return (
    <div className="space-y-6 pb-16">
      <section className="rounded-2xl border border-[#31343E] bg-[#16181D] p-5 sm:p-7 space-y-4">
        <div className="flex flex-col sm:flex-row sm:items-start justify-between gap-4">
          <div className="flex items-start gap-3 min-w-0">
            <button
              type="button"
              onClick={() => navigate('/admin/tournaments')}
              className="min-h-[44px] min-w-[44px] rounded-xl border border-[#31343E] bg-[#22242B] flex items-center justify-center text-[#9497A1] hover:text-white cursor-pointer shrink-0"
              aria-label="Volver a torneos"
            >
              <ArrowLeft className="h-5 w-5" />
            </button>
            <div className="min-w-0">
              <div className="flex flex-wrap items-center gap-2">
                <h1 className="text-xl sm:text-2xl font-headline font-black text-[#F2F3F5] truncate">
                  {tournament.name}
                </h1>
                <span
                  className={cn(
                    'px-2.5 py-0.5 rounded-md text-xs font-bold border',
                    tournament.status === 'in_progress'
                      ? 'bg-[#258653]/20 text-[#4ADE80] border-[#258653]/40'
                      : tournament.status === 'completed'
                        ? 'bg-[#164734] text-white border-[#258653]'
                        : tournament.status === 'cancelled'
                          ? 'bg-red-950/30 text-red-300 border-red-500/40'
                          : 'bg-[#22242B] text-[#9497A1] border-[#31343E]'
                  )}
                >
                  {TOURNAMENT_STATUS_LABELS[tournament.status]}
                </span>
              </div>
              <p className="text-xs sm:text-sm text-[#9497A1] mt-1">
                {tournament.sportName} · {FORMAT_LABELS[tournament.format]} · Inicio{' '}
                {formatShortDate(tournament.startDate)} · {tournament.matchDurationMinutes} min por partido
              </p>
            </div>
          </div>

          <div className="bg-[#22242B] border border-[#31343E] px-4 py-2.5 rounded-xl shrink-0">
            <span className="text-xs text-[#9497A1] block">Partidos disputados</span>
            <span className="text-xl font-mono font-black text-[#F2F3F5]">
              {tournament.matchesCompleted} / {tournament.matchesTotal}
            </span>
          </div>
        </div>

        {tournament.championTeamName && (
          <div className="p-3.5 rounded-xl bg-[#164734]/50 border border-[#258653] flex items-center gap-2.5 text-sm font-bold text-white">
            <Trophy className="h-5 w-5 text-[#4ADE80] shrink-0" />
            <span>Campeón: {tournament.championTeamName}</span>
          </div>
        )}

        <div className="flex gap-1.5 overflow-x-auto pt-2 border-t border-[#31343E]">
          {tabs.map((tab) => {
            const Icon = tab.icon
            return (
              <button
                key={tab.key}
                type="button"
                onClick={() => setActiveTab(tab.key)}
                className={cn(
                  'min-h-[44px] px-4 rounded-xl text-xs font-bold inline-flex items-center gap-2 whitespace-nowrap transition-colors cursor-pointer shrink-0',
                  activeTab === tab.key
                    ? 'bg-[#258653] text-white'
                    : 'bg-[#22242B] text-[#9497A1] hover:text-white border border-[#31343E]'
                )}
              >
                <Icon className="h-4 w-4" />
                <span>{tab.label}</span>
              </button>
            )
          })}
        </div>
      </section>

      {activeTab === 'teams' && (
        <TeamsTab
          tournament={tournament}
          teams={teams}
          isLoading={loadingTeams}
          onOpenTeamSheet={(mode, team) => setTeamSheet({ open: true, mode, team })}
          onOpenPaymentForTeam={handleOpenPaymentByTeamId}
        />
      )}

      {activeTab === 'fixture' && (
        <FixtureTab
          tournament={tournament}
          fixture={fixture}
          isLoading={loadingFixture}
          onScheduleMatch={(match) => setScheduleMatch(match)}
          onBatchScheduleRound={(stageId, roundNumber, roundLabel, pendingCount) =>
            setBatchRound({ stageId, roundNumber, roundLabel, pendingCount })
          }
          onRecordResult={(match, stageType) => setResultModal({ match, stageType })}
          onOpenManualMatch={(stageId, roundNumber, editing) =>
            setManualMatchState({ stageId, roundNumber, editing })
          }
          onOpenPublishPlayoffs={(stageId) => setPublishPlayoffStageId(stageId)}
        />
      )}

      {activeTab === 'standings' && (
        <StandingsAndBracketTab
          tournament={tournament}
          standings={standings}
          fixture={fixture}
          isLoading={loadingStandings || loadingFixture}
          onSelectBracketMatch={(match) => setResultModal({ match, stageType: 'knockout' })}
        />
      )}

      {activeTab === 'stats' && (
        <StatsAndSuspensionsTab
          tournamentId={tournament.id}
          stats={stats}
          isLoading={loadingStats}
        />
      )}

      {activeTab === 'cash' && (
        <TournamentCashTab
          ledger={ledger}
          isLoading={loadingLedger}
          onOpenPayment={(account, concept, matchId) =>
            setPaymentSheet({ account, concept, matchId })
          }
        />
      )}

      {activeTab === 'settings' && (
        <TournamentSettingsForm
          key={`${tournament.id}-${tournament.status}-${tournament.matchDurationMinutes}-${tournament.registrationFeePerTeam}`}
          tournament={tournament}
        />
      )}

      {/* Slide-over Sheets */}
      <TeamRosterSheet
        isOpen={teamSheet.open}
        mode={teamSheet.mode}
        tournament={tournament}
        team={teamSheet.team}
        onClose={() => setTeamSheet((prev) => ({ ...prev, open: false }))}
      />

      <ScheduleMatchSheet
        isOpen={Boolean(scheduleMatch)}
        tournament={tournament}
        match={scheduleMatch}
        onClose={() => setScheduleMatch(null)}
      />

      <BatchScheduleRoundSheet
        isOpen={Boolean(batchRound)}
        tournament={tournament}
        stageId={batchRound?.stageId ?? null}
        roundNumber={batchRound?.roundNumber ?? null}
        roundLabel={batchRound?.roundLabel ?? ''}
        pendingCount={batchRound?.pendingCount ?? 0}
        onClose={() => setBatchRound(null)}
      />

      <RecordMatchResultSheet
        isOpen={Boolean(resultModal)}
        tournament={tournament}
        stageType={resultModal?.stageType ?? 'league'}
        match={resultModal?.match ?? null}
        teams={teams}
        onClose={() => setResultModal(null)}
      />

      <ManualMatchSheet
        isOpen={Boolean(manualMatchState)}
        tournament={tournament}
        teams={teams}
        defaultStageId={manualMatchState?.stageId ?? tournament.stages[0]?.id ?? ''}
        defaultRoundNumber={manualMatchState?.roundNumber ?? 1}
        editingMatch={manualMatchState?.editing ?? null}
        onClose={() => setManualMatchState(null)}
      />

      <PublishPlayoffsSheet
        isOpen={Boolean(publishPlayoffStageId)}
        tournamentId={tournament.id}
        playoffStageId={publishPlayoffStageId}
        onClose={() => setPublishPlayoffStageId(null)}
      />

      <TournamentPaymentSheet
        isOpen={Boolean(paymentSheet)}
        tournamentId={tournament.id}
        teamAccount={paymentSheet?.account ?? null}
        defaultConcept={paymentSheet?.concept ?? 'registration'}
        defaultMatchId={paymentSheet?.matchId ?? null}
        onClose={() => setPaymentSheet(null)}
      />
    </div>
  )
}
