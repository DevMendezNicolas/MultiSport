import React from 'react'
import { Calendar, Dumbbell, History, TicketPercent, Users } from 'lucide-react'
import { Sheet, SheetBody, SheetFooter, SheetHeader } from '@/components/ui/sheet'
import { Skeleton } from '@/components/ui/skeleton'
import { useCouponDetail } from '../hooks/useCoupons'
import {
  formatCouponValidityDate,
  formatCurrencyARS,
  formatDiscountLabel,
} from '../utils/couponPricing'
import { CouponStatusBadge } from './CouponStatusBadge'

interface CouponDetailSheetProps {
  couponId: string | null
  isOpen: boolean
  onClose: () => void
}

export const CouponDetailSheet: React.FC<CouponDetailSheetProps> = ({
  couponId,
  isOpen,
  onClose,
}) => {
  const { data, isLoading } = useCouponDetail(isOpen ? couponId : null)

  return (
    <Sheet isOpen={isOpen} onClose={onClose} side="right">
      <div className="flex flex-col h-full">
        <SheetHeader onClose={onClose}>
          <div className="flex items-center gap-3">
            <div className="h-10 w-10 rounded-xl bg-[#22242B] border border-[#31343E] flex items-center justify-center text-[#258653]">
              <TicketPercent className="h-5 w-5" strokeWidth={1.75} />
            </div>
            <div>
              <h2 className="text-lg font-headline font-bold text-[#F2F3F5] leading-tight">
                {data ? data.coupon.code : 'Detalle del Cupón'}
              </h2>
              {data && <p className="text-sm text-[#9497A1] mt-0.5">{data.coupon.name}</p>}
            </div>
          </div>
        </SheetHeader>

        <SheetBody className="space-y-5 bg-[#17181C] text-[#F2F3F5]">
          {isLoading || !data ? (
            <div className="space-y-4">
              <Skeleton className="h-28 w-full rounded-xl bg-[#22242B]" />
              <Skeleton className="h-36 w-full rounded-xl bg-[#22242B]" />
              <Skeleton className="h-44 w-full rounded-xl bg-[#22242B]" />
            </div>
          ) : (
            <>
              {/* Resumen */}
              <div className="p-4 rounded-xl bg-[#22242B] border border-[#31343E] space-y-3">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="text-2xl font-headline font-black text-[#4ADE80]">
                    {formatDiscountLabel(data.coupon.discountType, data.coupon.discountValue)}
                  </span>
                  <CouponStatusBadge status={data.coupon.effectiveStatus} />
                </div>

                {data.coupon.description && (
                  <p className="text-sm text-[#9497A1]">{data.coupon.description}</p>
                )}

                <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 pt-2 border-t border-[#31343E] text-sm">
                  <div className="flex items-start gap-2">
                    <Calendar className="h-4 w-4 text-[#9497A1] mt-0.5 shrink-0" strokeWidth={1.75} />
                    <div>
                      <span className="text-[#9497A1] block">Vigencia</span>
                      <span className="font-semibold text-[#F2F3F5]">
                        {formatCouponValidityDate(data.coupon.validFrom, data.coupon.hasTimeWindow)}
                        {' — '}
                        {data.coupon.validUntil
                          ? formatCouponValidityDate(
                              data.coupon.validUntil,
                              data.coupon.hasTimeWindow
                            )
                          : 'Sin fecha límite'}
                      </span>
                    </div>
                  </div>

                  <div>
                    <span className="text-[#9497A1] block">Consumo</span>
                    <span className="font-semibold text-[#F2F3F5]">
                      {data.coupon.activeRedemptionsCount} uso(s) activo(s)
                      {data.coupon.maxUsesTotal != null
                        ? ` / ${data.coupon.maxUsesTotal} global`
                        : ''}
                    </span>
                    {data.coupon.maxUsesPerCustomer != null && (
                      <span className="text-sm text-[#9497A1] block">
                        Máx. {data.coupon.maxUsesPerCustomer} uso(s) por cliente
                      </span>
                    )}
                  </div>
                </div>

                {data.coupon.cancelledAt && (
                  <div className="pt-2 border-t border-[#31343E] text-sm text-red-300">
                    Baja registrada el{' '}
                    {formatCouponValidityDate(data.coupon.cancelledAt, true)}
                    {data.coupon.cancellationReason ? ` · ${data.coupon.cancellationReason}` : ''}
                  </div>
                )}
              </div>

              {/* Deportes */}
              <div className="p-4 rounded-xl bg-[#22242B] border border-[#31343E] space-y-2.5">
                <div className="flex items-center gap-2 text-sm font-bold text-[#F2F3F5]">
                  <Dumbbell className="h-4 w-4 text-[#258653]" strokeWidth={2} />
                  <span>Deportes aplicables</span>
                </div>
                {!data.coupon.isSportRestricted ? (
                  <p className="text-sm text-[#9497A1]">
                    Aplica a todos los deportes habilitados del complejo.
                  </p>
                ) : (
                  <div className="flex flex-wrap gap-2">
                    {data.coupon.sports.map((s) => (
                      <span
                        key={s.sportId}
                        className="px-2.5 py-1 rounded-lg bg-[#17181C] border border-[#31343E] text-sm font-semibold text-[#F2F3F5]"
                      >
                        {s.sportName}
                      </span>
                    ))}
                  </div>
                )}
              </div>

              {/* Clientes exclusivos */}
              <div className="p-4 rounded-xl bg-[#22242B] border border-[#31343E] space-y-2.5">
                <div className="flex items-center gap-2 text-sm font-bold text-[#F2F3F5]">
                  <Users className="h-4 w-4 text-[#258653]" strokeWidth={2} />
                  <span>Destinatarios</span>
                </div>
                {!data.coupon.isCustomerRestricted ? (
                  <p className="text-sm text-[#9497A1]">
                    Cupón público disponible para cualquier cliente del complejo.
                  </p>
                ) : (
                  <div className="divide-y divide-[#31343E]/60">
                    {data.coupon.customers.map((c) => (
                      <div
                        key={c.customerId}
                        className="py-2 flex items-center justify-between gap-2 text-sm"
                      >
                        <div className="min-w-0">
                          <span className="font-semibold text-[#F2F3F5] block truncate">
                            {c.name}
                          </span>
                          <span className="text-[#9497A1] font-mono">{c.phone}</span>
                        </div>
                        <span className="font-mono font-bold text-[#F2F3F5] shrink-0">
                          {c.usedCount}
                          {data.coupon.maxUsesPerCustomer != null
                            ? ` / ${data.coupon.maxUsesPerCustomer}`
                            : ' usado(s)'}
                        </span>
                      </div>
                    ))}
                  </div>
                )}
              </div>

              {/* Historial de canjes */}
              <div className="p-4 rounded-xl bg-[#22242B] border border-[#31343E] space-y-3">
                <div className="flex items-center gap-2 text-sm font-bold text-[#F2F3F5]">
                  <History className="h-4 w-4 text-[#258653]" strokeWidth={2} />
                  <span>Historial de canjes ({data.redemptions.length})</span>
                </div>

                {data.redemptions.length === 0 ? (
                  <p className="text-sm text-[#9497A1]">
                    Todavía no se registraron canjes para este cupón.
                  </p>
                ) : (
                  <div className="space-y-2.5">
                    {data.redemptions.map((r) => (
                      <div
                        key={r.id}
                        className="p-3 rounded-xl bg-[#17181C] border border-[#31343E] space-y-1.5 text-sm"
                      >
                        <div className="flex items-center justify-between gap-2">
                          <span className="font-bold text-[#F2F3F5]">{r.customerName}</span>
                          <span
                            className={
                              r.status === 'applied'
                                ? 'px-2 py-0.5 rounded-md bg-[#258653]/15 text-[#4ADE80] border border-[#258653]/40 font-semibold'
                                : 'px-2 py-0.5 rounded-md bg-amber-500/15 text-amber-300 border border-amber-500/40 font-semibold'
                            }
                          >
                            {r.status === 'applied' ? 'Aplicado' : 'Liberado'}
                          </span>
                        </div>
                        <div className="text-[#9497A1]">
                          {r.courtName} · {r.sportName} · Turno{' '}
                          {formatCouponValidityDate(r.bookingStartTimeUtc, true)}
                        </div>
                        <div className="flex flex-wrap items-center justify-between gap-2 pt-1 font-mono">
                          <span className="text-[#9497A1]">
                            Base {formatCurrencyARS(r.basePriceBeforeCoupon)} · Desc.{' '}
                            <strong className="text-[#4ADE80]">
                              -{formatCurrencyARS(r.discountApplied)}
                            </strong>
                          </span>
                          <span className="font-bold text-[#F2F3F5]">
                            Final {formatCurrencyARS(r.finalPrice)}
                          </span>
                        </div>
                        {r.status === 'released' && r.releasedAt && (
                          <div className="text-amber-300">
                            Cupo restaurado el {formatCouponValidityDate(r.releasedAt, true)}
                            {r.releaseReason ? ` (${r.releaseReason})` : ''}
                          </div>
                        )}
                      </div>
                    ))}
                  </div>
                )}
              </div>
            </>
          )}
        </SheetBody>

        <SheetFooter>
          <button
            type="button"
            onClick={onClose}
            className="w-full sm:w-auto min-h-[44px] px-5 py-2.5 rounded-xl bg-[#22242B] border border-[#31343E] text-sm font-bold uppercase tracking-wider text-[#F2F3F5] hover:bg-[#292B34] transition-colors cursor-pointer"
          >
            Cerrar
          </button>
        </SheetFooter>
      </div>
    </Sheet>
  )
}
