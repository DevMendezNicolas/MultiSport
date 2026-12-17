import React, { useCallback, useEffect, useRef, useState } from 'react'
import {
  BarChart3,
  ChevronLeft,
  ChevronRight,
  DollarSign,
  Layers,
} from 'lucide-react'
import { cn } from '@/lib/utils'
import type { DailyGridCourtItem } from '../types'

interface CourtSelectorBarProps {
  courts: DailyGridCourtItem[]
  activeCourtId: string | null
  weeklyOccupancy: number
  weeklyProjectedIncome: number
  onSelectCourt: (courtId: string) => void
}

interface ScrollBounds {
  hasOverflow: boolean
  canScrollLeft: boolean
  canScrollRight: boolean
}

const DRAG_ACTIVATION_PX = 5

export const CourtSelectorBar: React.FC<CourtSelectorBarProps> = ({
  courts,
  activeCourtId,
  weeklyOccupancy,
  weeklyProjectedIncome,
  onSelectCourt,
}) => {
  const trackRef = useRef<HTMLDivElement>(null)
  const buttonRefs = useRef<Map<string, HTMLButtonElement>>(new Map())
  const dragStateRef = useRef({
    isDown: false,
    startX: 0,
    startScrollLeft: 0,
    hasDragged: false,
  })

  const [isGrabbing, setIsGrabbing] = useState(false)
  const [scrollBounds, setScrollBounds] = useState<ScrollBounds>({
    hasOverflow: false,
    canScrollLeft: false,
    canScrollRight: false,
  })

  const updateScrollBounds = useCallback(() => {
    const el = trackRef.current
    if (!el) return

    const maxScroll = Math.max(0, el.scrollWidth - el.clientWidth)
    const hasOverflow = maxScroll > 2
    const canScrollLeft = hasOverflow && el.scrollLeft > 2
    const canScrollRight = hasOverflow && el.scrollLeft < maxScroll - 2

    setScrollBounds((prev) =>
      prev.hasOverflow === hasOverflow &&
      prev.canScrollLeft === canScrollLeft &&
      prev.canScrollRight === canScrollRight
        ? prev
        : { hasOverflow, canScrollLeft, canScrollRight }
    )
  }, [])

  // Medición reactiva de overflow sin llamadas síncronas a setState en el cuerpo del effect
  useEffect(() => {
    const el = trackRef.current
    if (!el) return

    const rafId = window.requestAnimationFrame(() => updateScrollBounds())
    const observer = new ResizeObserver(() => updateScrollBounds())
    observer.observe(el)

    return () => {
      window.cancelAnimationFrame(rafId)
      observer.disconnect()
    }
  }, [courts.length, updateScrollBounds])

  // Traducir scroll vertical de rueda del mouse a desplazamiento horizontal cuando desborda
  useEffect(() => {
    const el = trackRef.current
    if (!el) return

    const handleWheel = (e: WheelEvent) => {
      if (el.scrollWidth <= el.clientWidth + 2) return
      if (Math.abs(e.deltaY) > Math.abs(e.deltaX) && e.deltaY !== 0) {
        e.preventDefault()
        el.scrollLeft += e.deltaY
      }
    }

    el.addEventListener('wheel', handleWheel, { passive: false })
    return () => el.removeEventListener('wheel', handleWheel)
  }, [courts.length])

  // Drag-to-scroll con mouse sobre la pista de canchas (limpia listeners en ventana)
  useEffect(() => {
    if (!isGrabbing) return

    const handleMouseMove = (e: MouseEvent) => {
      const state = dragStateRef.current
      const el = trackRef.current
      if (!state.isDown || !el) return

      const deltaX = e.clientX - state.startX
      if (Math.abs(deltaX) > DRAG_ACTIVATION_PX) {
        state.hasDragged = true
      }

      if (state.hasDragged) {
        el.scrollLeft = state.startScrollLeft - deltaX
      }
    }

    const handleMouseUp = () => {
      dragStateRef.current.isDown = false
      setIsGrabbing(false)
      // Permitir que el evento click inmediato lea hasDragged y luego resetear automáticamente
      window.setTimeout(() => {
        dragStateRef.current.hasDragged = false
      }, 0)
    }

    window.addEventListener('mousemove', handleMouseMove)
    window.addEventListener('mouseup', handleMouseUp)

    return () => {
      window.removeEventListener('mousemove', handleMouseMove)
      window.removeEventListener('mouseup', handleMouseUp)
    }
  }, [isGrabbing])

  // Auto-enfocar horizontalmente la cancha activa sin producir scroll vertical en la página
  useEffect(() => {
    if (!activeCourtId) return
    const rafId = window.requestAnimationFrame(() => {
      const track = trackRef.current
      const activeButton = buttonRefs.current.get(activeCourtId)
      if (!track || !activeButton) return

      if (track.scrollWidth <= track.clientWidth + 2) return

      const trackRect = track.getBoundingClientRect()
      const buttonRect = activeButton.getBoundingClientRect()
      const deltaToCenter =
        buttonRect.left - trackRect.left - trackRect.width / 2 + buttonRect.width / 2
      const maxScroll = Math.max(0, track.scrollWidth - track.clientWidth)
      const clampedLeft = Math.max(0, Math.min(maxScroll, track.scrollLeft + deltaToCenter))

      if (Math.abs(track.scrollLeft - clampedLeft) > 2) {
        track.scrollTo({ left: clampedLeft, behavior: 'smooth' })
      }
    })

    return () => window.cancelAnimationFrame(rafId)
  }, [activeCourtId, courts.length, scrollBounds.hasOverflow])

  const handleMouseDown = (e: React.MouseEvent<HTMLDivElement>) => {
    if (e.button !== 0 || !scrollBounds.hasOverflow || !trackRef.current) return
    dragStateRef.current = {
      isDown: true,
      startX: e.clientX,
      startScrollLeft: trackRef.current.scrollLeft,
      hasDragged: false,
    }
    setIsGrabbing(true)
  }

  const handleScrollByStep = (direction: 'left' | 'right') => {
    const el = trackRef.current
    if (!el) return
    const step = Math.max(240, Math.round(el.clientWidth * 0.65))
    el.scrollBy({
      left: direction === 'left' ? -step : step,
      behavior: 'smooth',
    })
  }

  const handleCourtButtonClick = (
    e: React.MouseEvent<HTMLButtonElement>,
    courtId: string
  ) => {
    if (dragStateRef.current.hasDragged) {
      e.preventDefault()
      e.stopPropagation()
      dragStateRef.current.hasDragged = false
      return
    }
    onSelectCourt(courtId)
  }

  const activeIndex = courts.findIndex((c) => c.courtId === activeCourtId)
  const displayIndex = activeIndex >= 0 ? activeIndex + 1 : courts.length > 0 ? 1 : 0

  return (
    <div className="space-y-3 py-3 bg-[#22242B] px-3 sm:px-4 rounded-xl border border-[#31343E] shadow-sm">
      {/* Sub-fila superior: Contador posicional real + KPIs semanales */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2.5">
        <div className="flex items-center gap-2 text-sm text-[#9497A1]">
          <Layers className="h-4 w-4 text-[#D46211] shrink-0" strokeWidth={1.75} />
          <span className="font-semibold text-[#F2F3F5]">
            {courts.length > 0
              ? `Cancha ${displayIndex} de ${courts.length}`
              : 'Sin canchas activas'}
          </span>
        </div>

        <div className="flex flex-wrap items-center gap-2 sm:gap-3">
          <div className="flex items-center gap-2 bg-[#17181C] px-3.5 py-1.5 rounded-lg border border-[#31343E]/60 text-sm">
            <BarChart3 className="h-4 w-4 text-[#D46211] shrink-0" strokeWidth={1.75} />
            <span className="text-[#9497A1] uppercase font-semibold text-sm">
              Ocupación Semanal:
            </span>
            <span className="font-headline font-bold text-[#D46211]">
              {weeklyOccupancy}%
            </span>
          </div>

          <div className="flex items-center gap-2 bg-[#17181C] px-3.5 py-1.5 rounded-lg border border-[#31343E]/60 text-sm">
            <DollarSign className="h-4 w-4 text-[#327357] shrink-0" strokeWidth={1.75} />
            <span className="text-[#9497A1] uppercase font-semibold text-sm">
              Recaudación Semanal:
            </span>
            <span className="font-headline font-bold text-[#327357]">
              ${weeklyProjectedIncome.toLocaleString('es-AR')}
            </span>
          </div>
        </div>
      </div>

      {/* Sub-fila inferior: Carrusel horizontal de ancho completo */}
      <div className="flex items-center gap-1.5 sm:gap-2 min-w-0">
        {scrollBounds.hasOverflow && (
          <button
            type="button"
            onClick={() => handleScrollByStep('left')}
            disabled={!scrollBounds.canScrollLeft}
            aria-label="Desplazar canchas hacia la izquierda"
            className={cn(
              'min-h-[44px] min-w-[44px] shrink-0 inline-flex items-center justify-center rounded-lg border transition-colors',
              scrollBounds.canScrollLeft
                ? 'bg-[#17181C] border-[#31343E] text-[#F2F3F5] hover:bg-[#292A2E] cursor-pointer'
                : 'bg-[#17181C]/40 border-[#31343E]/40 text-[#9497A1]/40 cursor-not-allowed'
            )}
          >
            <ChevronLeft className="h-5 w-5" strokeWidth={2} />
          </button>
        )}

        <div className="relative flex-1 min-w-0">
          {scrollBounds.canScrollLeft && (
            <div
              aria-hidden="true"
              className="pointer-events-none absolute inset-y-0 left-0 w-4 sm:w-8 z-10 bg-gradient-to-r from-[#22242B] via-[#22242B]/70 to-transparent rounded-l-lg"
            />
          )}

          <div
            ref={trackRef}
            id="court-selector-bar"
            role="tablist"
            aria-label="Selector de canchas del complejo"
            onScroll={updateScrollBounds}
            onMouseDown={handleMouseDown}
            className={cn(
              'flex items-center gap-2 overflow-x-auto no-scrollbar touch-pan-x select-none py-0.5',
              scrollBounds.hasOverflow && (isGrabbing ? 'cursor-grabbing' : 'cursor-grab')
            )}
          >
            {courts.map((court) => {
              const isActive = court.courtId === activeCourtId
              return (
                <button
                  key={court.courtId}
                  ref={(node) => {
                    if (node) {
                      buttonRefs.current.set(court.courtId, node)
                    } else {
                      buttonRefs.current.delete(court.courtId)
                    }
                  }}
                  type="button"
                  role="tab"
                  aria-selected={isActive}
                  onClick={(e) => handleCourtButtonClick(e, court.courtId)}
                  className={cn(
                    'min-h-[44px] flex items-center gap-2 px-3 sm:px-3.5 py-2 rounded-lg text-sm font-semibold transition-colors shrink-0 whitespace-nowrap',
                    isActive
                      ? 'bg-[#D46211] text-white shadow-sm font-bold'
                      : 'bg-[#17181C] text-[#9497A1] hover:text-[#F2F3F5] hover:bg-[#292A2E] border border-[#31343E]/60',
                    !isGrabbing && 'cursor-pointer'
                  )}
                >
                  <Layers className="h-4 w-4 shrink-0" strokeWidth={1.75} />
                  <span>{court.courtName}</span>
                  {isActive && (
                    <span className="text-sm bg-black/20 text-white px-1.5 py-0.5 rounded uppercase font-black tracking-wider">
                      ACTIVA
                    </span>
                  )}
                </button>
              )
            })}
          </div>

          {scrollBounds.canScrollRight && (
            <div
              aria-hidden="true"
              className="pointer-events-none absolute inset-y-0 right-0 w-4 sm:w-8 z-10 bg-gradient-to-l from-[#22242B] via-[#22242B]/70 to-transparent rounded-r-lg"
            />
          )}
        </div>

        {scrollBounds.hasOverflow && (
          <button
            type="button"
            onClick={() => handleScrollByStep('right')}
            disabled={!scrollBounds.canScrollRight}
            aria-label="Desplazar canchas hacia la derecha"
            className={cn(
              'min-h-[44px] min-w-[44px] shrink-0 inline-flex items-center justify-center rounded-lg border transition-colors',
              scrollBounds.canScrollRight
                ? 'bg-[#17181C] border-[#31343E] text-[#F2F3F5] hover:bg-[#292A2E] cursor-pointer'
                : 'bg-[#17181C]/40 border-[#31343E]/40 text-[#9497A1]/40 cursor-not-allowed'
            )}
          >
            <ChevronRight className="h-5 w-5" strokeWidth={2} />
          </button>
        )}
      </div>
    </div>
  )
}
