import React from 'react'
import { AlertTriangle, CheckCircle2, Clock, Moon } from 'lucide-react'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import type { EventQuoteResponse } from '../types'

interface EventPricingSummaryCardProps {
  quote?: EventQuoteResponse
  isLoading: boolean
  errorMessage?: string | null
  selectedCourtsCount: number
}

const formatCurrency = (value: number) =>
  new Intl.NumberFormat('es-AR', {
    style: 'currency',
    currency: 'ARS',
    maximumFractionDigits: 2,
  }).format(value)

export const EventPricingSummaryCard: React.FC<EventPricingSummaryCardProps> = ({
  quote,
  isLoading,
  errorMessage,
  selectedCourtsCount,
}) => {
  return (
    <div className="bg-[#22242B] border border-[#31343E] rounded-2xl p-5 space-y-4 sticky top-20">
      <div className="flex items-center justify-between border-b border-[#31343E] pb-3">
        <h2 className="text-base font-headline font-bold text-[#F2F3F5]">
          Resumen y Cotización
        </h2>
        {quote && (
          <span className="text-xs font-mono font-bold text-[#9497A1]">
            {(quote.totalMinutes / 60).toFixed(quote.totalMinutes % 60 === 0 ? 0 : 2)} hs
          </span>
        )}
      </div>

      {selectedCourtsCount === 0 ? (
        <p className="text-xs text-[#9497A1] py-4">
          Seleccioná al menos una cancha y un rango horario válido para calcular el costo base mínimo y verificar disponibilidad.
        </p>
      ) : errorMessage ? (
        <div className="p-3.5 rounded-xl bg-red-950/40 border border-red-500/40 text-xs text-red-200 flex items-start gap-2.5">
          <AlertTriangle className="h-4 w-4 text-red-400 shrink-0 mt-0.5" strokeWidth={2} />
          <span>{errorMessage}</span>
        </div>
      ) : isLoading && !quote ? (
        <div className="space-y-3">
          <Skeleton className="h-14 w-full rounded-xl bg-[#17181C]" />
          <Skeleton className="h-24 w-full rounded-xl bg-[#17181C]" />
          <Skeleton className="h-16 w-full rounded-xl bg-[#17181C]" />
        </div>
      ) : quote ? (
        <div className="space-y-4">
          {/* Estado de disponibilidad */}
          {quote.hasConflicts ? (
            <div className="p-3.5 rounded-xl bg-red-950/40 border border-red-500/50 space-y-2">
              <div className="flex items-center gap-2 text-xs font-bold text-red-300">
                <AlertTriangle className="h-4 w-4 shrink-0" strokeWidth={2} />
                <span>Conflictos de disponibilidad detectados</span>
              </div>
              <ul className="space-y-1.5 text-xs text-red-200">
                {quote.conflicts.map((conflict, idx) => (
                  <li key={`${conflict.courtId}-${idx}`} className="leading-snug">
                    {conflict.description}
                  </li>
                ))}
              </ul>
            </div>
          ) : (
            <div className="p-3 rounded-xl bg-[#258653]/15 border border-[#258653]/40 flex items-center gap-2 text-xs font-bold text-[#4ADE80]">
              <CheckCircle2 className="h-4 w-4 shrink-0" strokeWidth={2} />
              <span>Todas las canchas están disponibles en el rango indicado</span>
            </div>
          )}

          {/* Desglose por cancha */}
          <div className="space-y-3">
            {quote.courts.map((court) => (
              <div
                key={court.courtId}
                className="p-3.5 rounded-xl bg-[#17181C] border border-[#31343E] space-y-2"
              >
                <div className="flex items-center justify-between gap-2">
                  <div className="flex items-center gap-2 min-w-0">
                    <span className="text-xs font-bold text-[#F2F3F5] truncate">
                      {court.courtName}
                    </span>
                    {court.hasOutsideOperatingHours && (
                      <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded bg-[#D46211]/20 border border-[#D46211]/40 text-[10px] font-bold text-[#F59E0B] shrink-0">
                        <Moon className="h-3 w-3" strokeWidth={2} />
                        Fuera de horario
                      </span>
                    )}
                  </div>
                  <span className="text-xs font-bold text-[#F2F3F5] shrink-0">
                    {formatCurrency(court.calculatedBaseCost)}
                  </span>
                </div>

                <div className="space-y-1 pt-1 border-t border-[#31343E]/60">
                  {court.segments.map((seg, idx) => (
                    <div
                      key={`${court.courtId}-${seg.localDate}-${seg.startTime}-${idx}`}
                      className="flex items-center justify-between gap-2 text-[11px]"
                    >
                      <div className="flex items-center gap-1.5 text-[#9497A1] min-w-0">
                        <Clock className="h-3 w-3 shrink-0" strokeWidth={1.75} />
                        <span className="font-mono text-[#F2F3F5]">
                          {seg.startTime}-{seg.endTime}
                        </span>
                        <span className="truncate">
                          ({seg.occupiedMinutes}m ·{' '}
                          {seg.isOutsideOperatingHours
                            ? 'Tarifa base respaldo'
                            : seg.sportName || 'Franja'}
                          )
                        </span>
                      </div>
                      <span
                        className={cn(
                          'font-semibold shrink-0',
                          seg.isOutsideOperatingHours ? 'text-[#F59E0B]' : 'text-[#F2F3F5]'
                        )}
                      >
                        {formatCurrency(seg.segmentCost)}
                      </span>
                    </div>
                  ))}
                </div>
              </div>
            ))}
          </div>

          {/* Totales económicos */}
          <div className="pt-3 border-t border-[#31343E] space-y-2 text-xs">
            <div className="flex items-center justify-between text-[#9497A1]">
              <span>Costo base mínimo ({quote.courts.length} {quote.courts.length === 1 ? 'cancha' : 'canchas'})</span>
              <span className="font-bold text-[#F2F3F5]">{formatCurrency(quote.baseCost)}</span>
            </div>

            {quote.surchargeAmount > 0 && (
              <div className="flex items-center justify-between text-[#9497A1]">
                <span>Recargo ({quote.surchargePercentage}%)</span>
                <span className="font-bold text-[#F59E0B]">
                  + {formatCurrency(quote.surchargeAmount)}
                </span>
              </div>
            )}

            {quote.discountAmount > 0 && (
              <div className="flex items-center justify-between text-[#9497A1]">
                <span>
                  Descuento{' '}
                  {quote.discountType === 'percentage' ? `(${quote.discountValue}%)` : '(fijo)'}
                </span>
                <span className="font-bold text-[#4ADE80]">
                  - {formatCurrency(quote.discountAmount)}
                </span>
              </div>
            )}

            <div className="pt-2.5 border-t border-[#31343E] flex items-center justify-between">
              <span className="text-sm font-headline font-bold text-[#F2F3F5]">
                Precio final propuesto
              </span>
              <span className="text-xl font-headline font-black text-[#4ADE80]">
                {formatCurrency(quote.finalPrice)}
              </span>
            </div>
          </div>
        </div>
      ) : null}
    </div>
  )
}
