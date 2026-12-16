import React, { useMemo, useState } from 'react'
import { Flame } from 'lucide-react'
import { cn } from '@/lib/utils'
import type { StatisticsHeatmapCell } from '../types'
import { formatHours } from '../utils/statisticsFormatters'

interface DemandHeatmapProps {
  cells: StatisticsHeatmapCell[]
}

// Orden operativo Lunes..Domingo mapeado a PostgreSQL EXTRACT(DOW) (0=Dom..6=Sab)
const ORDERED_DAYS: Array<{ dow: number; short: string; full: string }> = [
  { dow: 1, short: 'Lun', full: 'Lunes' },
  { dow: 2, short: 'Mar', full: 'Martes' },
  { dow: 3, short: 'Mié', full: 'Miércoles' },
  { dow: 4, short: 'Jue', full: 'Jueves' },
  { dow: 5, short: 'Vie', full: 'Viernes' },
  { dow: 6, short: 'Sáb', full: 'Sábado' },
  { dow: 0, short: 'Dom', full: 'Domingo' },
]

function formatHourLabel(hour: number): string {
  return `${String(hour).padStart(2, '0')}:00`
}

function getIntensityClass(ratio: number): string {
  if (ratio <= 0) return 'bg-[#17181C] border-[#2A2D36] text-[#6E7280]'
  if (ratio <= 0.25) return 'bg-[#164734]/45 border-[#164734] text-[#D1FAE5]'
  if (ratio <= 0.5) return 'bg-[#164734] border-[#1E6E44] text-white'
  if (ratio <= 0.75) return 'bg-[#1E6E44] border-[#258653] text-white'
  return 'bg-[#258653] border-[#34D399] text-white font-bold'
}

export const DemandHeatmap: React.FC<DemandHeatmapProps> = ({ cells }) => {
  const [selectedCell, setSelectedCell] = useState<{
    dayLabel: string
    hour: number
    activitiesCount: number
    occupiedMinutes: number
  } | null>(null)

  const { cellMap, hours, maxMinutes } = useMemo(() => {
    const map = new Map<string, StatisticsHeatmapCell>()
    let minHour = 8
    let maxHour = 23
    let peak = 0

    for (const cell of cells) {
      map.set(`${cell.dayOfWeek}-${cell.hour}`, cell)
      if (cell.occupiedMinutes > peak) {
        peak = cell.occupiedMinutes
      }
      if (cell.hour < minHour) minHour = cell.hour
      if (cell.hour > maxHour) maxHour = cell.hour
    }

    const hourList: number[] = []
    for (let h = minHour; h <= maxHour; h += 1) {
      hourList.push(h)
    }

    return { cellMap: map, hours: hourList, maxMinutes: peak }
  }, [cells])

  const gridTemplateColumns = `56px repeat(${hours.length}, minmax(48px, 1fr))`
  const gridMinWidthPx = Math.max(720, 56 + hours.length * 52)

  return (
    <section className="bg-[#22242B] border border-[#31343E] rounded-xl p-4 sm:p-5 space-y-4">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
        <div className="flex items-start gap-2.5">
          <div className="h-9 w-9 rounded-lg bg-[#258653]/15 border border-[#258653]/40 text-[#4ADE80] flex items-center justify-center shrink-0">
            <Flame className="h-4 w-4" strokeWidth={1.75} />
          </div>
          <div>
            <h3 className="text-base font-headline font-bold text-[#F2F3F5]">
              Mapa de Demanda por Día y Hora
            </h3>
            <p className="text-sm text-[#9497A1]">
              Concentración horaria de turnos regulares, partidos de torneo y eventos en hora local de Argentina.
            </p>
          </div>
        </div>

        {/* Leyenda de intensidad */}
        <div className="flex items-center gap-2 text-sm text-[#9497A1] shrink-0">
          <span>Menor</span>
          <span className="h-4 w-4 rounded bg-[#17181C] border border-[#2A2D36]" />
          <span className="h-4 w-4 rounded bg-[#164734]/45 border border-[#164734]" />
          <span className="h-4 w-4 rounded bg-[#164734] border border-[#1E6E44]" />
          <span className="h-4 w-4 rounded bg-[#1E6E44] border border-[#258653]" />
          <span className="h-4 w-4 rounded bg-[#258653] border border-[#34D399]" />
          <span>Mayor</span>
        </div>
      </div>

      {cells.length === 0 ? (
        <div className="rounded-lg bg-[#17181C] border border-[#31343E] p-6 text-center text-sm text-[#9497A1]">
          Sin actividad ocupada registrada en el rango seleccionado para generar el mapa de calor.
        </div>
      ) : (
        <>
          <div className="overflow-x-auto pb-2">
            <div className="space-y-1.5" style={{ minWidth: `${gridMinWidthPx}px` }}>
              {/* Cabecera de horas */}
              <div
                className="grid gap-1 items-center"
                style={{ gridTemplateColumns }}
              >
                <div className="text-sm font-semibold text-[#9497A1]">Día</div>
                {hours.map((hour) => (
                  <div
                    key={hour}
                    className="text-center text-sm font-semibold text-[#9497A1] tabular-nums whitespace-nowrap"
                  >
                    {formatHourLabel(hour)}
                  </div>
                ))}
              </div>

              {/* Filas de días */}
              {ORDERED_DAYS.map((day) => (
                <div
                  key={day.dow}
                  className="grid gap-1 items-center"
                  style={{ gridTemplateColumns }}
                >
                  <div className="text-sm font-bold text-[#C5C8D1]">{day.short}</div>
                  {hours.map((hour) => {
                    const cell = cellMap.get(`${day.dow}-${hour}`)
                    const count = cell?.activitiesCount ?? 0
                    const minutes = cell?.occupiedMinutes ?? 0
                    const ratio = maxMinutes > 0 ? minutes / maxMinutes : 0
                    const hourLabel = formatHourLabel(hour)

                    return (
                      <button
                        key={hour}
                        type="button"
                        onClick={() =>
                          setSelectedCell({
                            dayLabel: day.full,
                            hour,
                            activitiesCount: count,
                            occupiedMinutes: minutes,
                          })
                        }
                        onMouseEnter={() =>
                          setSelectedCell({
                            dayLabel: day.full,
                            hour,
                            activitiesCount: count,
                            occupiedMinutes: minutes,
                          })
                        }
                        title={`${day.full} ${hourLabel} — ${count} actividad(es), ${formatHours(minutes / 60)}`}
                        className={cn(
                          'h-9 rounded-md border text-sm tabular-nums flex items-center justify-center transition-all cursor-pointer focus:outline-none focus:ring-2 focus:ring-[#258653]',
                          getIntensityClass(ratio)
                        )}
                        aria-label={`${day.full} ${hourLabel}: ${count} actividades`}
                      >
                        {count > 0 ? count : ''}
                      </button>
                    )
                  })}
                </div>
              ))}
            </div>
          </div>

          <div className="rounded-lg bg-[#17181C] border border-[#31343E] px-4 py-2.5 text-sm text-[#C5C8D1] flex flex-wrap items-center justify-between gap-2">
            {selectedCell ? (
              <>
                <span className="font-semibold text-[#F2F3F5]">
                  {selectedCell.dayLabel} {formatHourLabel(selectedCell.hour)} –{' '}
                  {formatHourLabel((selectedCell.hour + 1) % 24)}
                </span>
                <span>
                  {selectedCell.activitiesCount}{' '}
                  {selectedCell.activitiesCount === 1 ? 'actividad' : 'actividades'} ·{' '}
                  {formatHours(selectedCell.occupiedMinutes / 60)} ocupadas
                </span>
              </>
            ) : (
              <span className="text-[#9497A1]">
                Selecciona o pasa el cursor sobre una celda para inspeccionar el detalle horario.
              </span>
            )}
          </div>
        </>
      )}
    </section>
  )
}
