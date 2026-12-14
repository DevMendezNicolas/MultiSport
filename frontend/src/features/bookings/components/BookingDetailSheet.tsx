import React, { useState, useEffect } from 'react'
import { Link } from 'react-router-dom'
import { toast } from 'sonner'
import {
  Calendar,
  CalendarRange,
  Clock,
  DollarSign,
  AlertCircle,
  CheckCircle2,
  ShieldAlert,
  Trash2,
  CreditCard,
  Banknote,
  Building,
  Repeat,
  Send,
  TicketPercent,
  Trophy,
  Wrench,
  X,
} from 'lucide-react'
import {
  Sheet,
  SheetHeader,
  SheetBody,
  SheetFooter,
} from '@/components/ui/sheet'
import { Skeleton } from '@/components/ui/skeleton'
import { NumericInput } from '@/components/ui/numeric-input'
import {
  useBookingDetail,
  useRecordPayment,
  useCancelBooking,
  useRescheduleBooking,
  useUpdateBlock,
  useExtendRecurringSeries,
  useCancelFutureSeries,
  useApplyCouponToBooking,
  extractRecurringConflicts,
} from '../hooks/useBookings'
import {
  useEligibleCoupons,
  useValidateCoupon,
  extractCouponErrorMessage,
  calculateCouponPrice,
  formatDiscountLabel,
  type CouponDiscountType,
  type EligibleCouponDto,
} from '@/features/coupons'
import type { DailyGridCourtItem, RecurringConflictItem } from '../types'
import {
  localToUtcIso,
  utcToLocalParts,
  QUARTER_HOUR_TIME_SLOTS,
  QUARTER_HOUR_END_TIME_SLOTS,
} from '../types/timeline.types'

interface BookingDetailSheetProps {
  bookingId: string | null
  isOpen: boolean
  onClose: () => void
  courts?: DailyGridCourtItem[]
  initialConfirmCancel?: boolean
}

export const BookingDetailSheet: React.FC<BookingDetailSheetProps> = ({
  bookingId,
  isOpen,
  onClose,
  courts = [],
  initialConfirmCancel = false,
}) => {
  const { data: booking, isLoading } = useBookingDetail(bookingId)

  // Estados de cobro de saldo
  const [showPaymentForm, setShowPaymentForm] = useState(false)
  const [paymentAmount, setPaymentAmount] = useState<number>(0)
  const [cashReceived, setCashReceived] = useState<number>(0)
  const [paymentMethod, setPaymentMethod] = useState<'cash' | 'transfer' | 'card' | 'mercadopago'>('cash')

  // Estados de cancelación
  const [showCancelDialog, setShowCancelDialog] = useState(false)
  const [cancelScope, setCancelScope] = useState<'single' | 'future'>('single')
  const [cancelReason, setCancelReason] = useState('')
  const [refundDeposit, setRefundDeposit] = useState(false)
  const [refundMethod, setRefundMethod] = useState<'cash' | 'transfer'>('cash')

  // Estados de extensión de tanda semanal
  const [extendWeeks, setExtendWeeks] = useState<4 | 8 | 12>(4)
  const [extendPrice, setExtendPrice] = useState<number>(0)
  const [extendSkipConflicts, setExtendSkipConflicts] = useState(false)
  const [extendConflicts, setExtendConflicts] = useState<RecurringConflictItem[]>([])

  // Estados de reprogramación de horario (reservas comerciales)
  const [showRescheduleForm, setShowRescheduleForm] = useState(false)
  const [rescheduleCourtId, setRescheduleCourtId] = useState('')
  const [rescheduleDate, setRescheduleDate] = useState('')
  const [rescheduleTime, setRescheduleTime] = useState('18:00')
  const [rescheduleDurationMinutes, setRescheduleDurationMinutes] = useState(60)

  // Estados de edición de bloqueo operativo
  const [showEditBlockForm, setShowEditBlockForm] = useState(false)
  const [editBlockCourtId, setEditBlockCourtId] = useState('')
  const [editBlockStartDate, setEditBlockStartDate] = useState('')
  const [editBlockStartTime, setEditBlockStartTime] = useState('18:00')
  const [editBlockEndDate, setEditBlockEndDate] = useState('')
  const [editBlockEndTime, setEditBlockEndTime] = useState('19:00')
  const [editBlockReason, setEditBlockReason] = useState('')

  // Estados de aplicación individual de cupón sobre turno existente (Q9)
  const [showCouponForm, setShowCouponForm] = useState(false)
  const [couponCodeInput, setCouponCodeInput] = useState('')
  const [previewCoupon, setPreviewCoupon] = useState<{
    code: string
    name: string
    discountType: CouponDiscountType
    discountValue: number
  } | null>(null)
  const [couponError, setCouponError] = useState<string | null>(null)

  const recordPaymentMutation = useRecordPayment()
  const cancelBookingMutation = useCancelBooking()
  const rescheduleBookingMutation = useRescheduleBooking()
  const updateBlockMutation = useUpdateBlock()
  const extendSeriesMutation = useExtendRecurringSeries()
  const cancelFutureSeriesMutation = useCancelFutureSeries()
  const applyCouponMutation = useApplyCouponToBooking()
  const validateCouponMutation = useValidateCoupon()

  const { data: eligibleCoupons = [] } = useEligibleCoupons({
    sportId: booking?.sportId ?? '',
    customerId: booking?.customerId ?? null,
    customerPhone: booking?.customerPhone ?? null,
    enabled: Boolean(isOpen && showCouponForm && booking && !booking.couponId),
  })

  // Sincronizar estado inicial al recibir reserva o bloqueo
  useEffect(() => {
    if (booking) {
      setPaymentAmount(booking.balance > 0 ? booking.balance : 0)
      setCashReceived(booking.balance > 0 ? booking.balance : 0)
      setShowPaymentForm(false)
      setShowCancelDialog(Boolean(initialConfirmCancel))
      setShowRescheduleForm(false)
      setShowEditBlockForm(false)
      setShowCouponForm(false)
      setCouponCodeInput('')
      setPreviewCoupon(null)
      setCouponError(null)
      setCancelScope('single')
      setCancelReason('')
      setRefundDeposit(false)
      setExtendWeeks(4)
      setExtendPrice(booking.seriesInfo?.defaultPrice ?? booking.totalPrice)
      setExtendSkipConflicts(false)
      setExtendConflicts([])

      const start = new Date(booking.startTimeUtc)
      const end = new Date(booking.endTimeUtc)
      const dur = Math.round((end.getTime() - start.getTime()) / 60000)
      setRescheduleDurationMinutes(dur > 0 ? dur : 60)

      const startParts = utcToLocalParts(booking.startTimeUtc)
      const endParts = utcToLocalParts(booking.endTimeUtc)

      setRescheduleCourtId(booking.courtId)
      setRescheduleDate(startParts.dateStr)
      setRescheduleTime(startParts.timeStr)

      setEditBlockCourtId(booking.courtId)
      setEditBlockStartDate(startParts.dateStr)
      setEditBlockStartTime(startParts.timeStr)
      setEditBlockEndDate(endParts.dateStr)
      setEditBlockEndTime(endParts.timeStr)
      setEditBlockReason(booking.notes || 'Mantenimiento')
    }
  }, [booking, initialConfirmCancel])

  useEffect(() => {
    if (isOpen && initialConfirmCancel) {
      setShowCancelDialog(true)
    }
  }, [isOpen, initialConfirmCancel])

  if (!isOpen) return null

  // Cálculo de vuelto para cobro en mostrador
  const changeAmount = Math.max(0, cashReceived - paymentAmount)

  const couponPreviewCalc =
    booking && previewCoupon
      ? calculateCouponPrice(
          booking.totalPrice,
          previewCoupon.discountType,
          previewCoupon.discountValue
        )
      : null
  const isPreviewNegative = couponPreviewCalc !== null && !couponPreviewCalc.isValidNonNegative
  const isPreviewBelowDeposit =
    booking !== undefined &&
    couponPreviewCalc !== null &&
    couponPreviewCalc.isValidNonNegative &&
    couponPreviewCalc.finalPrice < booking.depositAmount

  const handleSelectEligibleForExisting = (coupon: EligibleCouponDto | null) => {
    setCouponError(null)
    if (!coupon) {
      setPreviewCoupon(null)
      setCouponCodeInput('')
      return
    }
    setPreviewCoupon({
      code: coupon.code,
      name: coupon.name,
      discountType: coupon.discountType,
      discountValue: coupon.discountValue,
    })
    setCouponCodeInput(coupon.code)
  }

  const handleValidateExistingCoupon = async () => {
    if (!booking) return
    const code = couponCodeInput.trim().toUpperCase()
    if (!code) {
      setCouponError('Ingresá un código de cupón.')
      return
    }
    setCouponError(null)
    try {
      const res = await validateCouponMutation.mutateAsync({
        code,
        sportId: booking.sportId,
        basePriceAfterQuickDiscount: booking.totalPrice,
        customerId: booking.customerId ?? null,
        customerPhone: booking.customerPhone,
      })
      setPreviewCoupon({
        code: res.code,
        name: res.name,
        discountType: res.discountType,
        discountValue: res.discountValue,
      })
      setCouponCodeInput(res.code)
    } catch (err) {
      setPreviewCoupon(null)
      setCouponError(extractCouponErrorMessage(err, 'El cupón ingresado no es aplicable a este turno.'))
    }
  }

  const handleConfirmApplyCoupon = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!booking) return
    const codeToApply = (previewCoupon?.code ?? couponCodeInput).trim().toUpperCase()
    if (!codeToApply) {
      setCouponError('Seleccioná un cupón o ingresá un código válido.')
      return
    }
    if (isPreviewNegative) {
      setCouponError('El descuento del cupón supera el valor del turno y no puede dejar monto negativo.')
      return
    }
    if (isPreviewBelowDeposit) {
      setCouponError('El nuevo total quedaría por debajo de lo ya abonado.')
      return
    }

    setCouponError(null)
    try {
      await applyCouponMutation.mutateAsync({
        id: booking.id,
        payload: { couponCode: codeToApply },
      })
      setShowCouponForm(false)
      setPreviewCoupon(null)
      setCouponCodeInput('')
    } catch (err) {
      setCouponError(extractCouponErrorMessage(err, 'No se pudo aplicar el cupón al turno.'))
    }
  }

  const handleRecordPayment = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!booking || paymentAmount <= 0) return

    await recordPaymentMutation.mutateAsync({
      id: booking.id,
      payload: {
        amount: paymentAmount,
        paymentMethod,
        paymentType: paymentAmount >= booking.balance ? 'full' : 'partial',
      },
    })

    setShowPaymentForm(false)
  }

  const handleConfirmReschedule = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!booking || !rescheduleDate || !rescheduleTime) return

    const newStartIso = localToUtcIso(rescheduleDate, rescheduleTime)
    const newEndIso = new Date(
      new Date(newStartIso).getTime() + rescheduleDurationMinutes * 60 * 1000
    ).toISOString()

    await rescheduleBookingMutation.mutateAsync({
      id: booking.id,
      payload: {
        courtId: rescheduleCourtId || booking.courtId,
        newStartTimeUtc: newStartIso,
        newEndTimeUtc: newEndIso,
      },
    })

    setShowRescheduleForm(false)
  }

  const handleConfirmUpdateBlock = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!booking || !editBlockStartDate || !editBlockStartTime || !editBlockEndDate || !editBlockEndTime) {
      return
    }

    const startTimeUtc = localToUtcIso(editBlockStartDate, editBlockStartTime)
    const endTimeUtc = localToUtcIso(editBlockEndDate, editBlockEndTime)

    if (new Date(endTimeUtc).getTime() <= new Date(startTimeUtc).getTime()) {
      toast.error('La fecha y hora de finalización del bloqueo deben ser posteriores al inicio.')
      return
    }

    if (!editBlockReason.trim()) {
      toast.error('Ingrese el motivo del bloqueo operativo.')
      return
    }

    await updateBlockMutation.mutateAsync({
      id: booking.id,
      payload: {
        courtId: editBlockCourtId || booking.courtId,
        startTimeUtc,
        endTimeUtc,
        reason: editBlockReason.trim(),
      },
    })

    setShowEditBlockForm(false)
  }

  const handleExtendSeries = async () => {
    if (!booking?.seriesInfo) return
    setExtendConflicts([])
    try {
      await extendSeriesMutation.mutateAsync({
        groupId: booking.seriesInfo.groupId,
        payload: {
          weeks: extendWeeks,
          pricePerBooking: extendPrice > 0 ? extendPrice : null,
          skipConflicts: extendSkipConflicts,
        },
      })
    } catch (error) {
      const conflicts = extractRecurringConflicts(error)
      if (conflicts.length > 0) {
        setExtendConflicts(conflicts)
      }
    }
  }

  const handleConfirmCancel = async () => {
    if (!booking) return

    const isBlocked = booking.status === 'blocked'
    const reasonText =
      cancelReason.trim() ||
      (isBlocked ? 'Bloqueo levantado por el administrador' : 'Cancelado por el administrador')

    if (!isBlocked && cancelScope === 'future' && booking.seriesInfo) {
      await cancelFutureSeriesMutation.mutateAsync({
        groupId: booking.seriesInfo.groupId,
        payload: {
          fromStartTimeUtc: booking.startTimeUtc,
          reason: reasonText,
          refundDeposits: refundDeposit,
          refundMethod: refundDeposit ? refundMethod : null,
        },
      })
    } else {
      await cancelBookingMutation.mutateAsync({
        id: booking.id,
        payload: {
          reason: reasonText,
          refundDeposit: isBlocked ? false : refundDeposit,
          refundMethod: !isBlocked && refundDeposit ? refundMethod : null,
        },
      })
    }

    setShowCancelDialog(false)
    onClose()
  }

  const formatDateTime = (isoString: string) => {
    const parts = utcToLocalParts(isoString)
    const [y, m, d] = parts.dateStr.split('-').map(Number)
    const localDateObj = new Date(Date.UTC(y, m - 1, d, 12, 0, 0))
    const date = localDateObj.toLocaleDateString('es-AR', {
      weekday: 'short',
      day: 'numeric',
      month: 'short',
      timeZone: 'UTC',
    })
    return { time: parts.timeStr, date, dateStr: parts.dateStr }
  }

  // Generar URL preformateada de WhatsApp
  const cleanPhone = booking?.customerPhone?.replace(/[^0-9]/g, '') || ''
  const waMessage = booking
    ? encodeURIComponent(
      `Hola ${booking.customerName}, te recordamos tu turno de ${booking.sportName} en ${booking.courtName} (${formatDateTime(booking.startTimeUtc).time} a ${formatDateTime(booking.endTimeUtc).time} hs). Saldo pendiente: $${booking.balance.toLocaleString('es-AR')}.`
    )
    : ''

  // Iniciales del cliente para el avatar
  const initials = booking?.customerName
    ? booking.customerName
      .split(' ')
      .map((n) => n[0])
      .join('')
      .substring(0, 2)
      .toUpperCase()
    : 'TK'

  const isBlocked = booking?.status === 'blocked'
  const isTournamentMatch = Boolean(booking?.tournamentMatchId)
  const isEvent = Boolean(booking?.eventId)

  return (
    <>
      <Sheet isOpen={isOpen} onClose={onClose} side="right">
        <SheetHeader onClose={onClose}>
          <div className="flex items-center gap-3">
            <div className="h-10 w-10 rounded-xl bg-[#22242B] border border-[#31343E] flex items-center justify-center text-[#D46211]">
              {isBlocked ? (
                <Wrench className="h-5 w-5" strokeWidth={1.75} />
              ) : (
                <Calendar className="h-5 w-5" strokeWidth={1.75} />
              )}
            </div>
            <div>
              <h2 className="text-lg font-headline font-bold text-[#F2F3F5] leading-tight">
                {isBlocked ? 'Gestión de Bloqueo Operativo' : 'Detalle y Operaciones del Turno'}
              </h2>
              {booking && (
                <p className="text-lg font-medium text-[#9497A1] mt-0.5">
                  {booking.courtName} {isBlocked ? '· Bloqueo Técnico' : `· ${booking.sportName}`}
                </p>
              )}
            </div>
          </div>
        </SheetHeader>

        <SheetBody className="space-y-5 bg-[#17181C]">
          {isLoading || !booking ? (
            <div className="space-y-4 pt-2">
              <Skeleton className="h-14 w-full rounded-xl bg-[#22242B]" />
              <Skeleton className="h-28 w-full rounded-xl bg-[#22242B]" />
              <Skeleton className="h-40 w-full rounded-xl bg-[#22242B]" />
            </div>
          ) : (
            <>
              {isEvent && booking.eventId && (
                <div className="p-3.5 rounded-xl bg-[#164734]/50 border border-[#4ADE80]/50 flex items-center justify-between gap-3">
                  <div className="flex items-center gap-2.5 min-w-0">
                    <CalendarRange className="h-4 w-4 text-[#4ADE80] shrink-0" strokeWidth={2} />
                    <div className="min-w-0">
                      <p className="text-sm font-bold text-white truncate">
                        {booking.eventTitle || booking.customerName}
                      </p>
                      <p className="text-sm text-[#A7B9A5]">
                        Reserva vinculada a un Evento Especial. Horarios, canchas, pagos y cancelación se gestionan desde Eventos.
                      </p>
                    </div>
                  </div>
                  <Link
                    to={`/admin/events/${booking.eventId}`}
                    onClick={onClose}
                    className="min-h-[38px] px-3 rounded-lg bg-[#258653] hover:bg-[#1E6E44] text-white text-sm font-bold inline-flex items-center shrink-0"
                  >
                    Ver evento
                  </Link>
                </div>
              )}

              {isTournamentMatch && booking.tournamentId && (
                <div className="p-3.5 rounded-xl bg-[#164734]/40 border border-[#258653] flex items-center justify-between gap-3">
                  <div className="flex items-center gap-2.5 min-w-0">
                    <Trophy className="h-4 w-4 text-[#4ADE80] shrink-0" strokeWidth={2} />
                    <div className="min-w-0">
                      <p className="text-sm font-bold text-white truncate">
                        {booking.tournamentName || 'Partido de Torneo'}
                      </p>
                      <p className="text-sm text-[#A7B9A5]">
                        Podés reprogramar en canchas compatibles; la cancelación se gestiona desde el fixture.
                      </p>
                    </div>
                  </div>
                  <Link
                    to={`/admin/tournaments/${booking.tournamentId}?tab=fixture`}
                    onClick={onClose}
                    className="min-h-[38px] px-3 rounded-lg bg-[#258653] hover:bg-[#1E6E44] text-white text-sm font-bold inline-flex items-center shrink-0"
                  >
                    Ver torneo
                  </Link>
                </div>
              )}

              {/* Tarjeta de Horario y Estado */}
              <div className="p-4 rounded-xl bg-[#22242B] border border-[#31343E] space-y-3">
                <div className="flex items-center justify-between">
                  <div className="flex items-center gap-2">
                    {booking.status === 'confirmed' && (
                      <span className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-md text-sm font-bold bg-[#327357]/20 text-[#327357] border border-[#327357]/40">
                        <CheckCircle2 className="h-3.5 w-3.5" strokeWidth={2} />
                        Confirmado
                      </span>
                    )}
                    {booking.status === 'pending' && (
                      <span className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-md text-sm font-bold bg-[#D46211]/20 text-[#D46211] border border-[#D46211]/40">
                        <AlertCircle className="h-3.5 w-3.5" strokeWidth={2} />
                        Pendiente de Pago
                      </span>
                    )}
                    {booking.status === 'blocked' && (
                      <span className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-md text-sm font-bold bg-[#17181C] text-[#D46211] border border-[#D46211]/40">
                        <ShieldAlert className="h-3.5 w-3.5" strokeWidth={2} />
                        Bloqueo Operativo
                      </span>
                    )}
                    {booking.status === 'cancelled' && (
                      <span className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-md text-sm font-bold bg-red-950/60 text-red-400 border border-red-500/30">
                        Cancelado
                      </span>
                    )}
                    {booking.isRecurring && (
                      <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-md text-sm font-bold bg-[#31343E] text-[#F2F3F5]">
                        <Repeat className="h-3 w-3 text-[#258653]" strokeWidth={2} />
                        {booking.seriesInfo && booking.seriesInfo.position > 0
                          ? `Turno Fijo ${booking.seriesInfo.position}/${booking.seriesInfo.activeTotal}`
                          : 'Turno Fijo'}
                      </span>
                    )}
                    {booking.seriesInfo?.isLastInSeries && booking.status !== 'cancelled' && (
                      <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-md text-sm font-bold bg-[#D46211]/25 text-[#F59E0B] border border-[#D46211]/50">
                        <AlertCircle className="h-3 w-3" strokeWidth={2} />
                        Último turno
                      </span>
                    )}
                  </div>
                </div>

                <div className="flex flex-wrap items-center gap-2 text-sm font-semibold text-[#F2F3F5]">
                  <Clock className="h-4 w-4 text-[#D46211] shrink-0" strokeWidth={1.75} />
                  {formatDateTime(booking.startTimeUtc).dateStr ===
                    formatDateTime(booking.endTimeUtc).dateStr ? (
                    <>
                      <span>
                        {formatDateTime(booking.startTimeUtc).time} a{' '}
                        {formatDateTime(booking.endTimeUtc).time} hs
                      </span>
                      <span className="text-[#9497A1]">·</span>
                      <span className="capitalize text-[#9497A1]">
                        {formatDateTime(booking.startTimeUtc).date}
                      </span>
                    </>
                  ) : (
                    <span>
                      {formatDateTime(booking.startTimeUtc).date}{' '}
                      {formatDateTime(booking.startTimeUtc).time} hs a{' '}
                      {formatDateTime(booking.endTimeUtc).date}{' '}
                      {formatDateTime(booking.endTimeUtc).time} hs
                    </span>
                  )}
                </div>

                {isBlocked && (
                  <div className="pt-2 border-t border-[#31343E] text-sm text-[#F2F3F5]">
                    <span className="text-[#9497A1] font-semibold">Motivo registrado: </span>
                    <span className="font-bold">{booking.notes || 'Mantenimiento'}</span>
                  </div>
                )}

                {/* Información y Extensión de Tanda Semanal */}
                {!isBlocked && booking.seriesInfo && (
                  <div className="pt-3 border-t border-[#31343E] space-y-3">
                    <div className="flex items-center justify-between gap-2 text-sm">
                      <span className="text-[#9497A1] font-semibold">
                        Patrón base: {['Domingo', 'Lunes', 'Martes', 'Miércoles', 'Jueves', 'Viernes', 'Sábado'][booking.seriesInfo.dayOfWeek]}{' '}
                        {booking.seriesInfo.startTime} a {booking.seriesInfo.endTime} hs · {booking.seriesInfo.originalCourtName}
                      </span>
                      {booking.seriesInfo.position > 0 && (
                        <span className="font-mono font-bold text-[#F2F3F5] shrink-0">
                          {booking.seriesInfo.position}/{booking.seriesInfo.activeTotal}
                        </span>
                      )}
                    </div>

                    {booking.seriesInfo.isLastInSeries && booking.status !== 'cancelled' && (
                      <div className="rounded-xl border border-[#D46211]/50 bg-[#D46211]/10 p-3.5 space-y-3">
                        <div className="flex items-start gap-2">
                          <AlertCircle className="h-4 w-4 text-[#D46211] shrink-0 mt-0.5" strokeWidth={2} />
                          <div className="text-sm space-y-0.5">
                            <p className="font-bold text-[#F2F3F5]">
                              Último turno vigente de esta tanda semanal
                            </p>
                            <p className="text-[#9497A1]">
                              Podés extender la tanda generando 4, 8 o 12 semanas consecutivas sobre el horario original.
                            </p>
                          </div>
                        </div>

                        <div className="grid grid-cols-3 gap-2">
                          {([4, 8, 12] as const).map((weeks) => (
                            <button
                              key={`extend-${weeks}`}
                              type="button"
                              onClick={() => {
                                setExtendWeeks(weeks)
                                setExtendConflicts([])
                              }}
                              className={`min-h-[44px] rounded-xl border text-sm font-bold transition-colors cursor-pointer ${
                                extendWeeks === weeks
                                  ? 'bg-[#258653] border-[#258653] text-white'
                                  : 'bg-[#17181C] border-[#31343E] text-[#9497A1] hover:text-white'
                              }`}
                            >
                              +{weeks} semanas
                            </button>
                          ))}
                        </div>

                        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2">
                          <label className="text-sm text-[#9497A1] font-medium">
                            Tarifa por turno (ARS):
                          </label>
                          <div className="relative sm:w-40">
                            <span className="absolute left-2.5 top-2.5 text-sm font-bold text-[#9497A1]">$</span>
                            <NumericInput
                              min={1}
                              value={extendPrice}
                              onChange={(val) => setExtendPrice(val)}
                              className="w-full min-h-[40px] pl-6 pr-3 py-1.5 rounded-lg bg-[#17181C] border border-[#31343E] text-base sm:text-sm font-mono font-bold text-[#F2F3F5] focus:border-[#258653] outline-none"
                            />
                          </div>
                        </div>

                        <label className="flex items-start gap-2 text-sm text-[#F2F3F5] cursor-pointer">
                          <input
                            type="checkbox"
                            checked={extendSkipConflicts}
                            onChange={(e) => setExtendSkipConflicts(e.target.checked)}
                            className="h-4 w-4 mt-0.5 text-[#258653] rounded border-[#31343E] bg-[#17181C] cursor-pointer"
                          />
                          <span>Omitir fechas ocupadas y crear las disponibles</span>
                        </label>

                        {extendConflicts.length > 0 && (
                          <div className="rounded-lg border border-red-500/40 bg-red-950/30 p-2.5 space-y-1 text-sm text-red-200">
                            <p className="font-bold text-red-300">
                              Fechas con conflicto ({extendConflicts.length}):
                            </p>
                            {extendConflicts.map((c) => (
                              <p key={`ext-conf-${c.date}-${c.startTime}`}>
                                <strong className="text-white">{c.date}</strong> ({c.startTime}-{c.endTime} hs): {c.reason}
                              </p>
                            ))}
                          </div>
                        )}

                        <button
                          type="button"
                          disabled={extendSeriesMutation.isPending}
                          onClick={() => void handleExtendSeries()}
                          className="w-full min-h-[44px] px-4 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-sm font-bold inline-flex items-center justify-center gap-2 transition-colors cursor-pointer disabled:opacity-50"
                        >
                          <Repeat className="h-4 w-4" strokeWidth={2} />
                          <span>
                            {extendSeriesMutation.isPending
                              ? 'Generando extensión...'
                              : `Extender tanda (+${extendWeeks} semanas)`}
                          </span>
                        </button>
                      </div>
                    )}
                  </div>
                )}

                {/* Formulario de Edición de Bloqueo Operativo */}
                {booking.status === 'blocked' && (
                  <div className="pt-2 border-t border-[#31343E]">
                    {!showEditBlockForm ? (
                      <button
                        type="button"
                        onClick={() => setShowEditBlockForm(true)}
                        className="px-3 py-1.5 rounded-lg border border-[#31343E] bg-[#17181C] hover:bg-[#292A2E] text-sm font-bold text-[#F2F3F5] inline-flex items-center gap-1.5 transition-colors cursor-pointer"
                      >
                        <Wrench className="h-3.5 w-3.5 text-[#D46211]" strokeWidth={1.75} />
                        <span>Editar Bloqueo Operativo</span>
                      </button>
                    ) : (
                      <form
                        onSubmit={handleConfirmUpdateBlock}
                        className="p-3 bg-[#17181C] border border-[#31343E] rounded-xl space-y-3"
                      >
                        <span className="text-sm font-mono font-bold text-[#D46211] uppercase block">
                          Modificar Rango y Motivo del Bloqueo
                        </span>

                        {courts.length > 0 && (
                          <div>
                            <label className="text-sm font-bold text-[#9497A1] block mb-1">
                              Cancha
                            </label>
                            <select
                              value={editBlockCourtId}
                              onChange={(e) => setEditBlockCourtId(e.target.value)}
                              className="w-full text-base sm:text-sm font-semibold p-2 bg-[#22242B] border border-[#31343E] text-[#F2F3F5] rounded-lg outline-none focus:border-[#D46211] cursor-pointer"
                            >
                              {courts.map((c) => (
                                <option
                                  key={c.courtId}
                                  value={c.courtId}
                                  className="bg-[#22242B] text-[#F2F3F5]"
                                >
                                  {c.courtName}
                                </option>
                              ))}
                            </select>
                          </div>
                        )}

                        <div className="grid grid-cols-2 gap-2">
                          <div>
                            <label className="text-sm font-bold text-[#9497A1] block mb-1">
                              Fecha Inicio
                            </label>
                            <input
                              type="date"
                              required
                              value={editBlockStartDate}
                              onChange={(e) => {
                                const nextDate = e.target.value
                                setEditBlockStartDate(nextDate)
                                if (editBlockEndDate < nextDate) {
                                  setEditBlockEndDate(nextDate)
                                }
                              }}
                              className="w-full text-base sm:text-sm font-semibold p-2 bg-[#22242B] border border-[#31343E] text-[#F2F3F5] rounded-lg outline-none focus:border-[#D46211]"
                            />
                          </div>
                          <div>
                            <label className="text-sm font-bold text-[#9497A1] block mb-1">
                              Hora Inicio
                            </label>
                            <select
                              value={editBlockStartTime}
                              onChange={(e) => setEditBlockStartTime(e.target.value)}
                              className="w-full text-base sm:text-sm font-semibold p-2 bg-[#22242B] border border-[#31343E] text-[#F2F3F5] rounded-lg outline-none focus:border-[#D46211] cursor-pointer"
                            >
                              {QUARTER_HOUR_TIME_SLOTS.map((t) => (
                                <option
                                  key={`edit-block-start-${t}`}
                                  value={t}
                                  className="bg-[#22242B] text-[#F2F3F5]"
                                >
                                  {t} hs
                                </option>
                              ))}
                            </select>
                          </div>
                        </div>

                        <div className="grid grid-cols-2 gap-2">
                          <div>
                            <label className="text-sm font-bold text-[#9497A1] block mb-1">
                              Fecha Fin
                            </label>
                            <input
                              type="date"
                              required
                              min={editBlockStartDate}
                              value={editBlockEndDate}
                              onChange={(e) => setEditBlockEndDate(e.target.value)}
                              className="w-full text-base sm:text-sm font-semibold p-2 bg-[#22242B] border border-[#31343E] text-[#F2F3F5] rounded-lg outline-none focus:border-[#D46211]"
                            />
                          </div>
                          <div>
                            <label className="text-sm font-bold text-[#9497A1] block mb-1">
                              Hora Fin
                            </label>
                            <select
                              value={editBlockEndTime}
                              onChange={(e) => setEditBlockEndTime(e.target.value)}
                              className="w-full text-base sm:text-sm font-semibold p-2 bg-[#22242B] border border-[#31343E] text-[#F2F3F5] rounded-lg outline-none focus:border-[#D46211] cursor-pointer"
                            >
                              {QUARTER_HOUR_END_TIME_SLOTS.map((t) => (
                                <option
                                  key={`edit-block-end-${t}`}
                                  value={t}
                                  className="bg-[#22242B] text-[#F2F3F5]"
                                >
                                  {t === '24:00' ? '24:00 (Medianoche)' : `${t} hs`}
                                </option>
                              ))}
                            </select>
                          </div>
                        </div>

                        <div>
                          <label className="text-sm font-bold text-[#9497A1] block mb-1">
                            Motivo del Bloqueo
                          </label>
                          <input
                            type="text"
                            required
                            value={editBlockReason}
                            onChange={(e) => setEditBlockReason(e.target.value)}
                            placeholder="Ej: Mantenimiento de red, Iluminación"
                            className="w-full text-base sm:text-sm font-semibold p-2 bg-[#22242B] border border-[#31343E] text-[#F2F3F5] rounded-lg outline-none focus:border-[#D46211]"
                          />
                        </div>

                        <div className="flex items-center justify-end gap-2 pt-1">
                          <button
                            type="button"
                            onClick={() => setShowEditBlockForm(false)}
                            className="px-3 py-1.5 text-sm text-[#9497A1] hover:text-white transition-colors cursor-pointer"
                          >
                            Cancelar
                          </button>
                          <button
                            type="submit"
                            disabled={updateBlockMutation.isPending}
                            className="px-3.5 py-1.5 rounded-lg bg-[#D46211] hover:bg-[#E37A24] text-white text-sm font-bold uppercase tracking-wider transition-colors disabled:opacity-50 cursor-pointer shadow-sm"
                          >
                            {updateBlockMutation.isPending ? 'Guardando...' : 'Guardar Cambios'}
                          </button>
                        </div>
                      </form>
                    )}
                  </div>
                )}

                {/* Formulario de Reprogramación Rápida (solo reservas comerciales) */}
                {booking.status !== 'cancelled' && booking.status !== 'blocked' && !isEvent && (
                  <div className="pt-2 border-t border-[#31343E]">
                    {!showRescheduleForm ? (
                      <button
                        type="button"
                        onClick={() => setShowRescheduleForm(true)}
                        className="flex items-center justify-center gap-1 bg-[#327357] hover:bg-[#285E46] text-white py-2.5 rounded-lg text-sm font-bold uppercase transition-colors shadow-sm w-full"
                      >
                        <Calendar className="h-3.5 w-4.5 text-[#D46211]" strokeWidth={1.75} />
                        <span>Reprogramar Horario Manualmente</span>
                      </button>
                    ) : (
                      <form
                        onSubmit={handleConfirmReschedule}
                        className="p-3 bg-[#17181C] border border-[#31343E] rounded-xl space-y-3"
                      >
                        <span className="text-sm font-mono font-bold text-[#D46211] uppercase block">
                          Nueva Fecha y Horario
                        </span>
                        {courts.length > 0 && (
                          <div>
                            <label className="text-sm font-bold text-[#9497A1] block mb-1">
                              Cancha
                            </label>
                            <select
                              value={rescheduleCourtId}
                              onChange={(e) => setRescheduleCourtId(e.target.value)}
                              className="w-full text-base sm:text-sm font-semibold p-2 bg-[#22242B] border border-[#31343E] text-[#F2F3F5] rounded-lg outline-none focus:border-[#D46211] cursor-pointer"
                            >
                              {courts.map((c) => (
                                <option
                                  key={c.courtId}
                                  value={c.courtId}
                                  className="bg-[#22242B] text-[#F2F3F5]"
                                >
                                  {c.courtName}
                                </option>
                              ))}
                            </select>
                          </div>
                        )}
                        <div className="grid grid-cols-2 gap-2">
                          <div>
                            <label className="text-sm font-bold text-[#9497A1] block mb-1">Fecha</label>
                            <input
                              type="date"
                              required
                              value={rescheduleDate}
                              onChange={(e) => setRescheduleDate(e.target.value)}
                              className="w-full text-base sm:text-sm font-semibold p-2 bg-[#22242B] border border-[#31343E] text-[#F2F3F5] rounded-lg outline-none focus:border-[#D46211]"
                            />
                          </div>
                          <div>
                            <label className="text-sm font-bold text-[#9497A1] block mb-1">Hora Inicio</label>
                            <select
                              value={rescheduleTime}
                              onChange={(e) => setRescheduleTime(e.target.value)}
                              className="w-full text-base sm:text-sm font-semibold p-2 bg-[#22242B] border border-[#31343E] text-[#F2F3F5] rounded-lg outline-none focus:border-[#D46211] cursor-pointer"
                            >
                              {QUARTER_HOUR_TIME_SLOTS.map((t) => (
                                <option
                                  key={`resched-${t}`}
                                  value={t}
                                  className="bg-[#22242B] text-[#F2F3F5]"
                                >
                                  {t} hs
                                </option>
                              ))}
                            </select>
                          </div>
                        </div>
                        <div className="flex items-center justify-end gap-2 pt-1">
                          <button
                            type="button"
                            onClick={() => setShowRescheduleForm(false)}
                            className="px-3 py-1.5 text-sm text-[#9497A1] hover:text-white transition-colors cursor-pointer"
                          >
                            Cancelar
                          </button>
                          <button
                            type="submit"
                            disabled={rescheduleBookingMutation.isPending}
                            className="px-3.5 py-1.5 rounded-lg bg-[#D46211] hover:bg-[#E37A24] text-white text-sm font-bold uppercase tracking-wider transition-colors disabled:opacity-50 cursor-pointer shadow-sm"
                          >
                            {rescheduleBookingMutation.isPending ? 'Reprogramando...' : 'Confirmar'}
                          </button>
                        </div>
                      </form>
                    )}
                  </div>
                )}
              </div>

              {/* Ficha del Titular / Jugador con WhatsApp Directo */}
              {booking.status !== 'blocked' && (
                <div className="p-4 rounded-xl bg-[#22242B] border border-[#31343E] space-y-3">
                  <div className="flex items-start justify-between">
                    <div className="flex items-center gap-3">
                      <div className="w-11 h-11 rounded-xl bg-[#D46211] text-white flex items-center justify-center font-headline font-black text-sm shadow-sm">
                        {initials}
                      </div>
                      <div className="flex flex-col">
                        <span className="font-headline text-base font-bold text-[#F2F3F5]">
                          {booking.customerName}
                        </span>
                      </div>
                    </div>
                  </div>

                  {/* Acciones de Contacto Rápido */}
                  <div className="grid grid-cols-1 gap-2 pt-2">
                    <a
                      href={`https://wa.me/549${cleanPhone}?text=${waMessage}`}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="flex items-center justify-center gap-1 bg-[#327357] hover:bg-[#285E46] text-white py-2.5 rounded-lg text-sm font-bold uppercase transition-colors shadow-sm w-full"
                    >
                      <Send className="h-3.5 w-3.5" strokeWidth={2} />
                      <span>Avisar Saldo</span>
                    </a>
                  </div>

                  {booking.notes && (
                    <div className="mt-2 pt-2 border-t border-[#31343E] text-sm text-[#9497A1]">
                      <span className="font-bold text-[#F2F3F5]">Nota: </span>
                      {booking.notes}
                    </div>
                  )}
                </div>
              )}

              {/* Módulo Financiero & Cobro en Mostrador con Vuelto */}
              {booking.status !== 'blocked' && !isEvent && (
                <div className="p-4 rounded-xl bg-[#22242B] border border-[#31343E] space-y-3">
                  <div className="flex items-center justify-between">
                    <span className="text-sm font-headline font-bold text-[#9497A1] uppercase tracking-wider">
                      Desglose de Caja & Pagos
                    </span>
                    <span className="text-[14px] font-bold text-[#327357] font-bold">
                      ARS ($)
                    </span>
                  </div>

                  <div className="grid grid-cols-3 gap-2 text-center bg-[#17181C] p-2.5 rounded-lg border border-[#31343E]/60">
                    <div className="flex flex-col">
                      <span className="text-[14px] text-[#9497A1]">Total</span>
                      <span className="text-sm font-headline font-bold text-[#F2F3F5]">
                        ${booking.totalPrice.toLocaleString('es-AR')}
                      </span>
                    </div>

                    <div className="flex flex-col">
                      <span className="text-[14px] text-[#9497A1]">Seña</span>
                      <span className="text-sm font-headline font-bold text-[#327357]">
                        ${booking.depositAmount.toLocaleString('es-AR')}
                      </span>
                    </div>

                    <div className="flex flex-col">
                      <span className="text-[14px] text-[#9497A1]">Saldo</span>
                      <span
                        className={`text-sm font-headline font-extrabold ${booking.balance > 0 ? 'text-[#D46211]' : 'text-[#9497A1]'
                          }`}
                      >
                        ${booking.balance.toLocaleString('es-AR')}
                      </span>
                    </div>
                  </div>

                  {/* Resumen de cupón o descuento aplicado */}
                  {(booking.couponCodeSnapshot || booking.quickDiscountPercent) && (
                    <div className="p-3 rounded-lg bg-[#17181C] border border-[#258653]/40 space-y-1 text-sm">
                      {booking.originalPrice != null && (
                        <div className="flex items-center justify-between text-[#9497A1]">
                          <span>Tarifa original</span>
                          <span className="font-mono line-through">
                            ${booking.originalPrice.toLocaleString('es-AR')}
                          </span>
                        </div>
                      )}
                      {booking.quickDiscountPercent != null && (
                        <div className="flex items-center justify-between text-[#9497A1]">
                          <span>Descuento rápido</span>
                          <span className="font-mono font-bold text-[#4ADE80]">
                            -{booking.quickDiscountPercent}%
                          </span>
                        </div>
                      )}
                      {booking.couponCodeSnapshot && (
                        <div className="flex items-center justify-between text-[#F2F3F5]">
                          <span className="inline-flex items-center gap-1.5 font-semibold">
                            <TicketPercent className="h-4 w-4 text-[#258653]" strokeWidth={2} />
                            Cupón {booking.couponCodeSnapshot}
                          </span>
                          <span className="font-mono font-bold text-[#4ADE80]">
                            -${(booking.couponDiscountAmount ?? 0).toLocaleString('es-AR')}
                          </span>
                        </div>
                      )}
                    </div>
                  )}

                  {/* Aplicar Cupón individualmente a este turno (Q9) */}
                  {booking.status !== 'cancelled' &&
                    booking.status !== 'expired' &&
                    !isTournamentMatch &&
                    !booking.couponId && (
                      <div className="pt-1">
                        {!showCouponForm ? (
                          <button
                            type="button"
                            onClick={() => setShowCouponForm(true)}
                            className="w-full min-h-[44px] py-2 px-4 rounded-lg text-sm font-bold text-[#F2F3F5] bg-[#17181C] hover:bg-[#292B34] border border-[#31343E] hover:border-[#258653] transition-colors cursor-pointer flex items-center justify-center gap-2"
                          >
                            <TicketPercent className="h-4 w-4 text-[#258653]" strokeWidth={2} />
                            <span>Aplicar Cupón de Descuento</span>
                          </button>
                        ) : (
                          <form
                            onSubmit={handleConfirmApplyCoupon}
                            className="p-3.5 rounded-xl bg-[#17181C] border border-[#31343E] space-y-3"
                          >
                            <div className="flex items-center justify-between">
                              <span className="text-sm font-bold text-[#F2F3F5] inline-flex items-center gap-1.5">
                                <TicketPercent className="h-4 w-4 text-[#258653]" strokeWidth={2} />
                                Aplicar Cupón al Turno
                              </span>
                              <button
                                type="button"
                                onClick={() => {
                                  setShowCouponForm(false)
                                  setPreviewCoupon(null)
                                  setCouponCodeInput('')
                                  setCouponError(null)
                                }}
                                className="text-sm text-[#9497A1] hover:text-white inline-flex items-center gap-1 cursor-pointer"
                              >
                                <X className="h-4 w-4" strokeWidth={2} />
                                <span>Cerrar</span>
                              </button>
                            </div>

                            {eligibleCoupons.length > 0 && (
                              <select
                                value={
                                  eligibleCoupons.find((c) => c.code === previewCoupon?.code)
                                    ?.id ?? ''
                                }
                                onChange={(e) => {
                                  const found =
                                    eligibleCoupons.find((c) => c.id === e.target.value) ?? null
                                  handleSelectEligibleForExisting(found)
                                }}
                                className="w-full min-h-[44px] px-3 py-2 rounded-lg border border-[#31343E] bg-[#22242B] text-base sm:text-sm font-semibold text-[#F2F3F5] outline-none focus:border-[#258653] cursor-pointer"
                              >
                                <option value="" className="bg-[#22242B] text-[#9497A1]">
                                  Elegir cupón vigente ({eligibleCoupons.length})...
                                </option>
                                {eligibleCoupons.map((c) => (
                                  <option
                                    key={c.id}
                                    value={c.id}
                                    className="bg-[#22242B] text-[#F2F3F5]"
                                  >
                                    {c.code} · {c.name} (
                                    {formatDiscountLabel(c.discountType, c.discountValue)})
                                  </option>
                                ))}
                              </select>
                            )}

                            <div className="flex gap-2">
                              <input
                                type="text"
                                maxLength={40}
                                value={couponCodeInput}
                                onChange={(e) => {
                                  setCouponCodeInput(
                                    e.target.value.replace(/[^A-Za-z0-9_-]/g, '').toUpperCase()
                                  )
                                  setPreviewCoupon(null)
                                  setCouponError(null)
                                }}
                                placeholder="Código manual..."
                                className="flex-1 min-h-[44px] px-3 py-2 rounded-lg border border-[#31343E] bg-[#22242B] text-base sm:text-sm font-mono font-bold text-[#F2F3F5] placeholder:text-[#6C707E] placeholder:font-sans placeholder:font-normal outline-none focus:border-[#258653]"
                              />
                              <button
                                type="button"
                                disabled={
                                  validateCouponMutation.isPending || !couponCodeInput.trim()
                                }
                                onClick={handleValidateExistingCoupon}
                                className="min-h-[44px] px-3.5 rounded-lg bg-[#22242B] border border-[#31343E] hover:border-[#258653] text-sm font-bold text-[#F2F3F5] disabled:opacity-50 cursor-pointer shrink-0"
                              >
                                {validateCouponMutation.isPending ? 'Validando...' : 'Validar'}
                              </button>
                            </div>

                            {previewCoupon && couponPreviewCalc && (
                              <div className="p-2.5 rounded-lg bg-[#22242B] border border-[#31343E] space-y-1 text-sm font-mono">
                                <div className="flex justify-between text-[#9497A1]">
                                  <span>Descuento ({previewCoupon.code})</span>
                                  <span className="text-[#4ADE80] font-bold">
                                    -${couponPreviewCalc.discountAmount.toLocaleString('es-AR')}
                                  </span>
                                </div>
                                <div className="flex justify-between text-[#F2F3F5] font-bold">
                                  <span>Nuevo total</span>
                                  <span
                                    className={
                                      isPreviewNegative || isPreviewBelowDeposit
                                        ? 'text-red-400'
                                        : 'text-[#4ADE80]'
                                    }
                                  >
                                    ${couponPreviewCalc.finalPrice.toLocaleString('es-AR')}
                                  </span>
                                </div>
                              </div>
                            )}

                            {(couponError || isPreviewNegative || isPreviewBelowDeposit) && (
                              <div className="p-2.5 rounded-lg bg-red-500/10 border border-red-500/40 text-sm text-red-300 flex items-start gap-2">
                                <AlertCircle
                                  className="h-4 w-4 shrink-0 mt-0.5 text-red-400"
                                  strokeWidth={2}
                                />
                                <span>
                                  {couponError ||
                                    (isPreviewNegative
                                      ? 'El descuento supera el valor del turno y no puede quedar negativo.'
                                      : 'El nuevo total resultaría menor a lo ya abonado en este turno.')}
                                </span>
                              </div>
                            )}

                            <button
                              type="submit"
                              disabled={
                                applyCouponMutation.isPending ||
                                !couponCodeInput.trim() ||
                                isPreviewNegative ||
                                isPreviewBelowDeposit
                              }
                              className="w-full min-h-[44px] py-2 px-4 rounded-lg bg-[#258653] hover:bg-[#1E6E44] text-white text-sm font-bold uppercase tracking-wider transition-colors disabled:opacity-50 cursor-pointer"
                            >
                              {applyCouponMutation.isPending
                                ? 'Aplicando...'
                                : 'Confirmar y Aplicar Cupón'}
                            </button>
                          </form>
                        )}
                      </div>
                    )}

                  {/* Formulario de Cobro en Mostrador */}
                  {booking.status !== 'cancelled' && booking.balance > 0 && isTournamentMatch && booking.tournamentId && (
                    <div className="pt-2">
                      <Link
                        to={`/admin/tournaments/${booking.tournamentId}?tab=cash`}
                        onClick={onClose}
                        className="w-full py-2.5 px-4 rounded-lg text-sm font-bold text-white bg-[#258653] hover:bg-[#1E6E44] transition-colors flex items-center justify-center gap-2 shadow-sm"
                      >
                        <DollarSign className="h-4 w-4" strokeWidth={2} />
                        <span>Gestionar cobro por equipo en Caja del Torneo</span>
                      </Link>
                    </div>
                  )}

                  {booking.status !== 'cancelled' && booking.balance > 0 && !isTournamentMatch && (
                    <div className="pt-2">
                      {!showPaymentForm ? (
                        <button
                          type="button"
                          onClick={() => setShowPaymentForm(true)}
                          className="w-full py-2.5 px-4 rounded-lg text-sm font-bold text-white bg-[#D46211] hover:bg-[#E37A24] transition-colors cursor-pointer flex items-center justify-center gap-2 shadow-sm"
                        >
                          <DollarSign className="h-4 w-4" strokeWidth={2} />
                          <span>Registrar Cobro de Saldo (${booking.balance.toLocaleString('es-AR')})</span>
                        </button>
                      ) : (
                        <form
                          onSubmit={handleRecordPayment}
                          className="p-3.5 rounded-xl bg-[#17181C] border border-[#31343E] space-y-3"
                        >
                          <div className="flex items-center justify-between">
                            <span className="text-sm font-bold text-[#F2F3F5]">
                              Cobro en Mostrador
                            </span>
                            <button
                              type="button"
                              onClick={() => setShowPaymentForm(false)}
                              className="text-sm text-[#9497A1] hover:text-white cursor-pointer"
                            >
                              Cancelar
                            </button>
                          </div>

                          {/* Selector de Método de Pago */}
                          <div className="grid grid-cols-3 gap-2">
                            {[
                              { id: 'cash', label: 'Efectivo', icon: Banknote },
                              { id: 'transfer', label: 'Transferencia', icon: Building },
                              { id: 'mercadopago', label: 'Mercado Pago', icon: CreditCard },
                            ].map((item) => {
                              const Icon = item.icon
                              const isSelected = paymentMethod === item.id
                              return (
                                <button
                                  key={item.id}
                                  type="button"
                                  onClick={() => setPaymentMethod(item.id as typeof paymentMethod)}
                                  className={`flex flex-col items-center gap-1 p-2 rounded-lg text-sm font-semibold cursor-pointer transition-all border ${isSelected
                                    ? 'border-[#D46211] bg-[#D46211] text-white shadow-sm'
                                    : 'border-[#31343E] bg-[#22242B] text-[#9497A1] hover:text-white'
                                    }`}
                                >
                                  <Icon className="h-3.5 w-3.5" strokeWidth={1.75} />
                                  <span className="text-sm truncate">{item.label}</span>
                                </button>
                              )
                            })}
                          </div>

                          {/* Asistente de Cálculo de Vuelto para Efectivo */}
                          {paymentMethod === 'cash' && (
                            <div className="bg-[#22242B] p-2.5 rounded-lg border border-[#31343E] flex items-center justify-between gap-3">
                              <div className="flex flex-col flex-1">
                                <label className="text-sm text-[#9497A1]">Efectivo entregado:</label>
                                <div className="relative mt-0.5">
                                  <span className="absolute left-2.5 top-1.5 font-bold text-[#9497A1] text-sm">$</span>
                                  <NumericInput
                                    min={paymentAmount}
                                    value={cashReceived}
                                    onChange={(val) => setCashReceived(val)}
                                    className="w-full bg-[#17181C] text-[#F2F3F5] pl-6 pr-2 py-1 text-sm font-bold rounded border border-[#31343E] focus:border-[#D46211] outline-none"
                                  />
                                </div>
                              </div>
                              <div className="flex flex-col items-end shrink-0 pl-2">
                                <span className="text-sm text-[#9497A1]">Vuelto a devolver:</span>
                                <span className="font-headline text-base font-extrabold text-[#327357] mt-0.5">
                                  ${changeAmount.toLocaleString('es-AR')}
                                </span>
                              </div>
                            </div>
                          )}

                          <button
                            type="submit"
                            disabled={recordPaymentMutation.isPending}
                            className="w-full py-2.5 rounded-lg text-sm font-bold text-white bg-[#D46211] hover:bg-[#E37A24] transition-colors cursor-pointer disabled:opacity-50 shadow-sm"
                          >
                            {recordPaymentMutation.isPending
                              ? 'Registrando...'
                              : `Confirmar Pago ($${paymentAmount.toLocaleString('es-AR')})`}
                          </button>
                        </form>
                      )}
                    </div>
                  )}
                </div>
              )}

              {/* Sección de Confirmación Destructiva Inline (Zero-Popup Policy: SCRUM-35 & SCRUM-48) */}
              {!isTournamentMatch && !isEvent && booking.status !== 'cancelled' && showCancelDialog && (
                <div className="p-4 rounded-xl bg-red-950/25 border border-red-500/40 space-y-3.5 animate-in fade-in duration-200">
                  <div className="flex items-start gap-2.5">
                    <Trash2 className="h-4 w-4 text-red-400 shrink-0 mt-0.5" strokeWidth={2} />
                    <div className="space-y-1">
                      <h3 className="text-sm font-mono font-bold uppercase tracking-wider text-red-300">
                        {booking.status === 'blocked'
                          ? 'Confirmar Eliminación de Bloqueo Operativo'
                          : 'Confirmar Cancelación de Reserva'}
                      </h3>
                      <p className="text-sm text-[#F2F3F5] leading-relaxed">
                        {booking.status === 'blocked' ? (
                          <>
                            Se levantará el bloqueo operativo en{' '}
                            <strong className="text-white">{booking.courtName}</strong> y la franja horaria quedará disponible inmediatamente.
                          </>
                        ) : (
                          <>
                            Se anulará la reserva de{' '}
                            <strong className="text-white">{booking.customerName}</strong> en{' '}
                            <strong className="text-white">{booking.courtName}</strong> y se liberará el turno.
                          </>
                        )}
                      </p>
                    </div>
                  </div>

                  {booking.status !== 'blocked' && booking.seriesInfo && booking.seriesInfo.futureActiveCount > 1 && (
                    <div className="p-3 rounded-xl bg-[#17181C] border border-[#31343E] space-y-2 text-sm text-[#F2F3F5]">
                      <span className="font-semibold text-[#9497A1] block">Alcance de la cancelación:</span>
                      <label className="flex items-center gap-2 cursor-pointer">
                        <input
                          type="radio"
                          name="cancelScopeInline"
                          checked={cancelScope === 'single'}
                          onChange={() => setCancelScope('single')}
                        />
                        <span>Solo este turno (mantiene el resto de la tanda semanal)</span>
                      </label>
                      <label className="flex items-center gap-2 cursor-pointer text-red-200">
                        <input
                          type="radio"
                          name="cancelScopeInline"
                          checked={cancelScope === 'future'}
                          onChange={() => setCancelScope('future')}
                        />
                        <span>
                          Toda la tanda futura restante ({booking.seriesInfo.futureActiveCount} turnos desde esta fecha)
                        </span>
                      </label>
                    </div>
                  )}

                  {booking.status !== 'blocked' && (booking.depositAmount > 0 || cancelScope === 'future') && (
                    <div className="p-3 rounded-xl bg-[#17181C] border border-[#31343E] text-sm text-[#F2F3F5] space-y-2">
                      <div className="flex items-center gap-2">
                        <input
                          type="checkbox"
                          id="refundDepositInline"
                          checked={refundDeposit}
                          onChange={(e) => setRefundDeposit(e.target.checked)}
                          className="h-4 w-4 text-[#D46211] rounded border-[#31343E] cursor-pointer"
                        />
                        <label htmlFor="refundDepositInline" className="font-semibold cursor-pointer">
                          {cancelScope === 'future'
                            ? 'Reembolsar señas abonadas en los turnos futuros cancelados'
                            : `Reembolsar seña ($${booking.depositAmount.toLocaleString('es-AR')})`}
                        </label>
                      </div>
                      {refundDeposit && (
                        <div className="flex items-center gap-3 pt-1">
                          <span className="text-sm text-[#9497A1]">Método de devolución:</span>
                          <label className="flex items-center gap-1 text-sm cursor-pointer text-[#F2F3F5]">
                            <input
                              type="radio"
                              name="refundMethodInline"
                              checked={refundMethod === 'cash'}
                              onChange={() => setRefundMethod('cash')}
                            />
                            Efectivo
                          </label>
                          <label className="flex items-center gap-1 text-sm cursor-pointer text-[#F2F3F5]">
                            <input
                              type="radio"
                              name="refundMethodInline"
                              checked={refundMethod === 'transfer'}
                              onChange={() => setRefundMethod('transfer')}
                            />
                            Transferencia
                          </label>
                        </div>
                      )}
                    </div>
                  )}

                  <div>
                    <label className="block text-sm font-medium text-[#9497A1] mb-1">
                      {booking.status === 'blocked'
                        ? 'Observación de liberación (opcional):'
                        : 'Motivo de cancelación:'}
                    </label>
                    <input
                      type="text"
                      value={cancelReason}
                      onChange={(e) => setCancelReason(e.target.value)}
                      placeholder={
                        booking.status === 'blocked'
                          ? 'Ej: Mantenimiento finalizado'
                          : 'Ej: Solicitud del cliente, lluvia, etc.'
                      }
                      className="w-full text-base sm:text-sm rounded-lg border border-[#31343E] bg-[#17181C] px-3 py-2 text-[#F2F3F5] focus:border-red-500 outline-none"
                    />
                  </div>

                  <div className="flex items-center justify-end gap-2 pt-1">
                    <button
                      type="button"
                      disabled={cancelBookingMutation.isPending || cancelFutureSeriesMutation.isPending}
                      onClick={() => setShowCancelDialog(false)}
                      className="min-h-[40px] px-3.5 py-1.5 rounded-lg border border-[#31343E] bg-[#22242B] hover:bg-[#292A2E] text-sm font-semibold text-[#F2F3F5] transition-colors cursor-pointer"
                    >
                      Volver
                    </button>
                    <button
                      type="button"
                      disabled={cancelBookingMutation.isPending || cancelFutureSeriesMutation.isPending}
                      onClick={handleConfirmCancel}
                      className="min-h-[40px] px-4 py-1.5 rounded-lg bg-red-600 hover:bg-red-700 text-white text-sm font-bold uppercase tracking-wider transition-colors disabled:opacity-50 cursor-pointer shadow-sm"
                    >
                      {cancelBookingMutation.isPending || cancelFutureSeriesMutation.isPending
                        ? 'Procesando...'
                        : booking.status === 'blocked'
                          ? 'Confirmar Liberación'
                          : cancelScope === 'future'
                            ? 'Cancelar Tanda Futura'
                            : 'Confirmar Cancelación'}
                    </button>
                  </div>
                </div>
              )}
            </>
          )}
        </SheetBody>

        <SheetFooter className="justify-between bg-[#17181C] border-t border-[#31343E]">
          {booking && !isTournamentMatch && !isEvent && booking.status !== 'cancelled' && !showCancelDialog ? (
            <button
              type="button"
              onClick={() => setShowCancelDialog(true)}
              className="min-h-[44px] px-4 py-2 rounded-lg text-sm font-semibold text-red-400 bg-red-950/40 hover:bg-red-900/60 border border-red-500/30 transition-colors flex items-center gap-1.5 cursor-pointer"
            >
              <Trash2 className="h-4 w-4" strokeWidth={1.75} />
              <span>{booking.status === 'blocked' ? 'Levantar Bloqueo' : 'Cancelar Reserva'}</span>
            </button>
          ) : booking && isEvent ? (
            <span className="text-sm text-[#9497A1]">
              Gestionar cambios y cancelación desde Eventos
            </span>
          ) : booking && isTournamentMatch ? (
            <span className="text-sm text-[#9497A1]">
              Cancelar/liberar solo desde Torneos
            </span>
          ) : (
            <div />
          )}

          <button
            type="button"
            onClick={onClose}
            className="min-h-[44px] px-5 py-2.5 rounded-lg border border-[#31343E] text-sm font-medium text-[#F2F3F5] bg-[#22242B] hover:bg-[#292A2E] transition-colors cursor-pointer"
          >
            Cerrar
          </button>
        </SheetFooter>
      </Sheet>
    </>
  )
}
