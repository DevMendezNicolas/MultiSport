import React, { useState } from 'react'
import {
  AlertTriangle,
  Calculator,
  CheckCircle2,
  ChevronDown,
  ChevronUp,
  Clock,
  Moon,
  RefreshCw,
} from 'lucide-react'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import type {
  EventAvailabilityResponse,
  EventDiscountType,
  EventReferencePriceResponse,
} from '../types'

export interface CustomPricingPreview {
  baseCost: number
  surchargePercentage: number
  surchargeAmount: number
  discountType: EventDiscountType | null
  discountValue: number
  discountAmount: number
  finalPrice: number
  errorMessage?: string | null
}

interface EventPricingSummaryCardProps {
  selectedCourtsCount: number
  canEvaluateSchedule: boolean
  scheduleErrorMessage?: string | null
  availability?: EventAvailabilityResponse
  isCheckingAvailability: boolean
  availabilityErrorMessage?: string | null
  customPricing: CustomPricingPreview
  paidAmount?: number
  referencePrice?: EventReferencePriceResponse | null
  isLoadingReferencePrice: boolean
  isReferenceStale: boolean
  onRequestReferencePrice: () => void
}

const formatCurrency = (value: number, maxFractionDigits = 2) =>
  new Intl.NumberFormat('es-AR', {
    style: 'currency',
    currency: 'ARS',
    maximumFractionDigits: maxFractionDigits,
  }).format(value)

export const EventPricingSummaryCard: React.FC<EventPricingSummaryCardProps> = ({
  selectedCourtsCount,
  canEvaluateSchedule,
  scheduleErrorMessage,
  availability,
  isCheckingAvailability,
  availabilityErrorMessage,
  customPricing,
  paidAmount = 0,
  referencePrice,
  isLoadingReferencePrice,
  isReferenceStale,
  onRequestReferencePrice,
}) => {
  const [showCourtBreakdown, setShowCourtBreakdown] = useState(false)

  return (
    <div className="space-y-4 sticky top-20">
      {/* Bloque 1: Disponibilidad de canchas */}
      <div className="bg-[#22242B] border border-[#31343E] rounded-2xl p-5 space-y-3">
        <div className="flex items-center justify-between border-b border-[#31343E] pb-2.5">
          <h2 className="text-base font-headline font-bold text-[#F2F3F5]">
            Disponibilidad de canchas
          </h2>
          {availability && (
            <span className="text-sm font-mono font-bold text-[#9497A1]">
              {(availability.totalMinutes / 60).toFixed(
                availability.totalMinutes % 60 === 0 ? 0 : 2
              )}{' '}
              hs
            </span>
          )}
        </div>

        {selectedCourtsCount === 0 ? (
          <p className="text-sm text-[#9497A1]">
            Seleccioná al menos una cancha y un rango horario válido para verificar disponibilidad.
          </p>
        ) : scheduleErrorMessage ? (
          <div className="p-3 rounded-xl bg-red-950/40 border border-red-500/40 text-sm text-red-200 flex items-start gap-2.5">
            <AlertTriangle className="h-4 w-4 text-red-400 shrink-0 mt-0.5" strokeWidth={2} />
            <span>{scheduleErrorMessage}</span>
          </div>
        ) : availabilityErrorMessage ? (
          <div className="p-3 rounded-xl bg-red-950/40 border border-red-500/40 text-sm text-red-200 flex items-start gap-2.5">
            <AlertTriangle className="h-4 w-4 text-red-400 shrink-0 mt-0.5" strokeWidth={2} />
            <span>{availabilityErrorMessage}</span>
          </div>
        ) : isCheckingAvailability && !availability ? (
          <Skeleton className="h-14 w-full rounded-xl bg-[#17181C]" />
        ) : availability ? (
          availability.hasConflicts ? (
            <div className="p-3.5 rounded-xl bg-red-950/40 border border-red-500/50 space-y-2">
              <div className="flex items-center gap-2 text-sm font-bold text-red-300">
                <AlertTriangle className="h-4 w-4 shrink-0" strokeWidth={2} />
                <span>Conflictos detectados</span>
              </div>
              <ul className="space-y-1.5 text-sm text-red-200">
                {availability.conflicts.map((conflict, idx) => (
                  <li key={`${conflict.courtId}-${idx}`} className="leading-snug">
                    {conflict.description}
                  </li>
                ))}
              </ul>
            </div>
          ) : (
            <div className="p-3 rounded-xl bg-[#258653]/15 border border-[#258653]/40 flex items-center gap-2 text-sm font-bold text-[#4ADE80]">
              <CheckCircle2 className="h-4 w-4 shrink-0" strokeWidth={2} />
              <span>
                {selectedCourtsCount === 1
                  ? 'La cancha está disponible en el horario indicado'
                  : `Las ${selectedCourtsCount} canchas están disponibles en el horario indicado`}
              </span>
            </div>
          )
        ) : null}
      </div>

      {/* Bloque 2: Resumen económico manual (autoritativo) */}
      <div className="bg-[#22242B] border border-[#31343E] rounded-2xl p-5 space-y-3 text-sm">
        <div className="border-b border-[#31343E] pb-2.5">
          <h2 className="text-base font-headline font-bold text-[#F2F3F5]">
            Resumen económico del evento
          </h2>
          <p className="text-sm text-[#9497A1] mt-0.5">
            Calculado sobre el precio base que definiste manualmente
          </p>
        </div>

        <div className="space-y-2">
          <div className="flex items-center justify-between text-[#9497A1]">
            <span>Precio base manual</span>
            <span className="font-bold text-[#F2F3F5]">
              {customPricing.baseCost > 0 ? formatCurrency(customPricing.baseCost) : 'Sin definir'}
            </span>
          </div>

          {customPricing.surchargeAmount > 0 && (
            <div className="flex items-center justify-between text-[#9497A1]">
              <span>Recargo ({customPricing.surchargePercentage}%)</span>
              <span className="font-bold text-[#F59E0B]">
                + {formatCurrency(customPricing.surchargeAmount)}
              </span>
            </div>
          )}

          {customPricing.discountAmount > 0 && (
            <div className="flex items-center justify-between text-[#9497A1]">
              <span>
                Descuento{' '}
                {customPricing.discountType === 'percentage'
                  ? `(${customPricing.discountValue}%)`
                  : '(fijo)'}
              </span>
              <span className="font-bold text-[#4ADE80]">
                - {formatCurrency(customPricing.discountAmount)}
              </span>
            </div>
          )}

          <div className="pt-2.5 border-t border-[#31343E] flex items-center justify-between">
            <span className="font-headline font-bold text-[#F2F3F5]">Precio final del evento</span>
            <span
              className={cn(
                'text-xl font-headline font-black',
                customPricing.finalPrice < 0 ? 'text-red-400' : 'text-[#4ADE80]'
              )}
            >
              {customPricing.baseCost > 0 ? formatCurrency(customPricing.finalPrice) : '$0'}
            </span>
          </div>

          {paidAmount > 0 && (
            <div className="pt-2 border-t border-[#31343E]/60 flex items-center justify-between text-[#9497A1]">
              <span>Ya abonado</span>
              <span className="font-bold text-[#F2F3F5]">{formatCurrency(paidAmount)}</span>
            </div>
          )}
        </div>

        {customPricing.errorMessage && (
          <div className="p-3 rounded-xl bg-red-950/40 border border-red-500/40 text-sm text-red-200 flex items-start gap-2">
            <AlertTriangle className="h-4 w-4 text-red-400 shrink-0 mt-0.5" strokeWidth={2} />
            <span>{customPricing.errorMessage}</span>
          </div>
        )}
      </div>

      {/* Bloque 3: Herramienta opcional de precio de referencia (separada visual y funcionalmente) */}
      <div className="bg-[#17181C] border border-[#31343E] rounded-2xl p-5 space-y-3.5">
        <div className="space-y-1">
          <div className="flex items-center gap-2 text-base font-headline font-bold text-[#F2F3F5]">
            <Calculator className="h-4 w-4 text-[#258653] shrink-0" strokeWidth={2} />
            <span>Precio de referencia (opcional)</span>
          </div>
          <p className="text-sm text-[#9497A1]">
            Consultá cuánto costaría alquilar estas canchas como turnos regulares en la misma fecha y horario. No modifica tu precio manual.
          </p>
        </div>

        <button
          type="button"
          disabled={!canEvaluateSchedule || selectedCourtsCount === 0 || isLoadingReferencePrice}
          onClick={onRequestReferencePrice}
          className="w-full min-h-[44px] px-4 py-2.5 rounded-xl bg-[#22242B] hover:bg-[#2B2E36] border border-[#31343E] hover:border-[#258653] disabled:opacity-45 text-sm font-bold text-[#F2F3F5] inline-flex items-center justify-center gap-2 transition-colors cursor-pointer"
        >
          {isLoadingReferencePrice ? (
            <>
              <RefreshCw className="h-4 w-4 animate-spin" strokeWidth={2} />
              <span>Calculando referencia...</span>
            </>
          ) : referencePrice ? (
            <>
              <RefreshCw className="h-4 w-4 text-[#4ADE80]" strokeWidth={2} />
              <span>
                {isReferenceStale
                  ? 'Actualizar precio de referencia'
                  : 'Recalcular precio de referencia'}
              </span>
            </>
          ) : (
            <>
              <Calculator className="h-4 w-4 text-[#4ADE80]" strokeWidth={2} />
              <span>Consultar precio de referencia</span>
            </>
          )}
        </button>

        {referencePrice && (
          <div className="space-y-3 pt-1">
            {isReferenceStale && (
              <div className="p-3 rounded-xl bg-[#D46211]/15 border border-[#D46211]/50 text-sm text-[#F59E0B] flex items-start gap-2">
                <AlertTriangle className="h-4 w-4 shrink-0 mt-0.5" strokeWidth={2} />
                <span>
                  Cambiaste la fecha, el horario o las canchas seleccionadas. Volvé a consultar para actualizar la referencia.
                </span>
              </div>
            )}

            <div
              className={cn(
                'p-4 rounded-xl bg-[#22242B] border border-[#31343E] space-y-2',
                isReferenceStale && 'opacity-65'
              )}
            >
              <div className="flex items-center justify-between gap-2">
                <span className="text-sm font-semibold text-[#9497A1]">
                  Piso mínimo sugerido
                </span>
                <span className="text-xl font-headline font-black text-[#F2F3F5]">
                  {formatCurrency(referencePrice.recommendedBasePrice, 0)}
                </span>
              </div>

              <div className="flex items-center justify-between gap-2 text-sm text-[#9497A1]">
                <span>Equivalente exacto en turnos</span>
                <span className="font-mono font-semibold text-[#F2F3F5]">
                  {formatCurrency(referencePrice.exactBaseCost)}
                </span>
              </div>

              {referencePrice.courts.some((c) => c.hasOutsideOperatingHours) && (
                <div className="pt-1 flex items-center gap-1.5 text-sm text-[#F59E0B]">
                  <Moon className="h-4 w-4 shrink-0" strokeWidth={2} />
                  <span>Incluye franjas fuera del horario operativo (tarifa base de respaldo)</span>
                </div>
              )}

              {/* Toggle de desglose compacto por cancha */}
              <button
                type="button"
                onClick={() => setShowCourtBreakdown((v) => !v)}
                className="w-full pt-2 mt-1 border-t border-[#31343E] flex items-center justify-between text-sm font-semibold text-[#4ADE80] hover:text-white transition-colors cursor-pointer"
              >
                <span>
                  {showCourtBreakdown
                    ? 'Ocultar desglose por cancha'
                    : `Ver desglose por cancha (${referencePrice.courts.length})`}
                </span>
                {showCourtBreakdown ? (
                  <ChevronUp className="h-4 w-4" strokeWidth={2} />
                ) : (
                  <ChevronDown className="h-4 w-4" strokeWidth={2} />
                )}
              </button>

              {showCourtBreakdown && (
                <div className="space-y-2.5 pt-2">
                  {referencePrice.courts.map((court) => (
                    <div
                      key={court.courtId}
                      className="p-3 rounded-xl bg-[#17181C] border border-[#31343E] space-y-1.5"
                    >
                      <div className="flex items-center justify-between gap-2 text-sm">
                        <span className="font-bold text-[#F2F3F5] truncate">{court.courtName}</span>
                        <span className="font-bold text-[#F2F3F5] shrink-0">
                          {formatCurrency(court.calculatedBaseCost)}
                        </span>
                      </div>
                      <div className="space-y-1 pt-1 border-t border-[#31343E]/60">
                        {court.segments.map((seg, idx) => (
                          <div
                            key={`${court.courtId}-${seg.localDate}-${seg.startTime}-${idx}`}
                            className="flex items-center justify-between gap-2 text-sm text-[#9497A1]"
                          >
                            <span className="inline-flex items-center gap-1.5 min-w-0">
                              <Clock className="h-3.5 w-3.5 shrink-0" strokeWidth={1.75} />
                              <span className="font-mono text-[#F2F3F5]">
                                {seg.startTime}-{seg.endTime}
                              </span>
                              <span className="truncate">
                                ({seg.occupiedMinutes}m ·{' '}
                                {seg.isOutsideOperatingHours
                                  ? 'Fuera de horario'
                                  : seg.sportName || 'Franja'}
                                )
                              </span>
                            </span>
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
              )}
            </div>
          </div>
        )}
      </div>
    </div>
  )
}
