import React, { useState } from 'react'
import { AlertTriangle, Ban, ShieldAlert, TicketPercent } from 'lucide-react'
import {
  Sheet,
  SheetBody,
  SheetFooter,
  SheetHeader,
} from '@/components/ui/sheet'
import { extractCouponErrorMessage, useCancelCoupon } from '../hooks/useCoupons'
import { formatDiscountLabel } from '../utils/couponPricing'
import { CouponStatusBadge } from './CouponStatusBadge'
import type { CouponSummaryDto } from '../types'

interface CancelCouponSheetProps {
  coupon: CouponSummaryDto | null
  isOpen: boolean
  onClose: () => void
}

export const CancelCouponSheet: React.FC<CancelCouponSheetProps> = ({
  coupon,
  isOpen,
  onClose,
}) => {
  const cancelMutation = useCancelCoupon()
  const [reason, setReason] = useState('')
  const [errorDetail, setErrorDetail] = useState<string | null>(null)

  if (!coupon) return null

  const trimmedReason = reason.trim()

  const handleConfirm = async () => {
    if (cancelMutation.isPending) return
    setErrorDetail(null)

    try {
      await cancelMutation.mutateAsync({
        id: coupon.id,
        payload: trimmedReason ? { reason: trimmedReason } : undefined,
      })
      onClose()
    } catch (error) {
      setErrorDetail(
        extractCouponErrorMessage(error, 'No se pudo dar de baja el cupón.')
      )
    }
  }

  return (
    <Sheet
      isOpen={isOpen}
      onClose={cancelMutation.isPending ? () => {} : onClose}
      side="right"
    >
      <div className="flex flex-col h-full bg-[#16181D] text-[#F2F3F5]">
        <SheetHeader onClose={cancelMutation.isPending ? () => {} : onClose}>
          <div className="flex items-center gap-3">
            <div className="h-10 w-10 rounded-xl bg-red-950/40 border border-red-900/50 flex items-center justify-center text-red-400 shrink-0">
              <Ban className="h-5 w-5" strokeWidth={2} />
            </div>
            <div>
              <h2 className="text-base sm:text-lg font-black text-[#F2F3F5] uppercase tracking-tight font-headline">
                Dar de Baja Cupón
              </h2>
              <span className="text-sm text-[#9497A1] block">
                Cancelación definitiva del beneficio promocional
              </span>
            </div>
          </div>
        </SheetHeader>

        <SheetBody className="space-y-6">
          <div className="border border-[#31343E] rounded-xl p-4 bg-[#1E2027] space-y-3">
            <div className="flex items-center justify-between gap-2 flex-wrap">
              <div className="inline-flex items-center gap-2 font-mono font-bold text-[#F2F3F5] text-base">
                <TicketPercent className="h-4 w-4 text-[#258653]" strokeWidth={2} />
                <span>{coupon.code}</span>
              </div>
              <CouponStatusBadge status={coupon.effectiveStatus} />
            </div>

            <div className="space-y-1">
              <p className="text-base font-bold text-[#F2F3F5]">{coupon.name}</p>
              <p className="text-sm text-[#9497A1]">
                Descuento:{' '}
                <span className="font-mono font-bold text-[#F2F3F5]">
                  {formatDiscountLabel(coupon.discountType, coupon.discountValue)}
                </span>{' '}
                · Canjes activos:{' '}
                <span className="font-mono font-bold text-[#F2F3F5]">
                  {coupon.maxUsesTotal != null
                    ? `${coupon.activeRedemptionsCount} / ${coupon.maxUsesTotal}`
                    : coupon.activeRedemptionsCount}
                </span>
              </p>
            </div>
          </div>

          <div className="bg-amber-950/20 border border-amber-800/40 rounded-xl p-4 space-y-2">
            <div className="flex items-center gap-2 text-sm font-bold uppercase tracking-wider text-amber-400">
              <AlertTriangle className="h-4 w-4 text-amber-500 shrink-0" strokeWidth={2} />
              <span>Acción definitiva</span>
            </div>
            <p className="text-sm text-[#F2F3F5] leading-relaxed">
              El cupón <strong>{coupon.code}</strong> dejará de estar disponible de inmediato para
              nuevos turnos.
            </p>
            <p className="text-sm text-[#9497A1] leading-relaxed">
              Permanecerá visible en el historial paginado de auditoría y los turnos que ya lo
              aplicaron no se modificarán.
            </p>
          </div>

          <div className="space-y-2">
            <label
              htmlFor="cancel-coupon-reason"
              className="block text-sm font-bold text-[#F2F3F5]"
            >
              Motivo de baja <span className="font-normal text-[#9497A1]">(opcional)</span>
            </label>
            <textarea
              id="cancel-coupon-reason"
              rows={3}
              maxLength={300}
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              disabled={cancelMutation.isPending}
              placeholder="Ej.: Fin anticipado de campaña promocional"
              className="w-full text-base sm:text-sm rounded-xl border border-[#31343E] bg-[#22242B] px-3.5 py-2.5 text-[#F2F3F5] placeholder:text-[#9497A1]/70 focus:border-[#258653] outline-hidden resize-none disabled:opacity-60"
            />
            <div className="flex justify-end text-sm font-mono text-[#9497A1]">
              {reason.length}/300
            </div>
          </div>

          {errorDetail && (
            <div className="bg-red-950/30 border border-red-800/50 rounded-xl p-4 flex items-start gap-2.5 text-red-300">
              <ShieldAlert className="h-5 w-5 text-red-400 shrink-0 mt-0.5" strokeWidth={2} />
              <div className="space-y-1">
                <h4 className="text-sm font-bold uppercase tracking-wider text-red-300">
                  No se pudo completar la baja
                </h4>
                <p className="text-sm leading-relaxed text-red-200">{errorDetail}</p>
              </div>
            </div>
          )}
        </SheetBody>

        <SheetFooter className="justify-between gap-3 border-t border-[#31343E]">
          <button
            type="button"
            onClick={onClose}
            disabled={cancelMutation.isPending}
            className="min-h-[44px] px-5 py-2 text-sm font-bold uppercase tracking-wider text-[#9497A1] hover:text-[#F2F3F5] bg-[#22242B] border border-[#31343E] hover:bg-[#2d3039] rounded-xl transition-colors cursor-pointer disabled:opacity-50"
          >
            Volver
          </button>

          <button
            type="button"
            onClick={() => void handleConfirm()}
            disabled={cancelMutation.isPending}
            className="min-h-[44px] px-6 py-2 text-sm font-bold uppercase tracking-wider text-white bg-red-600 hover:bg-red-700 rounded-xl transition-colors inline-flex items-center justify-center gap-2 cursor-pointer disabled:opacity-50 shadow-md"
          >
            <Ban className="h-4 w-4" strokeWidth={2} />
            <span>{cancelMutation.isPending ? 'Procesando...' : 'Dar de baja'}</span>
          </button>
        </SheetFooter>
      </div>
    </Sheet>
  )
}
