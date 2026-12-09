import React, { useState } from 'react'
import { Award, ShieldAlert } from 'lucide-react'
import { toast } from 'sonner'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import { extractTournamentError } from '../api/tournamentsApi'
import { useUpdateSuspension } from '../hooks/useTournaments'
import type { SuspensionStatus, TournamentStatsResponse, TournamentSuspensionResponse } from '../types'
import { SUSPENSION_REASON_LABELS, SUSPENSION_STATUS_LABELS } from '../utils/tournamentLabels'

interface StatsAndSuspensionsTabProps {
  tournamentId: string
  stats: TournamentStatsResponse | undefined
  isLoading: boolean
}

export const StatsAndSuspensionsTab: React.FC<StatsAndSuspensionsTabProps> = ({
  tournamentId,
  stats,
  isLoading,
}) => {
  const [editing, setEditing] = useState<TournamentSuspensionResponse | null>(null)
  const [matchesTotal, setMatchesTotal] = useState(1)
  const [status, setStatus] = useState<SuspensionStatus>('active')
  const [notes, setNotes] = useState('')
  const updateMutation = useUpdateSuspension(tournamentId)

  const openEdit = (s: TournamentSuspensionResponse) => {
    setEditing(s)
    setMatchesTotal(s.matchesTotal)
    setStatus(s.status)
    setNotes(s.notes ?? '')
  }

  const handleSave = async (suspensionId: string) => {
    try {
      await updateMutation.mutateAsync({
        suspensionId,
        payload: { matchesTotal, status, notes: notes.trim() || null },
      })
      toast.success('Sanción actualizada.')
      setEditing(null)
    } catch (error) {
      toast.error(extractTournamentError(error, 'No se pudo actualizar la sanción.').message)
    }
  }

  if (isLoading || !stats) {
    return (
      <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
        <Skeleton className="h-56 rounded-2xl bg-[#22242B]" />
        <Skeleton className="h-56 rounded-2xl bg-[#22242B]" />
      </div>
    )
  }

  return (
    <div className="space-y-6">
      <div className="grid grid-cols-1 lg:grid-cols-2 gap-5">
        {/* Goleadores / Anotadores */}
        <section className="rounded-2xl border border-[#31343E] bg-[#16181D] overflow-hidden">
          <div className="px-5 py-3.5 bg-[#111215] border-b border-[#31343E] flex items-center gap-2">
            <Award className="h-4 w-4 text-[#258653]" />
            <h3 className="text-sm font-headline font-bold text-[#F2F3F5]">Tabla de Goleadores / Anotadores</h3>
          </div>
          {stats.topScorers.length === 0 ? (
            <p className="p-6 text-xs text-[#9497A1]">Todavía no se registraron goles ni puntos individuales.</p>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full text-xs text-left">
                <thead>
                  <tr className="text-[#9497A1] border-b border-[#31343E]">
                    <th className="py-2.5 pl-5 pr-2 w-10">#</th>
                    <th className="py-2.5 px-2">Jugador</th>
                    <th className="py-2.5 px-2">Equipo</th>
                    <th className="py-2.5 pl-2 pr-5 text-right">Total</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#31343E]/40">
                  {stats.topScorers.map((row, idx) => (
                    <tr key={`${row.playerId}-${row.teamId}`}>
                      <td className="py-2.5 pl-5 pr-2 font-mono text-[#9497A1]">{idx + 1}</td>
                      <td className="py-2.5 px-2 font-bold text-[#F2F3F5]">{row.playerName}</td>
                      <td className="py-2.5 px-2 text-[#9497A1]">{row.teamName}</td>
                      <td className="py-2.5 pl-2 pr-5 text-right font-mono font-black text-[#4ADE80]">
                        {row.totalScoreEvents}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </section>

        {/* Tarjetas */}
        <section className="rounded-2xl border border-[#31343E] bg-[#16181D] overflow-hidden">
          <div className="px-5 py-3.5 bg-[#111215] border-b border-[#31343E]">
            <h3 className="text-sm font-headline font-bold text-[#F2F3F5]">Registro de Tarjetas</h3>
          </div>
          {stats.cards.length === 0 ? (
            <p className="p-6 text-xs text-[#9497A1]">Sin tarjetas acumuladas hasta el momento.</p>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full text-xs text-left">
                <thead>
                  <tr className="text-[#9497A1] border-b border-[#31343E]">
                    <th className="py-2.5 pl-5 pr-2">Jugador</th>
                    <th className="py-2.5 px-2">Equipo</th>
                    <th className="py-2.5 px-2 text-center">Amarillas</th>
                    <th className="py-2.5 pl-2 pr-5 text-center">Rojas</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#31343E]/40">
                  {stats.cards.map((row) => (
                    <tr key={`${row.playerId}-${row.teamId}`}>
                      <td className="py-2.5 pl-5 pr-2 font-bold text-[#F2F3F5]">{row.playerName}</td>
                      <td className="py-2.5 px-2 text-[#9497A1]">{row.teamName}</td>
                      <td className="py-2.5 px-2 text-center font-mono font-bold text-amber-300">
                        {row.yellowCards}
                      </td>
                      <td className="py-2.5 pl-2 pr-5 text-center font-mono font-bold text-red-400">
                        {row.redCards}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </section>
      </div>

      {/* Suspensiones */}
      <section className="rounded-2xl border border-[#31343E] bg-[#16181D] overflow-hidden">
        <div className="px-5 py-3.5 bg-[#111215] border-b border-[#31343E] flex items-center gap-2">
          <ShieldAlert className="h-4 w-4 text-red-400" />
          <h3 className="text-sm font-headline font-bold text-[#F2F3F5]">Tribunal / Suspensiones</h3>
        </div>
        {stats.suspensions.length === 0 ? (
          <p className="p-6 text-xs text-[#9497A1]">No hay sanciones ni suspensiones registradas.</p>
        ) : (
          <div className="divide-y divide-[#31343E]/50">
            {stats.suspensions.map((s) => {
              const isEditing = editing?.id === s.id
              return (
                <div key={s.id} className="px-5 py-3.5 space-y-3">
                  <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2">
                    <div>
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="text-sm font-bold text-[#F2F3F5]">{s.playerName}</span>
                        <span className="text-xs text-[#9497A1]">· {s.teamName}</span>
                        <span
                          className={cn(
                            'px-2 py-0.5 rounded text-[11px] font-bold border',
                            s.status === 'active'
                              ? 'bg-red-950/35 text-red-300 border-red-500/40'
                              : s.status === 'served'
                                ? 'bg-[#258653]/20 text-[#4ADE80] border-[#258653]/40'
                                : 'bg-[#22242B] text-[#9497A1] border-[#31343E]'
                          )}
                        >
                          {SUSPENSION_STATUS_LABELS[s.status]}
                        </span>
                      </div>
                      <p className="text-xs text-[#9497A1] mt-0.5">
                        {SUSPENSION_REASON_LABELS[s.reason]} · Cumplidas: {s.matchesServed} / {s.matchesTotal}
                        {s.notes ? ` · ${s.notes}` : ''}
                      </p>
                    </div>
                    {!isEditing && (
                      <button
                        type="button"
                        onClick={() => openEdit(s)}
                        className="min-h-[40px] px-3 rounded-lg bg-[#22242B] border border-[#31343E] hover:border-[#258653] text-xs font-semibold text-[#F2F3F5] cursor-pointer self-start sm:self-auto"
                      >
                        Ajustar sanción
                      </button>
                    )}
                  </div>

                  {isEditing && (
                    <div className="p-3 rounded-xl bg-[#22242B] border border-[#31343E] grid grid-cols-1 sm:grid-cols-12 gap-2.5 items-end">
                      <div className="sm:col-span-2">
                        <label className="block text-[11px] text-[#9497A1] mb-1">Total fechas</label>
                        <input
                          type="number"
                          min={1}
                          max={50}
                          value={matchesTotal}
                          onChange={(e) => setMatchesTotal(Math.max(1, Number(e.target.value) || 1))}
                          className="w-full font-mono text-base sm:text-xs rounded-lg border border-[#31343E] bg-[#17181C] px-2.5 py-2 text-[#F2F3F5]"
                        />
                      </div>
                      <div className="sm:col-span-3">
                        <label className="block text-[11px] text-[#9497A1] mb-1">Estado</label>
                        <select
                          value={status}
                          onChange={(e) => setStatus(e.target.value as SuspensionStatus)}
                          className="w-full text-base sm:text-xs rounded-lg border border-[#31343E] bg-[#17181C] px-2.5 py-2 text-[#F2F3F5]"
                        >
                          <option value="active">Activa</option>
                          <option value="served">Cumplida</option>
                          <option value="lifted">Levantada</option>
                        </select>
                      </div>
                      <div className="sm:col-span-4">
                        <label className="block text-[11px] text-[#9497A1] mb-1">Nota</label>
                        <input
                          type="text"
                          value={notes}
                          onChange={(e) => setNotes(e.target.value)}
                          className="w-full text-base sm:text-xs rounded-lg border border-[#31343E] bg-[#17181C] px-2.5 py-2 text-[#F2F3F5]"
                        />
                      </div>
                      <div className="sm:col-span-3 flex items-center justify-end gap-1.5">
                        <button
                          type="button"
                          onClick={() => setEditing(null)}
                          className="min-h-[38px] px-3 rounded-lg border border-[#31343E] bg-[#17181C] text-xs font-semibold text-[#9497A1] cursor-pointer"
                        >
                          Cancelar
                        </button>
                        <button
                          type="button"
                          disabled={updateMutation.isPending}
                          onClick={() => handleSave(s.id)}
                          className="min-h-[38px] px-3 rounded-lg bg-[#258653] hover:bg-[#1E6E44] text-white text-xs font-bold cursor-pointer"
                        >
                          Guardar
                        </button>
                      </div>
                    </div>
                  )}
                </div>
              )
            })}
          </div>
        )}
      </section>
    </div>
  )
}
