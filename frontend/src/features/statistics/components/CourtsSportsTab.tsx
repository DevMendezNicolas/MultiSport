import React from 'react'
import { Building2, Dumbbell, Info, Scale } from 'lucide-react'
import {
  Bar,
  BarChart,
  CartesianGrid,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts'
import type { StatisticsCourtsSportsResponse } from '../types'
import {
  formatCompactArs,
  formatCurrencyArs,
  formatHours,
  formatPercent,
} from '../utils/statisticsFormatters'
import { DemandHeatmap } from './DemandHeatmap'
import { StatisticsEmptyState } from './StatisticsVisualPrimitives'

interface CourtsSportsTabProps {
  data: StatisticsCourtsSportsResponse
}

function toNumericValue(value: unknown): number {
  if (typeof value === 'number' && !Number.isNaN(value)) return value
  const parsed = Number(value)
  return Number.isNaN(parsed) ? 0 : parsed
}

export const CourtsSportsTab: React.FC<CourtsSportsTabProps> = ({ data }) => {
  const recon = data.courtReconciliation

  const courtChartData = data.courts.map((c) => ({
    name: c.courtName,
    validCollected: c.validNetCollectedAmount,
  }))

  const sportChartData = data.sports.map((s) => ({
    name: s.sportName,
    validCollected: s.validNetCollectedAmount,
  }))

  return (
    <div className="space-y-6">
      {/* Aviso obligatorio sobre aproximación del % de ocupación */}
      <div className="bg-[#22242B] border border-[#258653]/40 rounded-xl p-4 flex items-start gap-3">
        <Info className="h-5 w-5 text-[#4ADE80] shrink-0 mt-0.5" strokeWidth={1.75} />
        <p className="text-sm text-[#C5C8D1] leading-relaxed">
          <strong className="text-[#F2F3F5]">Nota sobre ocupación:</strong>{' '}
          {data.occupancyApproximationDisclosure}
        </p>
      </div>

      {/* Rendimiento por cancha */}
      <section className="bg-[#22242B] border border-[#31343E] rounded-xl p-4 sm:p-5 space-y-5">
        <div className="flex items-start gap-2.5">
          <div className="h-9 w-9 rounded-lg bg-[#258653]/15 border border-[#258653]/40 text-[#4ADE80] flex items-center justify-center shrink-0">
            <Building2 className="h-4 w-4" strokeWidth={1.75} />
          </div>
          <div>
            <h3 className="text-base font-headline font-bold text-[#F2F3F5]">
              Rendimiento por Cancha
            </h3>
            <p className="text-sm text-[#9497A1]">
              Actividad vigente y montos asignados directamente a cada cancha. Los eventos que
              utilizan varias canchas se cuentan en ocupación y se concilian aparte abajo para no
              duplicar importes.
            </p>
          </div>
        </div>

        {data.courts.length === 0 ? (
          <StatisticsEmptyState
            title="Sin canchas para los filtros seleccionados"
            description="No se encontraron canchas asociadas al complejo o al filtro actual."
          />
        ) : (
          <>
            <div className="h-64 sm:h-72 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <BarChart
                  data={courtChartData}
                  layout="vertical"
                  margin={{ top: 4, right: 16, left: 8, bottom: 4 }}
                >
                  <CartesianGrid strokeDasharray="3 3" stroke="#31343E" horizontal={false} />
                  <XAxis
                    type="number"
                    stroke="#9497A1"
                    tick={{ fill: '#9497A1', fontSize: 13 }}
                    tickFormatter={(v: unknown) => formatCompactArs(toNumericValue(v))}
                  />
                  <YAxis
                    type="category"
                    dataKey="name"
                    width={130}
                    stroke="#9497A1"
                    tick={{ fill: '#F2F3F5', fontSize: 13 }}
                  />
                  <Tooltip
                    contentStyle={{
                      backgroundColor: '#17181C',
                      borderColor: '#31343E',
                      borderRadius: '0.75rem',
                      color: '#F2F3F5',
                      fontSize: '14px',
                    }}
                    formatter={(value: unknown) => [
                      formatCurrencyArs(toNumericValue(value)),
                      'Cobrado por actividades vigentes',
                    ]}
                  />
                  <Bar
                    dataKey="validCollected"
                    name="Cobrado por actividades vigentes"
                    fill="#258653"
                    radius={[0, 6, 6, 0]}
                    maxBarSize={32}
                  />
                </BarChart>
              </ResponsiveContainer>
            </div>

            <div className="overflow-x-auto">
              <table className="w-full min-w-[820px] text-sm text-left border-collapse">
                <thead>
                  <tr className="border-b border-[#31343E] text-[#9497A1]">
                    <th className="py-2.5 pr-3 font-semibold">Cancha</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Turnos</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Partidos</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Eventos</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Horas ocup.</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Ocup. aprox.</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Valor vigente</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Cobrado vigente</th>
                    <th className="py-2.5 pl-2 font-semibold text-right">Pendiente</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#31343E]/70">
                  {data.courts.map((court) => (
                    <tr key={court.courtId} className="text-[#F2F3F5] align-top">
                      <td className="py-3 pr-3">
                        <div className="font-semibold text-[#F2F3F5]">{court.courtName}</div>
                        <div className="text-sm text-[#9497A1]">{court.surfaceType}</div>
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {court.bookingsCount}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {court.tournamentMatchesCount}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {court.eventsCount}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums font-semibold">
                        {formatHours(court.occupiedHours)}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {court.approximateOccupancyPercent !== null
                          ? `~${formatPercent(court.approximateOccupancyPercent)}`
                          : 'N/D'}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {formatCurrencyArs(court.validValueAmount)}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums">
                        <div className="font-bold text-[#4ADE80]">
                          {formatCurrencyArs(court.validNetCollectedAmount)}
                        </div>
                        {court.validOverpaymentAmount > 0 && (
                          <div className="text-sm text-[#9497A1]">
                            A favor +{formatCurrencyArs(court.validOverpaymentAmount)}
                          </div>
                        )}
                        {court.validServiceRefundAmount > 0 && (
                          <div className="text-sm text-[#9497A1]">
                            Reemb. {formatCurrencyArs(court.validServiceRefundAmount)}
                          </div>
                        )}
                        {court.cancelledNetRetainedAmount > 0 && (
                          <div className="text-sm text-[#F59E0B]">
                            Cancel. +{formatCurrencyArs(court.cancelledNetRetainedAmount)}
                          </div>
                        )}
                      </td>
                      <td className="py-3 pl-2 text-right tabular-nums text-[#C5C8D1]">
                        {formatCurrencyArs(court.validOutstandingDebtAmount)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            {/* Bloque rediseñado: Conciliación financiera del complejo por origen real */}
            <div className="rounded-xl bg-[#17181C] border border-[#31343E] p-4 space-y-4">
              <div className="flex items-center gap-2 text-base font-headline font-bold text-[#F2F3F5]">
                <Scale className="h-4 w-4 text-[#4ADE80]" strokeWidth={2} />
                <span>Conciliación financiera del complejo</span>
              </div>

              <div className="overflow-x-auto">
                <table className="w-full min-w-[760px] text-sm text-left border-collapse">
                  <thead>
                    <tr className="border-b border-[#31343E] text-[#9497A1]">
                      <th className="py-2.5 pr-3 font-semibold">Origen</th>
                      <th className="py-2.5 px-2 font-semibold text-right">Valor vigente</th>
                      <th className="py-2.5 px-2 font-semibold text-right">Cobrado vigente</th>
                      <th className="py-2.5 px-2 font-semibold text-right">Pendiente</th>
                      <th className="py-2.5 px-2 font-semibold text-right">Retenido cancel.</th>
                      <th className="py-2.5 pl-2 font-semibold text-right">Total cobrado</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-[#31343E]/70">
                    {recon.sources.map((src) => (
                      <tr key={src.sourceKey} className="text-[#F2F3F5] align-top">
                        <td className="py-2.5 pr-3">
                          <div className="font-semibold text-[#F2F3F5]">{src.label}</div>
                          {src.detailNote && (
                            <div className="text-sm text-[#9497A1]">{src.detailNote}</div>
                          )}
                        </td>
                        <td className="py-2.5 px-2 text-right tabular-nums text-[#C5C8D1]">
                          {formatCurrencyArs(src.validValueAmount)}
                        </td>
                        <td className="py-2.5 px-2 text-right tabular-nums">
                          <div className="font-semibold text-[#F2F3F5]">
                            {formatCurrencyArs(src.validNetCollectedAmount)}
                          </div>
                          {src.validOverpaymentAmount > 0 && (
                            <div className="text-sm text-[#4ADE80]">
                              A favor +{formatCurrencyArs(src.validOverpaymentAmount)}
                            </div>
                          )}
                          {src.validServiceRefundAmount > 0 && (
                            <div className="text-sm text-[#9497A1]">
                              Reemb. {formatCurrencyArs(src.validServiceRefundAmount)}
                            </div>
                          )}
                        </td>
                        <td className="py-2.5 px-2 text-right tabular-nums text-[#C5C8D1]">
                          {formatCurrencyArs(src.validOutstandingDebtAmount)}
                        </td>
                        <td className="py-2.5 px-2 text-right tabular-nums text-[#F59E0B]">
                          {formatCurrencyArs(src.cancelledNetRetainedAmount)}
                        </td>
                        <td className="py-2.5 pl-2 text-right tabular-nums font-bold text-[#4ADE80]">
                          {formatCurrencyArs(src.totalNetCollectedAmount)}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                  <tfoot>
                    <tr className="border-t-2 border-[#258653]/60 bg-[#258653]/10 text-white">
                      <td className="py-3 pr-3 font-headline font-bold">Total del complejo</td>
                      <td className="py-3 px-2 text-right tabular-nums font-bold">
                        {formatCurrencyArs(recon.totalComplexValidValueAmount)}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums font-bold">
                        {formatCurrencyArs(recon.totalComplexValidNetCollectedAmount)}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums font-bold">
                        {formatCurrencyArs(recon.totalComplexValidOutstandingDebtAmount)}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums font-bold text-[#F59E0B]">
                        {formatCurrencyArs(recon.totalComplexCancelledNetRetainedAmount)}
                      </td>
                      <td className="py-3 pl-2 text-right tabular-nums font-black text-[#4ADE80]">
                        {formatCurrencyArs(recon.totalComplexTotalNetCollectedAmount)}
                      </td>
                    </tr>
                  </tfoot>
                </table>
              </div>

              <p className="text-sm text-[#9497A1] leading-relaxed">{recon.explanation}</p>
            </div>
          </>
        )}
      </section>

      {/* Rendimiento por deporte */}
      <section className="bg-[#22242B] border border-[#31343E] rounded-xl p-4 sm:p-5 space-y-5">
        <div className="flex items-start gap-2.5">
          <div className="h-9 w-9 rounded-lg bg-[#258653]/15 border border-[#258653]/40 text-[#4ADE80] flex items-center justify-center shrink-0">
            <Dumbbell className="h-4 w-4" strokeWidth={1.75} />
          </div>
          <div>
            <h3 className="text-base font-headline font-bold text-[#F2F3F5]">
              Rendimiento por Deporte
            </h3>
            <p className="text-sm text-[#9497A1]">
              Los eventos privados se muestran en una fila propia porque no corresponden a un único
              deporte.
            </p>
          </div>
        </div>

        {data.sports.length === 0 ? (
          <div className="rounded-lg bg-[#17181C] border border-[#31343E] p-6 text-center text-sm text-[#9497A1]">
            Sin actividad deportiva ni eventos en el rango seleccionado.
          </div>
        ) : (
          <div className="grid grid-cols-1 xl:grid-cols-12 gap-6 items-start">
            <div className="xl:col-span-5 h-64 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <BarChart
                  data={sportChartData}
                  layout="vertical"
                  margin={{ top: 4, right: 16, left: 8, bottom: 4 }}
                >
                  <CartesianGrid strokeDasharray="3 3" stroke="#31343E" horizontal={false} />
                  <XAxis
                    type="number"
                    stroke="#9497A1"
                    tick={{ fill: '#9497A1', fontSize: 13 }}
                    tickFormatter={(v: unknown) => formatCompactArs(toNumericValue(v))}
                  />
                  <YAxis
                    type="category"
                    dataKey="name"
                    width={110}
                    stroke="#9497A1"
                    tick={{ fill: '#F2F3F5', fontSize: 13 }}
                  />
                  <Tooltip
                    contentStyle={{
                      backgroundColor: '#17181C',
                      borderColor: '#31343E',
                      borderRadius: '0.75rem',
                      color: '#F2F3F5',
                      fontSize: '14px',
                    }}
                    formatter={(value: unknown) => [
                      formatCurrencyArs(toNumericValue(value)),
                      'Cobrado por actividades vigentes',
                    ]}
                  />
                  <Bar
                    dataKey="validCollected"
                    name="Cobrado por actividades vigentes"
                    fill="#258653"
                    radius={[0, 6, 6, 0]}
                    maxBarSize={28}
                  />
                </BarChart>
              </ResponsiveContainer>
            </div>

            <div className="xl:col-span-7 overflow-x-auto">
              <table className="w-full min-w-[700px] text-sm text-left border-collapse">
                <thead>
                  <tr className="border-b border-[#31343E] text-[#9497A1]">
                    <th className="py-2.5 pr-3 font-semibold">Deporte / Rubro</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Turnos</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Torneos</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Eventos</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Horas</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Valor vigente</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Cobrado vigente</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Pendiente</th>
                    <th className="py-2.5 pl-2 font-semibold text-right">Particip.</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#31343E]/70">
                  {data.sports.map((sport) => (
                    <tr
                      key={sport.sportId ?? 'events-bucket'}
                      className="text-[#F2F3F5] align-top"
                    >
                      <td className="py-2.5 pr-3 font-semibold">{sport.sportName}</td>
                      <td className="py-2.5 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {sport.bookingsCount}
                      </td>
                      <td className="py-2.5 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {sport.tournamentsCount}
                      </td>
                      <td className="py-2.5 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {sport.eventsCount}
                      </td>
                      <td className="py-2.5 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {formatHours(sport.occupiedHours)}
                      </td>
                      <td className="py-2.5 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {formatCurrencyArs(sport.validValueAmount)}
                      </td>
                      <td className="py-2.5 px-2 text-right tabular-nums">
                        <div className="font-bold text-[#4ADE80]">
                          {formatCurrencyArs(sport.validNetCollectedAmount)}
                        </div>
                        {sport.cancelledNetRetainedAmount > 0 && (
                          <div className="text-sm text-[#F59E0B]">
                            Cancel. +{formatCurrencyArs(sport.cancelledNetRetainedAmount)}
                          </div>
                        )}
                      </td>
                      <td className="py-2.5 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {formatCurrencyArs(sport.validOutstandingDebtAmount)}
                      </td>
                      <td className="py-2.5 pl-2 text-right tabular-nums text-[#C5C8D1]">
                        {formatPercent(sport.sharePercent)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        )}
      </section>

      {/* Mapa de Calor nativo CSS Grid */}
      <DemandHeatmap cells={data.demandHeatmap} />
    </div>
  )
}
