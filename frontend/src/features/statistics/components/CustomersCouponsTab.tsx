import React from 'react'
import { Link } from 'react-router-dom'
import {
  BadgePercent,
  CheckCircle2,
  ExternalLink,
  Info,
  Repeat,
  TicketPercent,
  UserPlus,
  Users,
} from 'lucide-react'
import { cn } from '@/lib/utils'
import type { StatisticsCustomersCouponsResponse } from '../types'
import {
  formatCurrencyArs,
  formatDateTimeAr,
  formatPercent,
  getCouponStatusLabel,
  getCustomerTypeLabel,
} from '../utils/statisticsFormatters'
import { KpiCard } from './StatisticsVisualPrimitives'

interface CustomersCouponsTabProps {
  data: StatisticsCustomersCouponsResponse
}

function couponStatusClass(status: string): string {
  switch (status) {
    case 'active':
      return 'bg-[#258653]/20 text-[#4ADE80] border-[#258653]/40'
    case 'scheduled':
      return 'bg-blue-950/40 text-blue-300 border-blue-800/50'
    case 'cancelled':
      return 'bg-red-950/40 text-red-300 border-red-800/50'
    default:
      return 'bg-[#17181C] text-[#C5C8D1] border-[#31343E]'
  }
}

export const CustomersCouponsTab: React.FC<CustomersCouponsTabProps> = ({ data }) => {
  const cs = data.customersSummary
  const cp = data.couponsSummary

  return (
    <div className="space-y-8">
      {/* BLOQUE CLIENTES */}
      <section className="space-y-4">
        <div className="flex items-center gap-2.5 border-b border-[#31343E] pb-3">
          <Users className="h-5 w-5 text-[#4ADE80]" strokeWidth={1.75} />
          <div>
            <h3 className="text-lg font-headline font-bold text-[#F2F3F5]">Clientes</h3>
            <p className="text-sm text-[#9497A1]">
              Recurrencia, valor y cobros de clientes con turnos o eventos vigentes en el período.
            </p>
          </div>
        </div>

        <div className="bg-[#22242B] border border-[#31343E] rounded-xl p-4 flex items-start gap-3">
          <Info className="h-5 w-5 text-[#9497A1] shrink-0 mt-0.5" strokeWidth={1.75} />
          <p className="text-sm text-[#C5C8D1] leading-relaxed">
            {cs.excludesTournamentsDisclosure}
          </p>
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-4">
          <KpiCard
            label="Clientes activos"
            value={String(cs.activeCustomersInPeriodCount)}
            subtitle={`Visita única: ${cs.singleVisitCustomersCount}`}
            icon={Users}
            accent="brand"
          />
          <KpiCard
            label="Clientes recurrentes"
            value={String(cs.repeatCustomersCount)}
            subtitle="Clientes con 2 o más actividades vigentes en el período."
            icon={Repeat}
          />
          <KpiCard
            label="Tasa de repetición"
            value={formatPercent(cs.repeatRatePercent)}
            subtitle="Proporción de recurrentes sobre clientes activos del rango."
            icon={Repeat}
          />
          <KpiCard
            label="Clientes nuevos"
            value={String(cs.newCustomersInPeriodCount)}
            subtitle="Dados de alta durante el rango de fechas consultado."
            icon={UserPlus}
          />
        </div>

        <div className="bg-[#22242B] border border-[#31343E] rounded-xl p-4 sm:p-5">
          <h4 className="text-base font-bold text-[#F2F3F5] mb-3">
            Top 10 Clientes del Período
          </h4>
          {data.topCustomers.length === 0 ? (
            <div className="rounded-lg bg-[#17181C] border border-[#31343E] p-6 text-center text-sm text-[#9497A1]">
              No hay clientes vinculados con actividades vigentes en el período seleccionado.
            </div>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full min-w-[820px] text-sm text-left border-collapse">
                <thead>
                  <tr className="border-b border-[#31343E] text-[#9497A1]">
                    <th className="py-2.5 pr-3 font-semibold">Cliente</th>
                    <th className="py-2.5 px-2 font-semibold">Tipo</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Turnos</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Eventos</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Valor vigente</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Cobrado vigente</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Pendiente</th>
                    <th className="py-2.5 pl-2 font-semibold text-right">Última actividad</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#31343E]/70">
                  {data.topCustomers.map((customer) => (
                    <tr key={customer.customerId} className="text-[#F2F3F5] align-top">
                      <td className="py-3 pr-3">
                        <Link
                          to={`/admin/customers/${customer.customerId}`}
                          className="font-semibold text-[#F2F3F5] hover:text-[#4ADE80] inline-flex items-center gap-1.5 transition-colors"
                        >
                          <span>{customer.customerName}</span>
                          <ExternalLink className="h-3.5 w-3.5 shrink-0" strokeWidth={1.75} />
                        </Link>
                      </td>
                      <td className="py-3 px-2 text-[#C5C8D1]">
                        {getCustomerTypeLabel(customer.customerType)}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {customer.bookingsCount}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {customer.eventsCount}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {formatCurrencyArs(customer.validValueAmount)}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums">
                        <div className="font-bold text-[#4ADE80]">
                          {formatCurrencyArs(customer.validNetCollectedAmount)}
                        </div>
                        {customer.validOverpaymentAmount > 0 && (
                          <div className="text-sm text-[#4ADE80]">
                            A favor +{formatCurrencyArs(customer.validOverpaymentAmount)}
                          </div>
                        )}
                        {customer.validServiceRefundAmount > 0 && (
                          <div className="text-sm text-[#9497A1]">
                            Reemb. {formatCurrencyArs(customer.validServiceRefundAmount)}
                          </div>
                        )}
                        {customer.cancelledNetRetainedAmount > 0 && (
                          <div className="text-sm text-[#F59E0B]">
                            Cancel. +{formatCurrencyArs(customer.cancelledNetRetainedAmount)}
                          </div>
                        )}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {formatCurrencyArs(customer.validOutstandingDebtAmount)}
                      </td>
                      <td className="py-3 pl-2 text-right tabular-nums text-[#9497A1]">
                        {formatDateTimeAr(customer.lastActivityAt)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      </section>

      {/* BLOQUE CUPONES Y DESCUENTOS */}
      <section className="space-y-4">
        <div className="flex items-center gap-2.5 border-b border-[#31343E] pb-3">
          <TicketPercent className="h-5 w-5 text-[#4ADE80]" strokeWidth={1.75} />
          <div>
            <h3 className="text-lg font-headline font-bold text-[#F2F3F5]">
              Cupones y Descuentos
            </h3>
            <p className="text-sm text-[#9497A1]">
              Impacto promocional consolidado: canjes de cupones, turnos bonificados 100%,
              descuentos rápidos y bonificaciones en eventos.
            </p>
          </div>
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-4">
          <KpiCard
            label="Canjes de cupones activos"
            value={String(cp.activeRedemptionsCount)}
            subtitle={`Liberados por cancelación: ${cp.releasedRedemptionsCount}`}
            icon={TicketPercent}
            accent="brand"
          />
          <KpiCard
            label="Turnos bonificados 100%"
            value={String(cp.fullyBonifiedBookingsCount)}
            subtitle="Confirmados con cupón total sin generar cobros ficticios."
            icon={CheckCircle2}
          />
          <KpiCard
            label="Descuento por cupones"
            value={formatCurrencyArs(cp.totalCouponDiscountAmount)}
            subtitle={`Descuentos rápidos: ${formatCurrencyArs(cp.totalQuickDiscountAmount)}`}
            icon={BadgePercent}
          />
          <KpiCard
            label="Total descuentos del complejo"
            value={formatCurrencyArs(cp.totalAllDiscountsAmount)}
            subtitle={`Incluye eventos: ${formatCurrencyArs(cp.totalEventDiscountAmount)}`}
            icon={BadgePercent}
          />
        </div>

        <div className="bg-[#22242B] border border-[#31343E] rounded-xl p-4 sm:p-5">
          <h4 className="text-base font-bold text-[#F2F3F5] mb-3">
            Cupones más utilizados en el período
          </h4>
          {data.topCoupons.length === 0 ? (
            <div className="rounded-lg bg-[#17181C] border border-[#31343E] p-6 text-center text-sm text-[#9497A1]">
              No se registraron canjes de cupones activos durante el rango seleccionado.
            </div>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full min-w-[780px] text-sm text-left border-collapse">
                <thead>
                  <tr className="border-b border-[#31343E] text-[#9497A1]">
                    <th className="py-2.5 pr-3 font-semibold">Código / Nombre</th>
                    <th className="py-2.5 px-2 font-semibold">Beneficio</th>
                    <th className="py-2.5 px-2 font-semibold">Estado</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Canjes</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Bonif. 100%</th>
                    <th className="py-2.5 px-2 font-semibold text-right">Descuento total</th>
                    <th className="py-2.5 pl-2 font-semibold text-right">Valor neto generado</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#31343E]/70">
                  {data.topCoupons.map((coupon) => (
                    <tr key={coupon.couponId} className="text-[#F2F3F5]">
                      <td className="py-3 pr-3">
                        <div className="font-mono font-bold text-[#4ADE80]">{coupon.code}</div>
                        <div className="text-sm text-[#9497A1]">{coupon.name}</div>
                      </td>
                      <td className="py-3 px-2 text-[#C5C8D1] tabular-nums">
                        {coupon.discountType === 'percentage'
                          ? `${coupon.discountValue}%`
                          : formatCurrencyArs(coupon.discountValue)}
                      </td>
                      <td className="py-3 px-2">
                        <span
                          className={cn(
                            'inline-block px-2.5 py-0.5 rounded-md border text-sm font-semibold',
                            couponStatusClass(coupon.effectiveStatus)
                          )}
                        >
                          {getCouponStatusLabel(coupon.effectiveStatus)}
                        </span>
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums font-semibold">
                        {coupon.redemptionsCount}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#C5C8D1]">
                        {coupon.fullyBonifiedCount}
                      </td>
                      <td className="py-3 px-2 text-right tabular-nums text-[#F59E0B] font-semibold">
                        {formatCurrencyArs(coupon.totalDiscountAmount)}
                      </td>
                      <td className="py-3 pl-2 text-right tabular-nums font-bold text-[#F2F3F5]">
                        {formatCurrencyArs(coupon.netFinalPriceGenerated)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      </section>
    </div>
  )
}
