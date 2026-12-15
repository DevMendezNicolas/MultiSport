import React from 'react'
import { Calendar, Filter, Info, RotateCcw } from 'lucide-react'
import { useCourts, useSports } from '@/features/courts'
import { cn } from '@/lib/utils'
import type {
  StatisticsActivityType,
  StatisticsPresetKey,
  StatisticsQueryParams,
} from '../types'

interface StatisticsFilterBarProps {
  preset: StatisticsPresetKey
  queryParams: StatisticsQueryParams
  onSelectPreset: (preset: StatisticsPresetKey) => void
  onChangeDateRange: (fromDate: string, toDate: string) => void
  onChangeCourtId: (courtId: string) => void
  onChangeSportId: (sportId: string) => void
  onChangeActivityType: (activityType: StatisticsActivityType) => void
  onReset: () => void
  hasCustomFilters: boolean
}

const PRESET_OPTIONS: Array<{ key: StatisticsPresetKey; label: string }> = [
  { key: 'today', label: 'Hoy' },
  { key: 'week', label: 'Esta semana' },
  { key: 'month', label: 'Este mes' },
  { key: 'quarter', label: 'Últimos 3 meses' },
  { key: 'year', label: 'Este año' },
  { key: 'custom', label: 'Personalizado' },
]

export const StatisticsFilterBar: React.FC<StatisticsFilterBarProps> = ({
  preset,
  queryParams,
  onSelectPreset,
  onChangeDateRange,
  onChangeCourtId,
  onChangeSportId,
  onChangeActivityType,
  onReset,
  hasCustomFilters,
}) => {
  const { data: courts = [] } = useCourts()
  const { data: sports = [] } = useSports()

  return (
    <section
      aria-label="Filtros globales de estadísticas"
      className="bg-[#22242B] border border-[#31343E] rounded-xl p-4 sm:p-5 space-y-4"
    >
      {/* Fila 1: Presets de período + restablecer */}
      <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3">
        <div className="flex flex-wrap items-center gap-2">
          {PRESET_OPTIONS.map((option) => (
            <button
              key={option.key}
              type="button"
              onClick={() => onSelectPreset(option.key)}
              className={cn(
                'min-h-[44px] px-3.5 py-2 rounded-lg text-sm font-semibold transition-colors cursor-pointer border',
                preset === option.key
                  ? 'bg-[#258653] border-[#258653] text-white'
                  : 'bg-[#17181C] border-[#31343E] text-[#C5C8D1] hover:text-white hover:border-[#4B5060]'
              )}
            >
              {option.label}
            </button>
          ))}
        </div>

        {hasCustomFilters && (
          <button
            type="button"
            onClick={onReset}
            className="min-h-[44px] px-3.5 py-2 rounded-lg text-sm font-semibold bg-[#17181C] border border-[#31343E] text-[#C5C8D1] hover:text-white hover:border-[#4B5060] inline-flex items-center justify-center gap-2 self-start lg:self-auto cursor-pointer transition-colors"
          >
            <RotateCcw className="h-4 w-4" strokeWidth={1.75} />
            <span>Restablecer filtros</span>
          </button>
        )}
      </div>

      {/* Fila 2: Rango de fechas + filtros dimensionales */}
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-5 gap-3 pt-3 border-t border-[#31343E]">
        <div className="space-y-1.5">
          <label
            htmlFor="stats-from-date"
            className="flex items-center gap-1.5 text-sm font-semibold text-[#C5C8D1]"
          >
            <Calendar className="h-4 w-4 text-[#9497A1]" strokeWidth={1.75} />
            <span>Desde</span>
          </label>
          <input
            id="stats-from-date"
            type="date"
            value={queryParams.fromDate}
            max={queryParams.toDate}
            onChange={(e) => {
              if (e.target.value) {
                onChangeDateRange(e.target.value, queryParams.toDate)
              }
            }}
            className="w-full min-h-[44px] px-3 py-2 rounded-lg bg-[#17181C] border border-[#31343E] text-[#F2F3F5] text-base sm:text-sm focus:outline-none focus:border-[#258653]"
          />
        </div>

        <div className="space-y-1.5">
          <label
            htmlFor="stats-to-date"
            className="flex items-center gap-1.5 text-sm font-semibold text-[#C5C8D1]"
          >
            <Calendar className="h-4 w-4 text-[#9497A1]" strokeWidth={1.75} />
            <span>Hasta</span>
          </label>
          <input
            id="stats-to-date"
            type="date"
            value={queryParams.toDate}
            min={queryParams.fromDate}
            onChange={(e) => {
              if (e.target.value) {
                onChangeDateRange(queryParams.fromDate, e.target.value)
              }
            }}
            className="w-full min-h-[44px] px-3 py-2 rounded-lg bg-[#17181C] border border-[#31343E] text-[#F2F3F5] text-base sm:text-sm focus:outline-none focus:border-[#258653]"
          />
        </div>

        <div className="space-y-1.5">
          <label
            htmlFor="stats-court-filter"
            className="flex items-center gap-1.5 text-sm font-semibold text-[#C5C8D1]"
          >
            <Filter className="h-4 w-4 text-[#9497A1]" strokeWidth={1.75} />
            <span>Cancha</span>
          </label>
          <select
            id="stats-court-filter"
            value={queryParams.courtId ?? ''}
            onChange={(e) => onChangeCourtId(e.target.value)}
            className="w-full min-h-[44px] px-3 py-2 rounded-lg bg-[#17181C] border border-[#31343E] text-[#F2F3F5] text-base sm:text-sm focus:outline-none focus:border-[#258653]"
          >
            <option value="">Todas las canchas</option>
            {courts.map((court) => (
              <option key={court.id} value={court.id}>
                {court.name}
              </option>
            ))}
          </select>
        </div>

        <div className="space-y-1.5">
          <label
            htmlFor="stats-sport-filter"
            className="flex items-center gap-1.5 text-sm font-semibold text-[#C5C8D1]"
          >
            <Filter className="h-4 w-4 text-[#9497A1]" strokeWidth={1.75} />
            <span>Deporte</span>
          </label>
          <select
            id="stats-sport-filter"
            value={queryParams.sportId ?? ''}
            onChange={(e) => onChangeSportId(e.target.value)}
            className="w-full min-h-[44px] px-3 py-2 rounded-lg bg-[#17181C] border border-[#31343E] text-[#F2F3F5] text-base sm:text-sm focus:outline-none focus:border-[#258653]"
          >
            <option value="">Todos los deportes</option>
            {sports.map((sport) => (
              <option key={sport.id} value={sport.id}>
                {sport.name}
              </option>
            ))}
          </select>
        </div>

        <div className="space-y-1.5">
          <label
            htmlFor="stats-activity-filter"
            className="flex items-center gap-1.5 text-sm font-semibold text-[#C5C8D1]"
          >
            <Filter className="h-4 w-4 text-[#9497A1]" strokeWidth={1.75} />
            <span>Tipo de actividad</span>
          </label>
          <select
            id="stats-activity-filter"
            value={queryParams.activityType}
            onChange={(e) => onChangeActivityType(e.target.value as StatisticsActivityType)}
            className="w-full min-h-[44px] px-3 py-2 rounded-lg bg-[#17181C] border border-[#31343E] text-[#F2F3F5] text-base sm:text-sm focus:outline-none focus:border-[#258653]"
          >
            <option value="all">Todas las actividades</option>
            <option value="bookings">Turnos regulares</option>
            <option value="events">Eventos</option>
            <option value="tournaments">Torneos</option>
          </select>
        </div>
      </div>

      {/* Nota clara del criterio único por fecha de actividad */}
      <div className="flex items-center gap-2 text-sm text-[#9497A1] pt-1">
        <Info className="h-4 w-4 shrink-0 text-[#4ADE80]" strokeWidth={1.75} />
        <span>
          Los datos corresponden a las actividades programadas o realizadas dentro del rango de
          fechas seleccionado, junto con todos sus pagos y reembolsos asociados.
        </span>
      </div>
    </section>
  )
}
