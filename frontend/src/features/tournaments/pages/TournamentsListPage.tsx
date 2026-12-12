import React, { useMemo, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { AlertCircle, ArrowRight, Calendar, Plus, RefreshCw, Search, Trophy, Users } from 'lucide-react'
import { Skeleton } from '@/components/ui/skeleton'
import { useSports } from '@/features/courts'
import { cn } from '@/lib/utils'
import { useTournaments } from '../hooks/useTournaments'
import type { TournamentStatus } from '../types'
import {
  FORMAT_LABELS,
  formatMoneyArs,
  formatShortDate,
  TOURNAMENT_STATUS_LABELS,
} from '../utils/tournamentLabels'

export const TournamentsListPage: React.FC = () => {
  const navigate = useNavigate()
  const [statusFilter, setStatusFilter] = useState<string>('all')
  const [sportFilter, setSportFilter] = useState<string>('all')
  const [searchQuery, setSearchQuery] = useState('')

  const { data: sports = [] } = useSports()
  const {
    data: tournaments = [],
    isLoading,
    isError,
    refetch,
  } = useTournaments({
    status: statusFilter === 'all' ? undefined : statusFilter,
    sportId: sportFilter === 'all' ? undefined : sportFilter,
  })

  const filtered = useMemo(() => {
    const q = searchQuery.trim().toLowerCase()
    if (!q) return tournaments
    return tournaments.filter(
      (t) =>
        t.name.toLowerCase().includes(q) ||
        t.sportName.toLowerCase().includes(q) ||
        FORMAT_LABELS[t.format].toLowerCase().includes(q)
    )
  }, [tournaments, searchQuery])

  const activeCount = tournaments.filter((t) => t.status === 'in_progress').length

  return (
    <div className="space-y-6 pb-12">
      <section className="bg-[#16181D] border border-[#31343E] rounded-2xl p-6 sm:p-8 space-y-6">
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4 pb-6 border-b border-[#31343E]">
          <div>
            <h1 className="text-2xl sm:text-3xl font-black tracking-tight text-[#F2F3F5] font-headline">
              Torneos
            </h1>
            <p className="text-sm text-[#9497A1] mt-1">
              {isLoading
                ? 'Cargando competencias...'
                : isError
                  ? 'No se pudo cargar el listado de torneos'
                  : `${activeCount} en curso · ${tournaments.length} en total`}
            </p>
          </div>

          <button
            type="button"
            onClick={() => navigate('/admin/tournaments/new')}
            className="min-h-[44px] px-5 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-sm font-bold inline-flex items-center justify-center gap-2 transition-colors cursor-pointer self-start sm:self-auto"
          >
            <Plus className="h-4 w-4" strokeWidth={2} />
            <span>Nuevo Torneo</span>
          </button>
        </div>

        <div className="grid grid-cols-1 md:grid-cols-12 gap-3">
          <div className="md:col-span-5 relative">
            <Search className="h-4 w-4 text-[#9497A1] absolute left-3.5 top-3.5" />
            <input
              type="text"
              value={searchQuery}
              onChange={(e) => setSearchQuery(e.target.value)}
              placeholder="Buscar por nombre o formato..."
              className="w-full min-h-[44px] text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] pl-10 pr-3.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden"
            />
          </div>

          <select
            value={sportFilter}
            onChange={(e) => setSportFilter(e.target.value)}
            className="md:col-span-3 min-h-[44px] text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 text-[#F2F3F5] focus:border-[#258653] outline-hidden cursor-pointer"
          >
            <option value="all">Todos los deportes</option>
            {sports.map((s) => (
              <option key={s.id} value={s.id}>
                {s.name}
              </option>
            ))}
          </select>

          <div className="md:col-span-4 flex flex-wrap gap-1.5">
            {(['all', 'in_progress', 'draft', 'completed', 'cancelled'] as const).map((status) => (
              <button
                key={status}
                type="button"
                onClick={() => setStatusFilter(status)}
                className={cn(
                  'min-h-[44px] px-3 rounded-xl border text-sm font-semibold transition-colors cursor-pointer',
                  statusFilter === status
                    ? 'border-[#258653] bg-[#258653]/20 text-white'
                    : 'border-[#31343E] bg-[#22242B] text-[#9497A1] hover:text-white'
                )}
              >
                {status === 'all' ? 'Todos' : TOURNAMENT_STATUS_LABELS[status as TournamentStatus]}
              </button>
            ))}
          </div>
        </div>
      </section>

      {isLoading ? (
        <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-4">
          <Skeleton className="h-52 rounded-2xl bg-[#22242B]" />
          <Skeleton className="h-52 rounded-2xl bg-[#22242B]" />
          <Skeleton className="h-52 rounded-2xl bg-[#22242B]" />
        </div>
      ) : isError ? (
        <section className="rounded-2xl border border-red-500/40 bg-red-950/20 p-10 text-center space-y-4">
          <AlertCircle className="h-10 w-10 text-red-400 mx-auto" strokeWidth={1.75} />
          <div className="space-y-1">
            <h2 className="text-lg font-headline font-bold text-[#F2F3F5]">
              Error al cargar los torneos
            </h2>
            <p className="text-sm text-[#9497A1] max-w-md mx-auto">
              Ocurrió un problema al consultar el servidor. Intentá nuevamente en unos segundos.
            </p>
          </div>
          <button
            type="button"
            onClick={() => void refetch()}
            className="min-h-[44px] px-5 rounded-xl bg-[#22242B] hover:bg-[#31343E] border border-[#31343E] text-[#F2F3F5] text-sm font-bold inline-flex items-center gap-2 cursor-pointer"
          >
            <RefreshCw className="h-4 w-4" strokeWidth={2} />
            <span>Reintentar</span>
          </button>
        </section>
      ) : filtered.length === 0 ? (
        <section className="rounded-2xl border border-[#31343E] bg-[#16181D] p-12 text-center space-y-4">
          <Trophy className="h-10 w-10 text-[#258653] mx-auto" strokeWidth={1.75} />
          <div className="space-y-1">
            <h2 className="text-lg font-headline font-bold text-[#F2F3F5]">No se encontraron torneos</h2>
            <p className="text-sm text-[#9497A1] max-w-md mx-auto">
              Creá uno o varios torneos en paralelo configurando formato, cupo de jugadores, tarifas y asignación directa en agenda.
            </p>
          </div>
          <button
            type="button"
            onClick={() => navigate('/admin/tournaments/new')}
            className="min-h-[44px] px-5 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-sm font-bold inline-flex items-center gap-2 cursor-pointer"
          >
            <Plus className="h-4 w-4" strokeWidth={2} />
            <span>Crear primer torneo</span>
          </button>
        </section>
      ) : (
        <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-4">
          {filtered.map((t) => {
            const progress =
              t.matchesTotal > 0 ? Math.round((t.matchesCompleted / t.matchesTotal) * 100) : 0
            return (
              <Link
                key={t.id}
                to={`/admin/tournaments/${t.id}`}
                className="group rounded-2xl border border-[#31343E] hover:border-[#258653] bg-[#16181D] p-5 flex flex-col justify-between gap-4 transition-colors"
              >
                <div className="space-y-3">
                  <div className="flex items-center justify-between gap-2">
                    <span className="text-sm font-semibold text-[#A7B9A5]">{t.sportName}</span>
                    <span
                      className={cn(
                        'px-2.5 py-0.5 rounded-md text-sm font-bold border',
                        t.status === 'in_progress'
                          ? 'bg-[#258653]/20 text-[#4ADE80] border-[#258653]/40'
                          : t.status === 'completed'
                            ? 'bg-[#164734]/60 text-white border-[#258653]'
                            : t.status === 'cancelled'
                              ? 'bg-red-950/30 text-red-300 border-red-500/40'
                              : 'bg-[#22242B] text-[#9497A1] border-[#31343E]'
                      )}
                    >
                      {TOURNAMENT_STATUS_LABELS[t.status]}
                    </span>
                  </div>

                  <div>
                    <h2 className="text-lg font-headline font-bold text-[#F2F3F5] group-hover:text-white truncate">
                      {t.name}
                    </h2>
                    <p className="text-sm text-[#9497A1] mt-0.5">{FORMAT_LABELS[t.format]}</p>
                  </div>

                  <div className="grid grid-cols-2 gap-2 text-sm text-[#9497A1]">
                    <div className="flex items-center gap-1.5">
                      <Users className="h-3.5 w-3.5 text-[#258653]" />
                      <span>{t.teamsCount} equipo(s)</span>
                    </div>
                    <div className="flex items-center gap-1.5">
                      <Calendar className="h-3.5 w-3.5 text-[#258653]" />
                      <span className="font-mono">{formatShortDate(t.startDate)}</span>
                    </div>
                  </div>
                </div>

                <div className="space-y-2.5 pt-3 border-t border-[#31343E]">
                  <div className="space-y-1">
                    <div className="flex items-center justify-between text-sm">
                      <span className="text-[#9497A1]">Avance de partidos</span>
                      <span className="font-mono font-bold text-[#F2F3F5]">
                        {t.matchesCompleted}/{t.matchesTotal}
                      </span>
                    </div>
                    <div className="h-1.5 rounded-full bg-[#22242B] overflow-hidden">
                      <div
                        className="h-full bg-[#258653] transition-all"
                        style={{ width: `${progress}%` }}
                      />
                    </div>
                  </div>

                  <div className="flex items-center justify-between text-sm pt-0.5">
                    <span className="font-mono text-[#9497A1]">
                      Insc. {formatMoneyArs(t.registrationFeePerTeam)} · Partido {formatMoneyArs(t.matchFeePerTeam)}
                    </span>
                    <ArrowRight className="h-4 w-4 text-[#258653] shrink-0" />
                  </div>
                </div>
              </Link>
            )
          })}
        </div>
      )}
    </div>
  )
}
