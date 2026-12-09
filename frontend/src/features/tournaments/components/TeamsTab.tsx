import React, { useState } from 'react'
import {
  ChevronDown,
  ChevronUp,
  DollarSign,
  Pencil,
  Phone,
  Plus,
  RefreshCw,
  ShieldAlert,
  UserMinus,
  Users,
} from 'lucide-react'
import { toast } from 'sonner'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import { extractTournamentError } from '../api/tournamentsApi'
import { useWithdrawTournamentTeam } from '../hooks/useTournaments'
import type { TournamentDetailResponse, TournamentTeamResponse } from '../types'
import {
  formatMoneyArs,
  PAYMENT_STATUS_LABELS,
  TEAM_STATUS_LABELS,
} from '../utils/tournamentLabels'
import type { TeamSheetMode } from './TeamRosterSheet'

interface TeamsTabProps {
  tournament: TournamentDetailResponse
  teams: TournamentTeamResponse[]
  isLoading: boolean
  onOpenTeamSheet: (mode: TeamSheetMode, team: TournamentTeamResponse | null) => void
  onOpenPaymentForTeam: (teamId: string) => void
}

export const TeamsTab: React.FC<TeamsTabProps> = ({
  tournament,
  teams,
  isLoading,
  onOpenTeamSheet,
  onOpenPaymentForTeam,
}) => {
  const [expandedTeamId, setExpandedTeamId] = useState<string | null>(null)
  const [confirmWithdrawId, setConfirmWithdrawId] = useState<string | null>(null)
  const withdrawMutation = useWithdrawTournamentTeam(tournament.id)
  const isClosed = tournament.status === 'completed' || tournament.status === 'cancelled'

  const handleWithdraw = async (teamId: string) => {
    try {
      await withdrawMutation.mutateAsync(teamId)
      toast.success('Equipo dado de baja. Se liberaron sus reservas futuras.')
      setConfirmWithdrawId(null)
    } catch (error) {
      toast.error(extractTournamentError(error, 'No se pudo dar de baja al equipo.').message)
    }
  }

  if (isLoading) {
    return (
      <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
        <Skeleton className="h-36 rounded-2xl bg-[#22242B]" />
        <Skeleton className="h-36 rounded-2xl bg-[#22242B]" />
        <Skeleton className="h-36 rounded-2xl bg-[#22242B]" />
        <Skeleton className="h-36 rounded-2xl bg-[#22242B]" />
      </div>
    )
  }

  return (
    <div className="space-y-4">
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
        <p className="text-sm text-[#9497A1]">
          {teams.filter((t) => t.status === 'active').length} equipo(s) activo(s) · Lista permitida:{' '}
          {tournament.minPlayersPerTeam} a {tournament.maxPlayersPerTeam} jugadores
        </p>
        {!isClosed && (
          <button
            type="button"
            onClick={() => onOpenTeamSheet('create', null)}
            className="min-h-[44px] px-4 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-xs font-bold inline-flex items-center justify-center gap-2 transition-colors cursor-pointer"
          >
            <Plus className="h-4 w-4" strokeWidth={2} />
            <span>Inscribir Equipo</span>
          </button>
        )}
      </div>

      {teams.length === 0 ? (
        <div className="rounded-2xl border border-[#31343E] bg-[#16181D] p-10 text-center space-y-3">
          <Users className="h-8 w-8 text-[#9497A1] mx-auto" strokeWidth={1.75} />
          <p className="text-sm font-semibold text-[#F2F3F5]">Todavía no hay equipos inscriptos</p>
          <p className="text-xs text-[#9497A1] max-w-md mx-auto">
            Agregá los equipos con su capitán y lista de buena fe (DNI único por torneo) para luego generar el fixture.
          </p>
        </div>
      ) : (
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
          {teams.map((team) => {
            const isExpanded = expandedTeamId === team.id
            const activePlayers = team.players.filter((p) => p.isActive)
            const meetsMin = activePlayers.length >= tournament.minPlayersPerTeam
            const replacedBy = team.replacedByTeamId
              ? teams.find((t) => t.id === team.replacedByTeamId)
              : null

            return (
              <div
                key={team.id}
                className={cn(
                  'rounded-2xl border bg-[#16181D] p-5 space-y-4',
                  team.status === 'active' ? 'border-[#31343E]' : 'border-[#31343E]/60 opacity-75'
                )}
              >
                <div className="flex items-start justify-between gap-3">
                  <div className="min-w-0">
                    <div className="flex flex-wrap items-center gap-2">
                      <h3 className="text-base font-headline font-bold text-[#F2F3F5] truncate">
                        {team.name}
                      </h3>
                      {team.groupName && (
                        <span className="px-2 py-0.5 rounded-md bg-[#164734]/50 border border-[#258653]/40 text-[11px] font-semibold text-[#A7B9A5]">
                          {team.groupName}
                        </span>
                      )}
                      {team.status !== 'active' && (
                        <span className="px-2 py-0.5 rounded-md bg-[#22242B] border border-[#31343E] text-[11px] font-semibold text-[#9497A1]">
                          {TEAM_STATUS_LABELS[team.status]}
                          {replacedBy ? ` por ${replacedBy.name}` : ''}
                        </span>
                      )}
                    </div>
                    <p className="text-xs text-[#9497A1] mt-1 flex items-center gap-1.5">
                      <span>{team.captainName}</span>
                      <span>·</span>
                      <Phone className="h-3 w-3 shrink-0" />
                      <span className="font-mono">{team.captainPhone}</span>
                    </p>
                  </div>

                  <div className="text-right shrink-0">
                    <span
                      className={cn(
                        'inline-block px-2 py-0.5 rounded-md text-[11px] font-bold border',
                        team.registrationPaymentStatus === 'paid'
                          ? 'bg-[#258653]/20 text-[#4ADE80] border-[#258653]/40'
                          : team.registrationPaymentStatus === 'partial'
                            ? 'bg-amber-950/30 text-amber-300 border-amber-700/40'
                            : 'bg-[#22242B] text-[#9497A1] border-[#31343E]'
                      )}
                    >
                      Inscripción: {PAYMENT_STATUS_LABELS[team.registrationPaymentStatus]}
                    </span>
                    <p className="text-xs font-mono text-[#9497A1] mt-1">
                      Saldo: <strong className="text-[#F2F3F5]">{formatMoneyArs(team.totalBalance)}</strong>
                    </p>
                  </div>
                </div>

                <div className="flex flex-wrap items-center justify-between gap-2 pt-3 border-t border-[#31343E]">
                  <button
                    type="button"
                    onClick={() => setExpandedTeamId(isExpanded ? null : team.id)}
                    className="min-h-[40px] px-3 rounded-lg bg-[#22242B] border border-[#31343E] text-xs font-semibold text-[#F2F3F5] inline-flex items-center gap-1.5 cursor-pointer"
                  >
                    <Users className="h-3.5 w-3.5 text-[#258653]" />
                    <span>
                      {activePlayers.length} jugador(es)
                      {!meetsMin && team.status === 'active' ? ` (mín. ${tournament.minPlayersPerTeam})` : ''}
                    </span>
                    {isExpanded ? <ChevronUp className="h-3.5 w-3.5" /> : <ChevronDown className="h-3.5 w-3.5" />}
                  </button>

                  <div className="flex flex-wrap items-center gap-1.5">
                    <button
                      type="button"
                      onClick={() => onOpenPaymentForTeam(team.id)}
                      className="min-h-[40px] px-3 rounded-lg bg-[#22242B] border border-[#31343E] hover:border-[#258653] text-xs font-semibold text-[#F2F3F5] inline-flex items-center gap-1 cursor-pointer"
                    >
                      <DollarSign className="h-3.5 w-3.5 text-[#258653]" />
                      <span>Cobrar</span>
                    </button>

                    {!isClosed && team.status !== 'replaced' && (
                      <button
                        type="button"
                        onClick={() => onOpenTeamSheet('edit', team)}
                        className="min-h-[40px] px-3 rounded-lg bg-[#22242B] border border-[#31343E] hover:border-[#258653] text-xs font-semibold text-[#F2F3F5] inline-flex items-center gap-1 cursor-pointer"
                      >
                        <Pencil className="h-3.5 w-3.5" />
                        <span>Editar</span>
                      </button>
                    )}

                    {!isClosed && team.status === 'active' && (
                      <>
                        <button
                          type="button"
                          onClick={() => onOpenTeamSheet('replace', team)}
                          className="min-h-[40px] px-3 rounded-lg bg-[#22242B] border border-[#31343E] hover:border-[#258653] text-xs font-semibold text-[#F2F3F5] inline-flex items-center gap-1 cursor-pointer"
                          title="Reemplazar heredando puntos y reservas futuras"
                        >
                          <RefreshCw className="h-3.5 w-3.5" />
                          <span>Reemplazar</span>
                        </button>
                        <button
                          type="button"
                          onClick={() => setConfirmWithdrawId(team.id)}
                          className="min-h-[40px] px-2.5 rounded-lg bg-red-950/25 border border-red-500/30 hover:bg-red-950/45 text-red-300 cursor-pointer"
                          title="Dar de baja del torneo"
                          aria-label={`Dar de baja a ${team.name}`}
                        >
                          <UserMinus className="h-4 w-4" />
                        </button>
                      </>
                    )}
                  </div>
                </div>

                {confirmWithdrawId === team.id && (
                  <div className="p-3 rounded-xl bg-red-950/30 border border-red-500/40 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-2.5">
                    <p className="text-xs text-red-200">
                      Se dará de baja a <strong>{team.name}</strong> y se liberarán sus canchas futuras.
                    </p>
                    <div className="flex items-center gap-2 shrink-0">
                      <button
                        type="button"
                        onClick={() => setConfirmWithdrawId(null)}
                        className="min-h-[38px] px-3 rounded-lg border border-[#31343E] bg-[#22242B] text-xs font-semibold text-[#F2F3F5] cursor-pointer"
                      >
                        Cancelar
                      </button>
                      <button
                        type="button"
                        disabled={withdrawMutation.isPending}
                        onClick={() => handleWithdraw(team.id)}
                        className="min-h-[38px] px-3 rounded-lg bg-red-600 hover:bg-red-700 text-white text-xs font-bold cursor-pointer"
                      >
                        Confirmar baja
                      </button>
                    </div>
                  </div>
                )}

                {isExpanded && (
                  <div className="overflow-x-auto pt-2 border-t border-[#31343E]">
                    {team.players.length === 0 ? (
                      <p className="text-xs text-[#9497A1] py-2">Sin jugadores cargados.</p>
                    ) : (
                      <table className="w-full text-xs text-left">
                        <thead>
                          <tr className="text-[#9497A1] border-b border-[#31343E]">
                            <th className="py-1.5 pr-2">N°</th>
                            <th className="py-1.5 pr-2">Jugador</th>
                            <th className="py-1.5 pr-2">DNI</th>
                            <th className="py-1.5">Estado</th>
                          </tr>
                        </thead>
                        <tbody className="divide-y divide-[#31343E]/40">
                          {team.players.map((player) => (
                            <tr key={player.id}>
                              <td className="py-1.5 pr-2 font-mono text-[#9497A1]">
                                {player.jerseyNumber !== null ? player.jerseyNumber : '-'}
                              </td>
                              <td className="py-1.5 pr-2 text-[#F2F3F5] font-medium">
                                {player.fullName}
                                {player.isCaptain && (
                                  <span className="ml-1.5 text-[10px] font-bold text-[#4ADE80]">(C)</span>
                                )}
                              </td>
                              <td className="py-1.5 pr-2 font-mono text-[#9497A1]">{player.documentNumber}</td>
                              <td className="py-1.5">
                                {player.isSuspended ? (
                                  <span className="inline-flex items-center gap-1 text-red-300 font-semibold">
                                    <ShieldAlert className="h-3 w-3" />
                                    Suspendido
                                  </span>
                                ) : player.isActive ? (
                                  <span className="text-[#A7B9A5]">Habilitado</span>
                                ) : (
                                  <span className="text-[#9497A1]">Inactivo</span>
                                )}
                              </td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    )}
                  </div>
                )}
              </div>
            )
          })}
        </div>
      )}
    </div>
  )
}
