import React from 'react'
import { AlertCircle, Banknote, CalendarRange, CheckCircle2, Phone, Repeat, Trophy, Wrench } from 'lucide-react'
import {
  TIMELINE_CONFIG,
  calculateSlotLayout,
  type DraggedBookingData,
} from '../../types/timeline.types'
import type { GridBookingItem } from '../../types'

interface TimelineBookingCardProps {
  booking: GridBookingItem
  dateStr: string
  startHour?: number
  endHour?: number
  onSelectBooking: (bookingId: string) => void
  onDragStart: (e: React.DragEvent, data: DraggedBookingData) => void
  onDragEnd: () => void
}

export const TimelineBookingCard: React.FC<TimelineBookingCardProps> = ({
  booking,
  dateStr,
  startHour = TIMELINE_CONFIG.startHour,
  endHour = TIMELINE_CONFIG.endHour,
  onSelectBooking,
  onDragStart,
  onDragEnd,
}) => {
  const { leftPx, widthPx, durationMinutes, timeRange, clippedStart, clippedEnd } =
    calculateSlotLayout(
      booking.startTimeUtc,
      booking.endTimeUtc,
      dateStr,
      startHour,
      endHour
    )

  const isBlocked = booking.status === 'blocked'
  const isTournamentMatch = Boolean(booking.tournamentMatchId)
  const isEvent = Boolean(booking.eventId)
  const isDraggable = !clippedStart && !clippedEnd && booking.status !== 'completed' && !isEvent
  const totalPrice = booking.totalPrice || 0
  const deposit = booking.depositAmount || 0
  const balance = Math.max(0, totalPrice - deposit)
  const isSettledStatus = booking.status === 'confirmed' || booking.status === 'completed'
  const isFullyBonified =
    !isBlocked && !isEvent && !isTournamentMatch && totalPrice <= 0 && isSettledStatus
  const isPaidInFull = !isBlocked && balance === 0 && (totalPrice > 0 || isSettledStatus)
  const isPartiallyPaid = !isBlocked && deposit > 0 && balance > 0

  // Separación física lateral para que turnos pegados tengan un gutter claro
  const gutterPx = 1.5
  const adjustedLeft = leftPx + gutterPx
  const adjustedWidth = Math.max(28, widthPx - gutterPx * 2)

  // Datos para el payload de arrastre (tanto turnos como bloqueos operativos)
  const handleDragStartInternal = (e: React.DragEvent) => {
    if (!isDraggable) return
    const fullDurationMinutes = Math.max(
      15,
      Math.round(
        (new Date(booking.endTimeUtc).getTime() - new Date(booking.startTimeUtc).getTime()) /
          60000
      )
    )
    const dragData: DraggedBookingData = {
      bookingId: booking.id,
      courtId: booking.courtId,
      customerName: isBlocked ? booking.notes || 'Bloqueo Operativo' : booking.customerName,
      customerPhone: booking.customerPhone,
      originalDateStr: dateStr,
      originalStartTime: booking.startTimeUtc,
      durationMinutes: fullDurationMinutes || durationMinutes,
      slotsCount: Math.ceil((fullDurationMinutes || durationMinutes) / 15),
      isBlocked,
      notes: booking.notes,
    }
    onDragStart(e, dragData)
  }

  // Estilos y simbología según estado operativo
  let cardClasses = 'bg-[#22242B] border border-[#31343E] text-[#F2F3F5]'
  let badgeBg = 'bg-[#31343E]'
  let symbolIcon = <AlertCircle className="h-3.5 w-3.5 text-[#9497A1]" strokeWidth={2.5} />
  let statusTooltip = 'Sin Seña / Pendiente'

  if (isBlocked) {
    cardClasses = 'bg-[#17181C] text-[#9497A1] border border-[#31343E]/80 shadow-sm'
    badgeBg = 'bg-[#22242B]'
    symbolIcon = <Wrench className="h-3.5 w-3.5 text-[#D46211]" strokeWidth={2.5} />
    statusTooltip = 'Mantenimiento / Bloqueo Operativo'
  } else if (isEvent) {
    cardClasses = 'bg-[#1D3B32] text-white border-2 border-[#4ADE80]/80 shadow-md hover:border-white/60'
    badgeBg = 'bg-[#258653]'
    symbolIcon = <CalendarRange className="h-3.5 w-3.5 text-white" strokeWidth={2.25} />
    statusTooltip = `Evento Especial: ${booking.eventTitle || booking.customerName}`
  } else if (isTournamentMatch) {
    cardClasses = 'bg-[#164734] text-white border border-[#258653] shadow-md hover:border-white/40'
    badgeBg = 'bg-[#258653]'
    symbolIcon = <Trophy className="h-3.5 w-3.5 text-white" strokeWidth={2.25} />
    statusTooltip = `Torneo: ${booking.tournamentName || 'Partido oficial'}`
  } else if (isPaidInFull) {
    cardClasses = 'bg-[#327357] text-white border border-[#3E8967] shadow-md hover:border-white/40'
    badgeBg = 'bg-[#23583E]'
    symbolIcon = <CheckCircle2 className="h-3.5 w-3.5 text-white" strokeWidth={2.5} />
    statusTooltip = isFullyBonified
      ? booking.couponCodeSnapshot
        ? `Bonificado 100% (Cupón ${booking.couponCodeSnapshot})`
        : 'Bonificado 100% (Confirmado)'
      : 'Pagado Total'
  } else if (isPartiallyPaid) {
    cardClasses = 'bg-[#D46211] text-white border border-[#E57627] shadow-md hover:border-white/40'
    badgeBg = 'bg-[#A24808]'
    symbolIcon = <Banknote className="h-3.5 w-3.5 text-white" strokeWidth={2.5} />
    statusTooltip = 'Señado (Saldo pendiente)'
  } else {
    cardClasses = 'bg-[#22242B] text-[#F2F3F5] border-2 border-[#D46211] shadow-md hover:border-white/40'
    badgeBg = 'bg-[#D46211]/20'
    symbolIcon = <AlertCircle className="h-3.5 w-3.5 text-[#D46211]" strokeWidth={2.5} />
    statusTooltip = 'Sin Seña'
  }

  return (
    <div
      style={{
        left: `${adjustedLeft}px`,
        width: `${adjustedWidth}px`,
        ...(isBlocked
          ? {
              backgroundImage:
                'repeating-linear-gradient(45deg, #17181C, #17181C 8px, #22242B 8px, #22242B 16px)',
            }
          : {}),
      }}
      draggable={isDraggable}
      onDragStart={handleDragStartInternal}
      onDragEnd={onDragEnd}
      onClick={(e) => {
        e.stopPropagation()
        onSelectBooking(booking.id)
      }}
      className={`absolute top-1.5 bottom-1.5 z-10 rounded-xl p-2.5 flex flex-col justify-between transition-all select-none overflow-hidden ${
        isDraggable
          ? 'cursor-grab active:cursor-grabbing hover:scale-[1.01] hover:shadow-lg'
          : 'cursor-pointer hover:border-[#D46211]/80 hover:shadow-md'
      } ${cardClasses}`}
      title={
        isBlocked
          ? `Bloqueo: ${booking.notes || 'Mantenimiento'} (${timeRange}) — Arrastrar para mover o click para gestionar`
          : `${booking.customerName} (${timeRange}) - ${statusTooltip}`
      }
    >
      {/* Línea Superior: Simbología de estado y Rango Horario Ampliado */}
      <div className="flex items-center justify-between gap-1.5 shrink-0">
        <div
          className={`h-5 w-5 rounded-md flex items-center justify-center shrink-0 shadow-xs ${badgeBg}`}
          title={statusTooltip}
        >
          {symbolIcon}
        </div>
        <span className="font-mono text-sm font-bold text-white tracking-tight shrink-0 drop-shadow-xs">
          {timeRange}
        </span>
      </div>

      {/* Centro: Nombre del Titular o Razón de Bloqueo */}
      <div className="py-1 min-w-0">
        <div className="font-headline text-sm font-bold text-white truncate leading-tight">
          {isBlocked
            ? booking.notes || 'Bloqueo técnico'
            : isEvent
            ? booking.eventTitle || booking.customerName
            : booking.customerName}
        </div>
        {!isBlocked && booking.customerPhone && (
          <div className="flex items-center gap-1.5 text-sm text-white/85 font-mono truncate mt-0.5">
            <Phone className="h-3 w-3 shrink-0 opacity-80" strokeWidth={2} />
            <span className="truncate">{booking.customerPhone}</span>
          </div>
        )}
      </div>

      {/* Línea Inferior: Disciplina Deportiva y Saldo financiero */}
      <div className="flex items-center justify-between text-sm pt-1 border-t border-black/15 text-white shrink-0">
        <span className="truncate text-sm font-semibold opacity-90">
          {isBlocked
            ? 'Bloqueo Operativo'
            : isEvent
              ? 'Evento Especial'
              : isTournamentMatch
                ? booking.tournamentName || 'Torneo'
                : booking.sportName || 'Turno'}
        </span>
        {!isBlocked && !isEvent && (
          <div className="flex items-center gap-1 font-mono font-bold text-sm shrink-0 pl-1">
            <span>
              {isFullyBonified
                ? 'Bonificado 100%'
                : isPaidInFull
                ? `$${totalPrice.toLocaleString('es-AR')}`
                : isPartiallyPaid
                ? `Resta $${balance.toLocaleString('es-AR')}`
                : `Debe $${totalPrice.toLocaleString('es-AR')}`}
            </span>
            {booking.isRecurring && (
              <span
                title={
                  booking.isLastInSeries && booking.seriesPosition && booking.seriesTotal
                    ? `Último turno de la tanda semanal (${booking.seriesPosition}/${booking.seriesTotal})`
                    : booking.seriesPosition && booking.seriesTotal
                      ? `Turno semanal ${booking.seriesPosition} de ${booking.seriesTotal}`
                      : 'Turno fijo semanal'
                }
                className={
                  booking.isLastInSeries
                    ? 'inline-flex items-center gap-0.5 px-1.5 py-0.5 rounded bg-[#D46211] text-white text-sm font-bold ml-1 shadow-sm'
                    : 'inline-flex items-center gap-0.5 px-1 py-0.5 rounded bg-black/25 text-white/95 text-sm font-bold ml-0.5'
                }
              >
                <Repeat className="h-2.5 w-2.5 shrink-0" strokeWidth={2} />
                {booking.seriesPosition && booking.seriesTotal && (
                  <span>
                    {booking.seriesPosition}/{booking.seriesTotal}
                    {booking.isLastInSeries ? ' Último' : ''}
                  </span>
                )}
              </span>
            )}
          </div>
        )}
      </div>
    </div>
  )
}
