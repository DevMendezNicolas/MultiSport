import React, { useState } from 'react'
import {
  Activity,
  CircleDollarSign,
  CreditCard,
  Info,
  ReceiptText,
  RotateCcw,
  Wallet,
} from 'lucide-react'
import {
  Area,
  AreaChart,
  CartesianGrid,
  Cell,
  Legend,
  Pie,
  PieChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts'
import { cn } from '@/lib/utils'
import type { StatisticsOverviewResponse } from '../types'
import {
  formatCompactArs,
  formatCurrencyArs,
  formatIsoDateShort,
  formatPercent,
} from '../utils/statisticsFormatters'
import { KpiCard, StatisticsEmptyState } from './StatisticsVisualPrimitives'

interface OverviewTabProps {
  data: StatisticsOverviewResponse
}

type SeriesMode = 'collected' | 'value'

const ACTIVITY_COLORS: Record<string, string> = {
  bookings: '#258653',
  events: '#D46211',
  tournaments: '#3B82F6',
}

function toNumericValue(value: unknown): number {
  if (typeof value === 'number' && !Number.isNaN(value)) return value
  const parsed = Number(value)
  return Number.isNaN(parsed) ? 0 : parsed
}

export const OverviewTab: React.FC<OverviewTabProps> = ({ data }) => {
  const [seriesMode, setSeriesMode] = useState<SeriesMode>('collected')
  const { kpis } = data
  const prevRangeLabel = `vs ${formatIsoDateShort(data.previousFromDate)} – ${formatIsoDateShort(data.previousToDate)}`

  const hasFinancialExceptions =
    kpis.validServiceRefundAmount > 0 ||
    kpis.validOverpaymentAmount > 0 ||
    kpis.validExcessRefundAmount > 0

  const hasAnyData =
    kpis.activeActivitiesCount > 0 ||
    kpis.cancelledActivitiesCount > 0 ||
    kpis.validValueAmount > 0 ||
    kpis.totalGrossCollectedAmount > 0 ||
    kpis.totalRefundsAmount > 0

  const pieData = data.activityBreakdown
    .filter((item) => item.validNetCollectedAmount > 0)
    .map((item) => ({
      name: item.label,
      value: item.validNetCollectedAmount,
      color: ACTIVITY_COLORS[item.activityType] ?? '#258653',
    }))

  const validCollectedSubtitleParts: string[] = [
    `Cobros recibidos ${formatCurrencyArs(kpis.validGrossCollectedAmount)}`,
  ]
  if (kpis.validRefundsAmount > 0) {
    validCollectedSubtitleParts.push(`Reembolsos ${formatCurrencyArs(kpis.validRefundsAmount)}`)
  }
  if (kpis.validOverpaymentAmount > 0 || kpis.validExcessRefundAmount > 0) {
    validCollectedSubtitleParts.push(`Aplicado ${formatCurrencyArs(kpis.validNetAppliedAmount)}`)
    if (kpis.validOverpaymentAmount > 0) {
      validCollectedSubtitleParts.push(
        `Saldo a favor +${formatCurrencyArs(kpis.validOverpaymentAmount)}`
      )
    }
    if (kpis.validExcessRefundAmount > 0) {
      validCollectedSubtitleParts.push(
        `Reemb. excedente -${formatCurrencyArs(kpis.validExcessRefundAmount)}`
      )
    }
  }

  return (
    <div className="space-y-6">
      {/* Aviso transparente si existen reglas recurrentes legacy infinitas */}
      {data.hasLegacyInfiniteRecurringRules && (
        <div className="bg-[#22242B] border border-[#31343E] rounded-xl p-4 flex items-start gap-3">
          <Info className="h-5 w-5 text-[#9497A1] shrink-0 mt-0.5" strokeWidth={1.75} />
          <p className="text-sm text-[#C5C8D1] leading-relaxed">
            Este complejo posee turnos fijos históricos sin fecha de fin (formato anterior). Las
            métricas contemplan exclusivamente los turnos y pagos efectivamente materializados en el
            período.
          </p>
        </div>
      )}

      {/* Bloque 1: Actividades vigentes (Valor = Cobrado aplicado + Reembolsos servicio + Saldo pendiente) */}
      <div className="space-y-3">
        <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
          <KpiCard
            label="Valor de actividades vigentes"
            value={formatCurrencyArs(kpis.validValueAmount)}
            deltaPercent={kpis.validValueDeltaPercent}
            deltaComparisonLabel={prevRangeLabel}
            subtitle={
              kpis.validDiscountsAmount > 0
                ? `Valor original ${formatCurrencyArs(kpis.validGrossValueAmount)} · Descuentos ${formatCurrencyArs(kpis.validDiscountsAmount)}`
                : 'Turnos, eventos y torneos vigentes del período.'
            }
            icon={ReceiptText}
            accent="neutral"
          />

          <KpiCard
            label="Cobrado por actividades vigentes"
            value={formatCurrencyArs(kpis.validNetCollectedAmount)}
            deltaPercent={kpis.validNetCollectedDeltaPercent}
            deltaComparisonLabel={prevRangeLabel}
            subtitle={validCollectedSubtitleParts.join(' · ')}
            icon={CircleDollarSign}
            accent="brand"
          />

          <KpiCard
            label="Saldo pendiente de cobro"
            value={formatCurrencyArs(kpis.validOutstandingDebtAmount)}
            subtitle="Monto aún no abonado correspondiente únicamente a actividades vigentes."
            icon={Wallet}
            accent={kpis.validOutstandingDebtAmount > 0 ? 'warning' : 'neutral'}
          />
        </div>

        {/* Franja condicional: solo aparece cuando existen reembolsos en vigentes, sobrepagos o reembolsos excedentes */}
        {hasFinancialExceptions && (
          <div className="bg-[#22242B] border border-[#31343E] rounded-xl p-4 flex items-start gap-3">
            <Info className="h-5 w-5 text-[#4ADE80] shrink-0 mt-0.5" strokeWidth={1.75} />
            <div className="text-sm text-[#C5C8D1] space-y-1 leading-relaxed">
              {kpis.validServiceRefundAmount > 0 && (
                <p>
                  Se emitieron{' '}
                  <strong className="text-[#F2F3F5]">
                    {formatCurrencyArs(kpis.validServiceRefundAmount)}
                  </strong>{' '}
                  en reembolsos sobre actividades vigentes. Estos reembolsos reducen el dinero neto
                  retenido y no se suman como deuda pendiente del cliente.
                </p>
              )}
              {kpis.validOverpaymentAmount > 0 && (
                <p>
                  Existen{' '}
                  <strong className="text-[#F2F3F5]">
                    {formatCurrencyArs(kpis.validOverpaymentAmount)}
                  </strong>{' '}
                  cobrados por encima del valor de las actividades (saldo a favor del cliente):{' '}
                  {formatCurrencyArs(kpis.validNetAppliedAmount)} aplicados a actividades +{' '}
                  {formatCurrencyArs(kpis.validOverpaymentAmount)} a favor ={' '}
                  {formatCurrencyArs(kpis.validNetCollectedAmount)} netos retenidos.
                </p>
              )}
              {kpis.validExcessRefundAmount > 0 && (
                <p>
                  Se registran{' '}
                  <strong className="text-red-300">
                    {formatCurrencyArs(kpis.validExcessRefundAmount)}
                  </strong>{' '}
                  en reembolsos superiores a lo cobrado en registros históricos.
                </p>
              )}
            </div>
          </div>
        )}
      </div>

      {/* Bloque 2: Cancelaciones (siempre visible incluso en $0), Total cobrado real y Conteo operativo */}
      <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
        <KpiCard
          label="Retenido por cancelaciones"
          value={formatCurrencyArs(kpis.cancelledNetRetainedAmount)}
          subtitle={`Cobrado ${formatCurrencyArs(kpis.cancelledGrossCollectedAmount)} · Reembolsado ${formatCurrencyArs(kpis.cancelledRefundsAmount)}`}
          icon={RotateCcw}
          accent={kpis.cancelledNetRetainedAmount > 0 ? 'warning' : 'neutral'}
        />

        <KpiCard
          label="Total cobrado"
          value={formatCurrencyArs(kpis.totalNetCollectedAmount)}
          deltaPercent={kpis.totalNetCollectedDeltaPercent}
          deltaComparisonLabel={prevRangeLabel}
          subtitle={`Vigentes ${formatCurrencyArs(kpis.validNetCollectedAmount)} + Retenido cancelaciones ${formatCurrencyArs(kpis.cancelledNetRetainedAmount)}`}
          icon={CircleDollarSign}
          accent="brand"
        />

        <KpiCard
          label="Actividades del período"
          value={String(kpis.activeActivitiesCount)}
          subtitle={`Vigentes · Canceladas: ${kpis.cancelledActivitiesCount} (${formatPercent(kpis.cancellationRatePercent)})${kpis.fullyBonifiedBookingsCount > 0 ? ` · Bonificados 100%: ${kpis.fullyBonifiedBookingsCount}` : ''}`}
          icon={Activity}
          accent="neutral"
        />
      </div>

      {!hasAnyData ? (
        <StatisticsEmptyState
          title="Sin movimientos en el período seleccionado"
          description="No se encontraron turnos, eventos ni torneos para los filtros actuales. Prueba ampliar el rango de fechas o restablecer los filtros."
        />
      ) : (
        <>
          {/* Gráfico de evolución temporal */}
          <section className="bg-[#22242B] border border-[#31343E] rounded-xl p-4 sm:p-5 space-y-4">
            <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3">
              <div>
                <h3 className="text-base font-headline font-bold text-[#F2F3F5]">
                  {seriesMode === 'collected'
                    ? 'Evolución de cobrado por actividades vigentes'
                    : 'Evolución del valor de actividades vigentes'}
                </h3>
                <p className="text-sm text-[#9497A1]">
                  Desglose por turnos regulares, eventos y torneos agrupado por{' '}
                  {data.granularity === 'day'
                    ? 'día'
                    : data.granularity === 'week'
                      ? 'semana'
                      : 'mes'}
                  {' · '}
                  {formatIsoDateShort(data.fromDate)} – {formatIsoDateShort(data.toDate)}
                </p>
              </div>

              <div className="inline-flex rounded-lg bg-[#17181C] border border-[#31343E] p-1 self-start lg:self-auto">
                <button
                  type="button"
                  onClick={() => setSeriesMode('collected')}
                  className={cn(
                    'min-h-[38px] px-3 py-1.5 rounded-md text-sm font-semibold transition-colors cursor-pointer',
                    seriesMode === 'collected'
                      ? 'bg-[#258653] text-white'
                      : 'text-[#9497A1] hover:text-white'
                  )}
                >
                  Cobrado vigentes
                </button>
                <button
                  type="button"
                  onClick={() => setSeriesMode('value')}
                  className={cn(
                    'min-h-[38px] px-3 py-1.5 rounded-md text-sm font-semibold transition-colors cursor-pointer',
                    seriesMode === 'value'
                      ? 'bg-[#258653] text-white'
                      : 'text-[#9497A1] hover:text-white'
                  )}
                >
                  Valor de actividades
                </button>
              </div>
            </div>

            <div className="h-72 sm:h-80 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <AreaChart
                  data={data.revenueSeries}
                  margin={{ top: 10, right: 12, left: 0, bottom: 0 }}
                >
                  <defs>
                    <linearGradient id="statsBookingsFill" x1="0" y1="0" x2="0" y2="1">
                      <stop offset="5%" stopColor="#258653" stopOpacity={0.45} />
                      <stop offset="95%" stopColor="#258653" stopOpacity={0.02} />
                    </linearGradient>
                    <linearGradient id="statsEventsFill" x1="0" y1="0" x2="0" y2="1">
                      <stop offset="5%" stopColor="#D46211" stopOpacity={0.35} />
                      <stop offset="95%" stopColor="#D46211" stopOpacity={0.02} />
                    </linearGradient>
                    <linearGradient id="statsTournamentsFill" x1="0" y1="0" x2="0" y2="1">
                      <stop offset="5%" stopColor="#3B82F6" stopOpacity={0.35} />
                      <stop offset="95%" stopColor="#3B82F6" stopOpacity={0.02} />
                    </linearGradient>
                  </defs>
                  <CartesianGrid strokeDasharray="3 3" stroke="#31343E" vertical={false} />
                  <XAxis
                    dataKey="label"
                    stroke="#9497A1"
                    tick={{ fill: '#9497A1', fontSize: 13 }}
                    tickLine={false}
                    axisLine={{ stroke: '#31343E' }}
                  />
                  <YAxis
                    stroke="#9497A1"
                    tick={{ fill: '#9497A1', fontSize: 13 }}
                    tickLine={false}
                    axisLine={false}
                    tickFormatter={(v: unknown) => formatCompactArs(toNumericValue(v))}
                    width={64}
                  />
                  <Tooltip
                    contentStyle={{
                      backgroundColor: '#17181C',
                      borderColor: '#31343E',
                      borderRadius: '0.75rem',
                      color: '#F2F3F5',
                      fontSize: '14px',
                    }}
                    formatter={(value: unknown, name: unknown) => [
                      formatCurrencyArs(toNumericValue(value)),
                      String(name ?? ''),
                    ]}
                  />
                  <Legend wrapperStyle={{ fontSize: '14px', paddingTop: '8px' }} />
                  <Area
                    type="monotone"
                    dataKey={seriesMode === 'collected' ? 'bookingsCollectedAmount' : 'bookingsValueAmount'}
                    name="Turnos regulares"
                    stackId="1"
                    stroke="#258653"
                    strokeWidth={2}
                    fill="url(#statsBookingsFill)"
                  />
                  <Area
                    type="monotone"
                    dataKey={seriesMode === 'collected' ? 'eventsCollectedAmount' : 'eventsValueAmount'}
                    name="Eventos"
                    stackId="1"
                    stroke="#D46211"
                    strokeWidth={2}
                    fill="url(#statsEventsFill)"
                  />
                  <Area
                    type="monotone"
                    dataKey={seriesMode === 'collected' ? 'tournamentsCollectedAmount' : 'tournamentsValueAmount'}
                    name="Torneos"
                    stackId="1"
                    stroke="#3B82F6"
                    strokeWidth={2}
                    fill="url(#statsTournamentsFill)"
                  />
                </AreaChart>
              </ResponsiveContainer>
            </div>
          </section>

          {/* Distribución por actividad + Medios de pago */}
          <div className="grid grid-cols-1 xl:grid-cols-2 gap-6">
            <section className="bg-[#22242B] border border-[#31343E] rounded-xl p-4 sm:p-5 space-y-4">
              <div>
                <h3 className="text-base font-headline font-bold text-[#F2F3F5]">
                  Distribución por Tipo de Actividad
                </h3>
                <p className="text-sm text-[#9497A1]">
                  Actividades vigentes separadas de las señas retenidas por cancelaciones.
                </p>
              </div>

              {pieData.length > 0 && (
                <div className="h-56 w-full">
                  <ResponsiveContainer width="100%" height="100%">
                    <PieChart>
                      <Pie
                        data={pieData}
                        dataKey="value"
                        nameKey="name"
                        innerRadius={58}
                        outerRadius={88}
                        paddingAngle={3}
                      >
                        {pieData.map((entry) => (
                          <Cell key={entry.name} fill={entry.color} />
                        ))}
                      </Pie>
                      <Tooltip
                        contentStyle={{
                          backgroundColor: '#17181C',
                          borderColor: '#31343E',
                          borderRadius: '0.75rem',
                          color: '#F2F3F5',
                          fontSize: '14px',
                        }}
                        formatter={(value: unknown, name: unknown) => [
                          formatCurrencyArs(toNumericValue(value)),
                          String(name ?? ''),
                        ]}
                      />
                      <Legend wrapperStyle={{ fontSize: '14px' }} />
                    </PieChart>
                  </ResponsiveContainer>
                </div>
              )}

              <div className="overflow-x-auto">
                <table className="w-full min-w-[540px] text-sm text-left border-collapse">
                  <thead>
                    <tr className="border-b border-[#31343E] text-[#9497A1]">
                      <th className="py-2.5 pr-3 font-semibold">Actividad</th>
                      <th className="py-2.5 px-2 font-semibold text-right">Valor vigente</th>
                      <th className="py-2.5 px-2 font-semibold text-right">Cobrado vigente</th>
                      <th className="py-2.5 px-2 font-semibold text-right">Pendiente</th>
                      <th className="py-2.5 pl-2 font-semibold text-right">Retenido cancel.</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-[#31343E]/70">
                    {data.activityBreakdown.map((row) => (
                      <tr key={row.activityType} className="text-[#F2F3F5] align-top">
                        <td className="py-2.5 pr-3 font-semibold">
                          <span className="inline-flex items-center gap-2">
                            <span
                              className="h-3 w-3 rounded-full shrink-0"
                              style={{
                                backgroundColor:
                                  ACTIVITY_COLORS[row.activityType] ?? '#258653',
                              }}
                            />
                            <span>{row.label}</span>
                          </span>
                        </td>
                        <td className="py-2.5 px-2 text-right tabular-nums text-[#C5C8D1]">
                          {formatCurrencyArs(row.validValueAmount)}
                        </td>
                        <td className="py-2.5 px-2 text-right tabular-nums">
                          <div className="font-bold text-white">
                            {formatCurrencyArs(row.validNetCollectedAmount)}
                          </div>
                          {row.validOverpaymentAmount > 0 && (
                            <div className="text-sm text-[#4ADE80]">
                              Aplic. {formatCurrencyArs(row.validNetAppliedAmount)} · A favor +
                              {formatCurrencyArs(row.validOverpaymentAmount)}
                            </div>
                          )}
                          {row.validServiceRefundAmount > 0 && (
                            <div className="text-sm text-[#9497A1]">
                              Reemb. {formatCurrencyArs(row.validServiceRefundAmount)}
                            </div>
                          )}
                        </td>
                        <td className="py-2.5 px-2 text-right tabular-nums text-[#C5C8D1]">
                          {formatCurrencyArs(row.validOutstandingDebtAmount)}
                        </td>
                        <td className="py-2.5 pl-2 text-right tabular-nums text-[#F59E0B]">
                          {formatCurrencyArs(row.cancelledNetRetainedAmount)}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </section>

            {/* Desglose por medio de pago */}
            <section className="bg-[#22242B] border border-[#31343E] rounded-xl p-4 sm:p-5 space-y-4">
              <div className="flex items-start justify-between gap-3">
                <div>
                  <h3 className="text-base font-headline font-bold text-[#F2F3F5]">
                    Desglose por Medio de Pago
                  </h3>
                  <p className="text-sm text-[#9497A1]">
                    Total cobrado real ({formatCurrencyArs(kpis.totalNetCollectedAmount)}),
                    incluyendo actividades vigentes y retenciones de canceladas.
                  </p>
                </div>
                <CreditCard className="h-5 w-5 text-[#9497A1] shrink-0" strokeWidth={1.75} />
              </div>

              {data.paymentMethodBreakdown.length === 0 ? (
                <div className="rounded-lg bg-[#17181C] border border-[#31343E] p-6 text-center text-sm text-[#9497A1]">
                  No hay pagos ni reembolsos registrados para las actividades de este período.
                </div>
              ) : (
                <div className="space-y-4">
                  {data.paymentMethodBreakdown.map((method) => {
                    const widthPercent = Math.max(0, Math.min(100, method.sharePercent))
                    return (
                      <div
                        key={method.paymentMethod}
                        className="rounded-lg bg-[#17181C] border border-[#31343E] p-3.5 space-y-2"
                      >
                        <div className="flex flex-wrap items-center justify-between gap-2">
                          <span className="text-sm font-bold text-[#F2F3F5]">{method.label}</span>
                          <span className="text-sm font-bold text-[#4ADE80] tabular-nums">
                            {formatCurrencyArs(method.netCollectedAmount)} (
                            {formatPercent(method.sharePercent)})
                          </span>
                        </div>

                        <div className="h-2.5 w-full rounded-full bg-[#22242B] overflow-hidden">
                          <div
                            className="h-full rounded-full bg-[#258653] transition-all"
                            style={{ width: `${widthPercent}%` }}
                          />
                        </div>

                        <div className="flex flex-wrap items-center justify-between gap-2 text-sm text-[#9497A1]">
                          <span>{method.transactionsCount} operación(es)</span>
                          <span>
                            Cobrado {formatCurrencyArs(method.grossCollectedAmount)}
                            {method.refundsAmount > 0
                              ? ` · Reembolsos ${formatCurrencyArs(method.refundsAmount)}`
                              : ''}
                          </span>
                        </div>
                      </div>
                    )
                  })}
                </div>
              )}
            </section>
          </div>
        </>
      )}
    </div>
  )
}
