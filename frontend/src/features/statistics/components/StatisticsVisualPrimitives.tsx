import React from 'react'
import { AlertCircle, BarChart3, RefreshCw, TrendingDown, TrendingUp } from 'lucide-react'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import { formatSignedDelta } from '../utils/statisticsFormatters'

interface KpiCardProps {
  label: string
  value: string
  subtitle?: string
  deltaPercent?: number | null
  deltaComparisonLabel?: string
  icon: React.ComponentType<{ className?: string; strokeWidth?: number }>
  accent?: 'brand' | 'neutral' | 'warning' | 'danger'
}

export const KpiCard: React.FC<KpiCardProps> = ({
  label,
  value,
  subtitle,
  deltaPercent,
  deltaComparisonLabel,
  icon: Icon,
  accent = 'neutral',
}) => {
  const formattedDelta =
    deltaPercent !== undefined ? formatSignedDelta(deltaPercent) : null
  const isPositive = (deltaPercent ?? 0) > 0
  const isNegative = (deltaPercent ?? 0) < 0

  return (
    <div
      className={cn(
        'bg-[#22242B] border rounded-xl p-4 sm:p-5 flex flex-col justify-between gap-3 transition-colors',
        accent === 'brand' && 'border-[#258653]/60',
        accent === 'neutral' && 'border-[#31343E]',
        accent === 'warning' && 'border-[#D46211]/50',
        accent === 'danger' && 'border-red-800/60'
      )}
    >
      <div className="flex items-start justify-between gap-3">
        <span className="text-sm font-semibold text-[#C5C8D1] leading-snug">{label}</span>
        <div
          className={cn(
            'h-9 w-9 rounded-lg flex items-center justify-center shrink-0 border',
            accent === 'brand' && 'bg-[#258653]/15 border-[#258653]/40 text-[#4ADE80]',
            accent === 'neutral' && 'bg-[#17181C] border-[#31343E] text-[#9497A1]',
            accent === 'warning' && 'bg-[#D46211]/15 border-[#D46211]/40 text-[#F59E0B]',
            accent === 'danger' && 'bg-red-950/30 border-red-800/50 text-red-400'
          )}
        >
          <Icon className="h-4 w-4" strokeWidth={1.75} />
        </div>
      </div>

      <div className="space-y-1.5">
        <div className="text-2xl sm:text-3xl font-headline font-black text-[#F2F3F5] tracking-tight break-words">
          {value}
        </div>

        <div className="flex flex-wrap items-center gap-2">
          {formattedDelta !== null && (
            <span
              className={cn(
                'inline-flex items-center gap-1 px-2 py-0.5 rounded-md text-sm font-bold',
                isPositive && 'bg-[#258653]/20 text-[#4ADE80]',
                isNegative && 'bg-red-950/40 text-red-400',
                !isPositive && !isNegative && 'bg-[#17181C] text-[#9497A1]'
              )}
            >
              {isPositive && <TrendingUp className="h-3.5 w-3.5" strokeWidth={2} />}
              {isNegative && <TrendingDown className="h-3.5 w-3.5" strokeWidth={2} />}
              <span>{formattedDelta}</span>
            </span>
          )}
          {deltaComparisonLabel && (
            <span className="text-sm text-[#9497A1]">{deltaComparisonLabel}</span>
          )}
        </div>

        {subtitle && <p className="text-sm text-[#9497A1] leading-relaxed">{subtitle}</p>}
      </div>
    </div>
  )
}

export const StatisticsLoadingSkeleton: React.FC = () => (
  <div className="space-y-6" aria-busy="true" aria-label="Cargando estadísticas">
    <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-4">
      {[1, 2, 3, 4].map((item) => (
        <div
          key={item}
          className="bg-[#22242B] border border-[#31343E] rounded-xl p-5 space-y-4"
        >
          <div className="flex items-center justify-between">
            <Skeleton className="h-4 w-32 bg-[#31343E]" />
            <Skeleton className="h-9 w-9 rounded-lg bg-[#31343E]" />
          </div>
          <Skeleton className="h-8 w-40 bg-[#31343E]" />
          <Skeleton className="h-4 w-48 bg-[#31343E]" />
        </div>
      ))}
    </div>

    <div className="bg-[#22242B] border border-[#31343E] rounded-xl p-5 space-y-4">
      <Skeleton className="h-5 w-56 bg-[#31343E]" />
      <Skeleton className="h-72 w-full bg-[#17181C]" />
    </div>

    <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
      <div className="bg-[#22242B] border border-[#31343E] rounded-xl p-5 space-y-4">
        <Skeleton className="h-5 w-48 bg-[#31343E]" />
        <Skeleton className="h-60 w-full bg-[#17181C]" />
      </div>
      <div className="bg-[#22242B] border border-[#31343E] rounded-xl p-5 space-y-4">
        <Skeleton className="h-5 w-48 bg-[#31343E]" />
        <Skeleton className="h-60 w-full bg-[#17181C]" />
      </div>
    </div>
  </div>
)

interface StatisticsErrorStateProps {
  message: string
  onRetry: () => void
}

export const StatisticsErrorState: React.FC<StatisticsErrorStateProps> = ({
  message,
  onRetry,
}) => (
  <div className="bg-red-950/20 border border-red-800/50 rounded-xl p-6 flex flex-col sm:flex-row sm:items-center justify-between gap-4">
    <div className="flex items-start gap-3">
      <AlertCircle className="h-5 w-5 text-red-400 shrink-0 mt-0.5" strokeWidth={2} />
      <div className="space-y-1">
        <h3 className="text-base font-bold text-[#F2F3F5]">
          No pudimos cargar las estadísticas
        </h3>
        <p className="text-sm text-red-200/90">{message}</p>
      </div>
    </div>

    <button
      type="button"
      onClick={onRetry}
      className="min-h-[44px] px-4 py-2 rounded-lg bg-[#258653] hover:bg-[#1E6E44] text-white text-sm font-bold inline-flex items-center justify-center gap-2 shrink-0 transition-colors cursor-pointer"
    >
      <RefreshCw className="h-4 w-4" strokeWidth={2} />
      <span>Reintentar</span>
    </button>
  </div>
)

interface StatisticsEmptyStateProps {
  title: string
  description: string
}

export const StatisticsEmptyState: React.FC<StatisticsEmptyStateProps> = ({
  title,
  description,
}) => (
  <div className="bg-[#22242B] border border-[#31343E] rounded-xl p-8 text-center flex flex-col items-center justify-center gap-3">
    <div className="h-12 w-12 rounded-xl bg-[#17181C] border border-[#31343E] flex items-center justify-center text-[#9497A1]">
      <BarChart3 className="h-6 w-6" strokeWidth={1.75} />
    </div>
    <h3 className="text-base font-bold text-[#F2F3F5]">{title}</h3>
    <p className="text-sm text-[#9497A1] max-w-lg leading-relaxed">{description}</p>
  </div>
)
