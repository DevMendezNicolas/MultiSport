import React from 'react'
import { Link } from 'react-router-dom'
import {
  CalendarRange,
  CircleDollarSign,
  ExternalLink,
  ReceiptText,
  RotateCcw,
  Trophy,
  Wallet,
} from 'lucide-react'
import {
  Bar,
  BarChart,
  CartesianGrid,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts'
import { cn } from '@/lib/utils'
import type { StatisticsTournamentsEventsResponse } from '../types'
import {
  formatCompactArs,
  formatCurrencyArs,
  formatDateTimeAr,
  formatIsoDateShort,
  getEventStatusLabel,
  getEventTypeLabel,
  getTournamentStatusLabel,
} from '../utils/statisticsFormatters'
import { KpiCard } from './StatisticsVisualPrimitives'

interface TournamentsEventsTabProps {
  data: StatisticsTournamentsEventsResponse
}

function toNumericValue(value: unknown): number {
  if (typeof value === 'number' && !Number.isNaN(value)) return value
  const parsed = Number(value)
  return Number.isNaN(parsed) ? 0 : parsed
}

function statusBadgeClass(status: string): string {
  switch (status) {
    case 'confirmed':
    case 'in_progress':
    case 'open':
      return 'bg-[#258653]/20 text-[#4ADE80] border-[#258653]/40'
    case 'completed':
      return 'bg-blue-950/40 text-blue-300 border-blue-800/50'
    case 'cancelled':
      return 'bg-red-950/40 text-red-300 border-red-800/50'
    default:
      return 'bg-[#17181C] text-[#C5C8D1] border-[#31343E]'
  }
}

export const TournamentsEventsTab: React.FC<TournamentsEventsTabProps> = ({ data }) => {
  const ts = data.tournamentsSummary
  const es = data.eventsSummary

  const validTournaments = data.tournaments.filter((t) => !t.isCancelled)
  const cancelledOrRetainedTournaments = data.tournaments.filter(
    (t) =>
      t.isCancelled ||
      t.cancelledGrossCollectedAmount > 0 ||
      t.cancelledRefundsAmount > 0 ||
      t.cancelledNetRetainedAmount !== 0
  )

  const validEvents = data.events.filter((e) => e.status !== 'cancelled')
  const cancelledEvents = data.events.filter((e) => e.status === 'cancelled')

  const eventTypeChartData = data.eventsByType.map((item) => ({
    name: item.label,
    validCollected: item.validNetCollectedAmount,
  }))

  return (
    <div className="space-y-8">
      {/* BLOQUE TORNEOS */}
      <section className="space-y-4">
        <div className="flex items-center gap-2.5 border-b border-[#31343E] pb-3">
          <Trophy className="h-5 w-5 text-[#4ADE80]" strokeWidth={1.75} />
          <div>
            <h3 className="text-lg font-headline font-bold text-[#F2F3F5]">Torneos</h3>
            <p className="text-sm text-[#9497A1]">
              Inscripciones de torneos que inician en el período y partidos programados o jugados en
              el período, con sus cobros, reembolsos y saldos pendientes por equipo.
            </p>
          </div>
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-4">
          <KpiCard
            label="Valor de torneos vigentes"
            value={formatCurrencyArs(ts.validValueAmount)}
            subtitle={`Inscripciones ${formatCurrencyArs(ts.registrationValidValueAmount)} · Partidos ${formatCurrencyArs(ts.matchFeesValidValueAmount)}`}
            icon={ReceiptText}
          />
          <KpiCard
            label="Cobrado por torneos vigentes"
            value={formatCurrencyArs(ts.validNetCollectedAmount)}
            subtitle={
              ts.validOverpaymentAmount > 0
                ? `Aplicado ${formatCurrencyArs(ts.validNetAppliedAmount)} · Saldo a favor +${formatCurrencyArs(ts.validOverpaymentAmount)}`
                : ts.validRefundsAmount > 0
                  ? `Cobros ${formatCurrencyArs(ts.validGrossCollectedAmount)} · Reembolsos ${formatCurrencyArs(ts.validRefundsAmount)}`
                  : `Inscrip. ${formatCurrencyArs(ts.registrationValidNetCollectedAmount)} · Partidos ${formatCurrencyArs(ts.matchFeesValidNetCollectedAmount)}`
            }
            icon={CircleDollarSign}
            accent="brand"
          />
          <KpiCard
            label="Saldo pendiente de cobro"
            value={formatCurrencyArs(ts.validOutstandingDebtAmount)}
            subtitle={`${ts.validTournamentsCount} torneo(s) vigente(s) · ${ts.activeTeamsCount} equipo(s)`}
            icon={Wallet}
            accent={ts.validOutstandingDebtAmount > 0 ? 'warning' : 'neutral'}
          />
          <KpiCard
            label="Retenido por cancelaciones"
            value={formatCurrencyArs(ts.cancelledNetRetainedAmount)}
            subtitle={`Cobrado ${formatCurrencyArs(ts.cancelledGrossCollectedAmount)} · Reemb. ${formatCurrencyArs(ts.cancelledRefundsAmount)} · Total cobrado ${formatCurrencyArs(ts.totalNetCollectedAmount)}`}
            icon={RotateCcw}
            accent={ts.cancelledNetRetainedAmount > 0 ? 'warning' : 'neutral'}
          />
        </div>

        {/* Tabla 1: Torneos vigentes */}
        <div className="bg-[#22242B] border border-[#31343E] rounded-xl p-4 sm:p-5">
          <h4 className="text-base font-bold text-[#F2F3F5] mb-3">Torneos vigentes</h4>
          {validTournaments.length === 0 ? (
            <div className="rounded-lg bg-[#17181C] border border-[#31343E] p-6 text-center text-sm text-[#9497A1]">
              No hay torneos vigentes con inscripciones o partidos en el período seleccionado.
            </div>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full min-w-[840px] text-sm text-left border-collapse">
                <thead>
                  <tr className="border-b border-[#31343E] text-[#9497A1]">
                    <th className="py-2.5 pr-3 font-semibold">Torneo</th>
                    <th className="py-2.5 px-2 font-semibold">Deporte</th>
                    <th className="py-2.5 px-2 font-semibold">Estado</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Equipos</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Inscripciones</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Partidos</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Valor vigente</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Cobrado vigente</th>
                    <th className="py-2.5 pl-2 font-semibold text-right">Pendiente</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#31343E]/70">
                  {validTournaments.map((t) => (
                    <tr key={t.tournamentId} className="text-[#F2F3F5] align-top">
                      <td className="py-3 pr-3">
                        <Link
                          to={`/admin/tournaments/${t.tournamentId}`}
                          className="font-semibold text-[#F2F3F5] hover:text-[#4ADE80] inline-flex items-center gap-1.5 transition-colors"
                        >
                          <span>{t.name}</span>
                          <ExternalLink className="h-3.5 w-3.5 shrink-0" strokeWidth={1.75} />
                        </Link>
                        <div className="text-sm text-[#9497A1]">
                          Inicio: {formatIsoDateShort(t.startDate)}
                        </div>
                      </td>
                      <td className="py-3 px-2 text-[#C5C8D1]">{t.sportName}</td>
                      <td className="py-3 px-2">
                        <span
                          className={cn(
                            'inline-block px-2.5 py-0.5 rounded-md border text-sm font-semibold',
                            statusBadgeClass(t.status)
                          )}
                        >
                          {getTournamentStatusLabel(t.status)}
                        </span>
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {t.activeTeamsCount}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {formatCurrencyArs(t.registrationValidValueAmount)}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {formatCurrencyArs(t.matchFeesValidValueAmount)}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums font-semibold">
                        {formatCurrencyArs(t.validValueAmount)}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums">
                        <div className="font-bold text-[#4ADE80]">
                          {formatCurrencyArs(t.validNetCollectedAmount)}
                        </div>
                        {t.validOverpaymentAmount > 0 && (
                          <div className="text-sm text-[#4ADE80]">
                            Aplic. {formatCurrencyArs(t.validNetAppliedAmount)} · A favor +
                            {formatCurrencyArs(t.validOverpaymentAmount)}
                          </div>
                        )}
                        {t.validServiceRefundAmount > 0 && (
                          <div className="text-sm text-[#9497A1]">
                            Reemb. {formatCurrencyArs(t.validServiceRefundAmount)}
                          </div>
                        )}
                        {t.validExcessRefundAmount > 0 && (
                          <div className="text-sm text-red-300">
                            Reemb. exced. {formatCurrencyArs(t.validExcessRefundAmount)}
                          </div>
                        )}
                      </td>
                      <td className="py-3 pl-2 text-right tabular-nums text-[#C5C8D1]">
                        {formatCurrencyArs(t.validOutstandingDebtAmount)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>

        {/* Tabla 2 (condicional): Torneos cancelados o bajas con movimientos */}
        {cancelledOrRetainedTournaments.length > 0 && (
          <div className="bg-[#22242B] border border-[#D46211]/40 rounded-xl p-4 sm:p-5">
            <h4 className="text-base font-bold text-[#F2F3F5] mb-3">
              Torneos cancelados y bajas con movimientos
            </h4>
            <div className="overflow-x-auto">
              <table className="w-full min-w-[700px] text-sm text-left border-collapse">
                <thead>
                  <tr className="border-b border-[#31343E] text-[#9497A1]">
                    <th className="py-2.5 pr-3 font-semibold">Torneo</th>
                    <th className="py-2.5 px-2 font-semibold">Deporte</th>
                    <th className="py-2.5 px-2 font-semibold">Estado</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Cobrado</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Reembolsado</th>
                    <th className="py-2.5 pl-2 font-semibold text-right">Retenido neto</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#31343E]/70">
                  {cancelledOrRetainedTournaments.map((t) => (
                    <tr key={`cancel-${t.tournamentId}`} className="text-[#F2F3F5]">
                      <td className="py-3 pr-3">
                        <Link
                          to={`/admin/tournaments/${t.tournamentId}`}
                          className="font-semibold text-[#F2F3F5] hover:text-[#4ADE80] inline-flex items-center gap-1.5 transition-colors"
                        >
                          <span>{t.name}</span>
                          <ExternalLink className="h-3.5 w-3.5 shrink-0" strokeWidth={1.75} />
                        </Link>
                      </td>
                      <td className="py-3 px-2 text-[#C5C8D1]">{t.sportName}</td>
                      <td className="py-3 px-2">
                        <span
                          className={cn(
                            'inline-block px-2.5 py-0.5 rounded-md border text-sm font-semibold',
                            statusBadgeClass(t.status)
                          )}
                        >
                          {getTournamentStatusLabel(t.status)}
                        </span>
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {formatCurrencyArs(t.cancelledGrossCollectedAmount)}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {formatCurrencyArs(t.cancelledRefundsAmount)}
                      </td>
                      <td className="py-3 pl-2 text-right tabular-nums font-bold text-[#F59E0B]">
                        {formatCurrencyArs(t.cancelledNetRetainedAmount)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        )}
      </section>

      {/* BLOQUE EVENTOS */}
      <section className="space-y-4">
        <div className="flex items-center gap-2.5 border-b border-[#31343E] pb-3">
          <CalendarRange className="h-5 w-5 text-[#F59E0B]" strokeWidth={1.75} />
          <div>
            <h3 className="text-lg font-headline font-bold text-[#F2F3F5]">Eventos Privados</h3>
            <p className="text-sm text-[#9497A1]">
              Eventos vigentes separados de los eventos cancelados con señas retenidas o
              reembolsadas.
            </p>
          </div>
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-4">
          <KpiCard
            label="Valor de eventos vigentes"
            value={formatCurrencyArs(es.validValueAmount)}
            subtitle={
              es.validDiscountsAmount > 0
                ? `Valor original ${formatCurrencyArs(es.validGrossValueAmount)} · Descuentos ${formatCurrencyArs(es.validDiscountsAmount)}`
                : `${es.validEventsCount} evento(s) vigente(s) (${es.confirmedEventsCount} conf. · ${es.completedEventsCount} fin.)`
            }
            icon={ReceiptText}
          />
          <KpiCard
            label="Cobrado por eventos vigentes"
            value={formatCurrencyArs(es.validNetCollectedAmount)}
            subtitle={
              es.validRefundsAmount > 0
                ? `Cobros ${formatCurrencyArs(es.validGrossCollectedAmount)} · Reembolsos ${formatCurrencyArs(es.validRefundsAmount)}`
                : `Cobros recibidos sobre ${es.validEventsCount} evento(s) vigente(s).`
            }
            icon={CircleDollarSign}
            accent="brand"
          />
          <KpiCard
            label="Saldo pendiente de cobro"
            value={formatCurrencyArs(es.validOutstandingDebtAmount)}
            subtitle="Diferencia pendiente sobre eventos confirmados o finalizados."
            icon={Wallet}
            accent={es.validOutstandingDebtAmount > 0 ? 'warning' : 'neutral'}
          />
          <KpiCard
            label="Retenido por cancelaciones"
            value={formatCurrencyArs(es.cancelledNetRetainedAmount)}
            subtitle={`Cancelados: ${es.cancelledEventsCount} · Cobrado ${formatCurrencyArs(es.cancelledGrossCollectedAmount)} · Reemb. ${formatCurrencyArs(es.cancelledRefundsAmount)}`}
            icon={RotateCcw}
            accent={es.cancelledNetRetainedAmount > 0 ? 'warning' : 'neutral'}
          />
        </div>

        {eventTypeChartData.length > 0 && (
          <div className="bg-[#22242B] border border-[#31343E] rounded-xl p-4 sm:p-5 space-y-4">
            <h4 className="text-base font-bold text-[#F2F3F5]">
              Cobrado por tipo de evento vigente
            </h4>
            <div className="h-64 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <BarChart
                  data={eventTypeChartData}
                  margin={{ top: 8, right: 16, left: 0, bottom: 4 }}
                >
                  <CartesianGrid strokeDasharray="3 3" stroke="#31343E" vertical={false} />
                  <XAxis
                    dataKey="name"
                    stroke="#9497A1"
                    tick={{ fill: '#C5C8D1', fontSize: 13 }}
                    tickLine={false}
                  />
                  <YAxis
                    stroke="#9497A1"
                    tick={{ fill: '#9497A1', fontSize: 13 }}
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
                    formatter={(value: unknown) => [
                      formatCurrencyArs(toNumericValue(value)),
                      'Cobrado por eventos vigentes',
                    ]}
                  />
                  <Bar
                    dataKey="validCollected"
                    name="Cobrado por eventos vigentes"
                    fill="#D46211"
                    radius={[6, 6, 0, 0]}
                    maxBarSize={48}
                  />
                </BarChart>
              </ResponsiveContainer>
            </div>
          </div>
        )}

        {/* Tabla 1: Eventos vigentes */}
        <div className="bg-[#22242B] border border-[#31343E] rounded-xl p-4 sm:p-5">
          <h4 className="text-base font-bold text-[#F2F3F5] mb-3">Eventos vigentes</h4>
          {validEvents.length === 0 ? (
            <div className="rounded-lg bg-[#17181C] border border-[#31343E] p-6 text-center text-sm text-[#9497A1]">
              No hay eventos vigentes registrados para los filtros seleccionados.
            </div>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full min-w-[820px] text-sm text-left border-collapse">
                <thead>
                  <tr className="border-b border-[#31343E] text-[#9497A1]">
                    <th className="py-2.5 pr-3 font-semibold">Evento</th>
                    <th className="py-2.5 px-2 font-semibold">Tipo</th>
                    <th className="py-2.5 px-2 font-semibold">Cliente</th>
                    <th className="py-2.5 px-2 font-semibold">Estado</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Canchas</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Valor vigente</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Cobrado</th>
                    <th className="py-2.5 pl-2 font-semibold text-right">Pendiente</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#31343E]/70">
                  {validEvents.map((ev) => (
                    <tr key={ev.eventId} className="text-[#F2F3F5] align-top">
                      <td className="py-3 pr-3">
                        <Link
                          to={`/admin/events/${ev.eventId}`}
                          className="font-semibold text-[#F2F3F5] hover:text-[#4ADE80] inline-flex items-center gap-1.5 transition-colors"
                        >
                          <span>{ev.title}</span>
                          <ExternalLink className="h-3.5 w-3.5 shrink-0" strokeWidth={1.75} />
                        </Link>
                        <div className="text-sm text-[#9497A1]">
                          {formatDateTimeAr(ev.startTimeUtc)}
                        </div>
                      </td>
                      <td className="py-3 px-2 text-[#C5C8D1]">{getEventTypeLabel(ev.eventType)}</td>
                      <td className="py-3 px-2 text-[#C5C8D1]">{ev.customerName}</td>
                      <td className="py-3 px-2">
                        <span
                          className={cn(
                            'inline-block px-2.5 py-0.5 rounded-md border text-sm font-semibold',
                            statusBadgeClass(ev.status)
                          )}
                        >
                          {getEventStatusLabel(ev.status)}
                        </span>
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {ev.courtsCount}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums font-semibold">
                        {formatCurrencyArs(ev.validValueAmount)}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums">
                        <div className="font-bold text-[#4ADE80]">
                          {formatCurrencyArs(ev.netCollectedAmount)}
                        </div>
                        {ev.overpaymentAmount > 0 && (
                          <div className="text-sm text-[#4ADE80]">
                            Aplic. {formatCurrencyArs(ev.netAppliedAmount)} · A favor +
                            {formatCurrencyArs(ev.overpaymentAmount)}
                          </div>
                        )}
                        {ev.serviceRefundAmount > 0 && (
                          <div className="text-sm text-[#9497A1]">
                            Reemb. {formatCurrencyArs(ev.serviceRefundAmount)}
                          </div>
                        )}
                      </td>
                      <td className="py-3 pl-2 text-right tabular-nums text-[#C5C8D1]">
                        {formatCurrencyArs(ev.outstandingDebtAmount)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>

        {/* Tabla 2 (condicional): Eventos cancelados con su valor original y retención real */}
        {cancelledEvents.length > 0 && (
          <div className="bg-[#22242B] border border-[#D46211]/40 rounded-xl p-4 sm:p-5">
            <h4 className="text-base font-bold text-[#F2F3F5] mb-3">Eventos cancelados</h4>
            <div className="overflow-x-auto">
              <table className="w-full min-w-[820px] text-sm text-left border-collapse">
                <thead>
                  <tr className="border-b border-[#31343E] text-[#9497A1]">
                    <th className="py-2.5 pr-3 font-semibold">Evento</th>
                    <th className="py-2.5 px-2 font-semibold">Tipo</th>
                    <th className="py-2.5 px-2 font-semibold">Cliente</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Valor original</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Cobrado</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Reembolsado</th>
                    <th className="py-2.5 pl-2 font-semibold text-right">Retenido neto</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#31343E]/70">
                  {cancelledEvents.map((ev) => (
                    <tr key={ev.eventId} className="text-[#F2F3F5]">
                      <td className="py-3 pr-3">
                        <Link
                          to={`/admin/events/${ev.eventId}`}
                          className="font-semibold text-[#F2F3F5] hover:text-[#4ADE80] inline-flex items-center gap-1.5 transition-colors"
                        >
                          <span>{ev.title}</span>
                          <ExternalLink className="h-3.5 w-3.5 shrink-0" strokeWidth={1.75} />
                        </Link>
                        <div className="text-sm text-[#9497A1]">
                          {formatDateTimeAr(ev.startTimeUtc)}
                        </div>
                      </td>
                      <td className="py-3 px-2 text-[#C5C8D1]">{getEventTypeLabel(ev.eventType)}</td>
                      <td className="py-3 px-2 text-[#C5C8D1]">{ev.customerName}</td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#9497A1] line-through">
                        {formatCurrencyArs(ev.originalFinalPrice)}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {formatCurrencyArs(ev.grossCollectedAmount)}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {formatCurrencyArs(ev.refundsAmount)}
                      </td>
                      <td className="py-3 pl-2 text-right tabular-nums font-bold text-[#F59E0B]">
                        {formatCurrencyArs(ev.retainedAmount)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        )}
      </section>
    </div>
  )
}
