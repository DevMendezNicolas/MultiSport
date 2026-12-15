import React, { useMemo } from 'react'
import { useSearchParams } from 'react-router-dom'
import axios from 'axios'
import {
  BarChart3,
  Building2,
  RefreshCw,
  TicketPercent,
  Trophy,
} from 'lucide-react'
import { cn } from '@/lib/utils'
import {
  useStatisticsCourtsSports,
  useStatisticsCustomersCoupons,
  useStatisticsOverview,
  useStatisticsTournamentsEvents,
} from '../hooks/useStatistics'
import type {
  StatisticsActivityType,
  StatisticsPresetKey,
  StatisticsQueryParams,
  StatisticsTabKey,
} from '../types'
import { computePresetDateRange } from '../utils/statisticsFormatters'
import { CourtsSportsTab } from '../components/CourtsSportsTab'
import { CustomersCouponsTab } from '../components/CustomersCouponsTab'
import { OverviewTab } from '../components/OverviewTab'
import { StatisticsFilterBar } from '../components/StatisticsFilterBar'
import {
  StatisticsErrorState,
  StatisticsLoadingSkeleton,
} from '../components/StatisticsVisualPrimitives'
import { TournamentsEventsTab } from '../components/TournamentsEventsTab'

const VALID_TABS: StatisticsTabKey[] = [
  'overview',
  'courts-sports',
  'tournaments-events',
  'customers-coupons',
]

const VALID_PRESETS: StatisticsPresetKey[] = [
  'today',
  'week',
  'month',
  'quarter',
  'year',
  'custom',
]

const VALID_ACTIVITIES: StatisticsActivityType[] = [
  'all',
  'bookings',
  'events',
  'tournaments',
]

const TABS: Array<{
  key: StatisticsTabKey
  label: string
  icon: React.ComponentType<{ className?: string; strokeWidth?: number }>
}> = [
  { key: 'overview', label: 'Resumen General', icon: BarChart3 },
  { key: 'courts-sports', label: 'Canchas y Deportes', icon: Building2 },
  { key: 'tournaments-events', label: 'Torneos y Eventos', icon: Trophy },
  { key: 'customers-coupons', label: 'Clientes y Cupones', icon: TicketPercent },
]

function extractErrorMessage(error: unknown): string {
  if (axios.isAxiosError(error)) {
    const data = error.response?.data as { detail?: string; title?: string } | undefined
    if (data?.detail) return data.detail
    if (data?.title) return data.title
  }
  return 'Ocurrió un error al consultar las estadísticas del complejo.'
}

export const StatisticsPage: React.FC = () => {
  const [searchParams, setSearchParams] = useSearchParams()

  const defaultMonthRange = useMemo(() => computePresetDateRange('month'), [])

  const activeTab: StatisticsTabKey = VALID_TABS.includes(
    searchParams.get('tab') as StatisticsTabKey
  )
    ? (searchParams.get('tab') as StatisticsTabKey)
    : 'overview'

  const preset: StatisticsPresetKey = VALID_PRESETS.includes(
    searchParams.get('preset') as StatisticsPresetKey
  )
    ? (searchParams.get('preset') as StatisticsPresetKey)
    : 'month'

  const fromDate = searchParams.get('fromDate') || defaultMonthRange.fromDate
  const toDate = searchParams.get('toDate') || defaultMonthRange.toDate

  const courtId = searchParams.get('courtId') || undefined
  const sportId = searchParams.get('sportId') || undefined

  const activityType: StatisticsActivityType = VALID_ACTIVITIES.includes(
    searchParams.get('activityType') as StatisticsActivityType
  )
    ? (searchParams.get('activityType') as StatisticsActivityType)
    : 'all'

  const queryParams: StatisticsQueryParams = useMemo(
    () => ({
      fromDate,
      toDate,
      courtId,
      sportId,
      activityType,
    }),
    [fromDate, toDate, courtId, sportId, activityType]
  )

  const hasCustomFilters =
    preset !== 'month' ||
    Boolean(courtId) ||
    Boolean(sportId) ||
    activityType !== 'all'

  const updateParams = (updates: Record<string, string | null>) => {
    const next = new URLSearchParams(searchParams)
    next.delete('dateBasis')
    for (const [key, value] of Object.entries(updates)) {
      if (value === null || value === '') {
        next.delete(key)
      } else {
        next.set(key, value)
      }
    }
    setSearchParams(next, { replace: true })
  }

  const handleSelectTab = (tab: StatisticsTabKey) => {
    updateParams({ tab })
  }

  const handleSelectPreset = (nextPreset: StatisticsPresetKey) => {
    if (nextPreset === 'custom') {
      updateParams({ preset: 'custom' })
      return
    }
    const range = computePresetDateRange(nextPreset)
    updateParams({
      preset: nextPreset,
      fromDate: range.fromDate,
      toDate: range.toDate,
    })
  }

  const handleChangeDateRange = (nextFrom: string, nextTo: string) => {
    updateParams({
      preset: 'custom',
      fromDate: nextFrom,
      toDate: nextTo < nextFrom ? nextFrom : nextTo,
    })
  }

  const handleReset = () => {
    const range = computePresetDateRange('month')
    setSearchParams(
      {
        tab: activeTab,
        preset: 'month',
        fromDate: range.fromDate,
        toDate: range.toDate,
        activityType: 'all',
      },
      { replace: true }
    )
  }

  const overviewQuery = useStatisticsOverview(queryParams, activeTab === 'overview')
  const courtsSportsQuery = useStatisticsCourtsSports(
    queryParams,
    activeTab === 'courts-sports'
  )
  const tournamentsEventsQuery = useStatisticsTournamentsEvents(
    queryParams,
    activeTab === 'tournaments-events'
  )
  const customersCouponsQuery = useStatisticsCustomersCoupons(
    queryParams,
    activeTab === 'customers-coupons'
  )

  const activeQuery =
    activeTab === 'overview'
      ? overviewQuery
      : activeTab === 'courts-sports'
        ? courtsSportsQuery
        : activeTab === 'tournaments-events'
          ? tournamentsEventsQuery
          : customersCouponsQuery

  return (
    <div className="space-y-6 pb-8 max-w-full overflow-x-hidden">
      {/* Cabecera */}
      <header className="flex flex-col sm:flex-row sm:items-center justify-between gap-4 border-b border-[#31343E] pb-4">
        <div>
          <h1 className="text-2xl sm:text-3xl font-headline font-black uppercase tracking-tight text-[#F2F3F5]">
            Estadísticas del Complejo
          </h1>
          <p className="text-sm text-[#9497A1] mt-1">
            Ingresos, saldos pendientes, retenciones por cancelación y ocupación de canchas,
            torneos, eventos, clientes y cupones.
          </p>
        </div>

        <button
          type="button"
          onClick={() => void activeQuery.refetch()}
          disabled={activeQuery.isFetching}
          className="min-h-[44px] px-4 py-2 rounded-xl bg-[#22242B] hover:bg-[#2A2D36] border border-[#31343E] text-sm font-bold text-[#F2F3F5] inline-flex items-center justify-center gap-2 self-start sm:self-auto transition-colors cursor-pointer disabled:opacity-60"
        >
          <RefreshCw
            className={cn('h-4 w-4 text-[#4ADE80]', activeQuery.isFetching && 'animate-spin')}
            strokeWidth={2}
          />
          <span>Actualizar datos</span>
        </button>
      </header>

      {/* Filtros globales sincronizados con la URL */}
      <StatisticsFilterBar
        preset={preset}
        queryParams={queryParams}
        onSelectPreset={handleSelectPreset}
        onChangeDateRange={handleChangeDateRange}
        onChangeCourtId={(id) => updateParams({ courtId: id || null })}
        onChangeSportId={(id) => updateParams({ sportId: id || null })}
        onChangeActivityType={(type) => updateParams({ activityType: type })}
        onReset={handleReset}
        hasCustomFilters={hasCustomFilters}
      />

      {/* Navegación interna por pestañas */}
      <nav
        aria-label="Secciones de estadísticas"
        className="flex flex-wrap gap-2 border-b border-[#31343E] pb-3"
      >
        {TABS.map((tab) => {
          const Icon = tab.icon
          const isSelected = activeTab === tab.key
          return (
            <button
              key={tab.key}
              type="button"
              onClick={() => handleSelectTab(tab.key)}
              aria-current={isSelected ? 'page' : undefined}
              className={cn(
                'min-h-[44px] px-4 py-2.5 rounded-xl text-sm font-bold inline-flex items-center gap-2 transition-colors cursor-pointer border',
                isSelected
                  ? 'bg-[#258653] border-[#258653] text-white shadow-sm'
                  : 'bg-[#22242B] border-[#31343E] text-[#C5C8D1] hover:text-white hover:border-[#4B5060]'
              )}
            >
              <Icon className="h-4 w-4 shrink-0" strokeWidth={1.75} />
              <span>{tab.label}</span>
            </button>
          )
        })}
      </nav>

      {/* Contenido de la pestaña activa */}
      {activeQuery.isPending ? (
        <StatisticsLoadingSkeleton />
      ) : activeQuery.isError ? (
        <StatisticsErrorState
          message={extractErrorMessage(activeQuery.error)}
          onRetry={() => void activeQuery.refetch()}
        />
      ) : (
        <div className={cn(activeQuery.isFetching && 'opacity-80 transition-opacity')}>
          {activeTab === 'overview' && overviewQuery.data && (
            <OverviewTab data={overviewQuery.data} />
          )}
          {activeTab === 'courts-sports' && courtsSportsQuery.data && (
            <CourtsSportsTab data={courtsSportsQuery.data} />
          )}
          {activeTab === 'tournaments-events' && tournamentsEventsQuery.data && (
            <TournamentsEventsTab data={tournamentsEventsQuery.data} />
          )}
          {activeTab === 'customers-coupons' && customersCouponsQuery.data && (
            <CustomersCouponsTab data={customersCouponsQuery.data} />
          )}
        </div>
      )}
    </div>
  )
}
