import React, { useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import {
  ArrowLeft,
  Banknote,
  Clock,
  Moon,
  Pencil,
  Phone,
  Plus,
  Trash2,
  User,
  Users,
} from 'lucide-react'
import { NumericInput } from '@/components/ui/numeric-input'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import {
  useCancelEvent,
  useEventDetail,
  useRecordEventPayment,
} from '../hooks/useEvents'
import {
  EVENT_STATUS_LABELS,
  EVENT_TYPE_LABELS,
  PAYMENT_METHOD_LABELS,
  type EventPaymentMethod,
} from '../types'

const formatCurrency = (value: number) =>
  new Intl.NumberFormat('es-AR', {
    style: 'currency',
    currency: 'ARS',
    maximumFractionDigits: 2,
  }).format(value)

const formatDateTimeAR = (iso: string) =>
  new Intl.DateTimeFormat('es-AR', {
    timeZone: 'America/Argentina/Buenos_Aires',
    day: '2-digit',
    month: 'short',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).format(new Date(iso))

export const EventDetailPage: React.FC = () => {
  const { id } = useParams<{ id: string }>()
  const { data: ev, isLoading } = useEventDetail(id)

  const [showPaymentForm, setShowPaymentForm] = useState(false)
  const [paymentAmount, setPaymentAmount] = useState<number>(0)
  const [paymentMethod, setPaymentMethod] = useState<EventPaymentMethod>('cash')
  const [paymentNotes, setPaymentNotes] = useState('')

  const [showCancelPanel, setShowCancelPanel] = useState(false)
  const [cancelReason, setCancelReason] = useState('')
  const [refundPaidAmount, setRefundPaidAmount] = useState(false)
  const [refundMethod, setRefundMethod] = useState<EventPaymentMethod>('cash')

  const recordPaymentMutation = useRecordEventPayment()
  const cancelEventMutation = useCancelEvent()

  if (isLoading) {
    return (
      <div className="space-y-4">
        <Skeleton className="h-12 w-72 rounded-xl bg-[#22242B]" />
        <Skeleton className="h-56 w-full rounded-2xl bg-[#22242B]" />
        <Skeleton className="h-56 w-full rounded-2xl bg-[#22242B]" />
      </div>
    )
  }

  if (!ev) {
    return (
      <div className="bg-[#22242B] border border-[#31343E] rounded-2xl p-8 text-center space-y-3">
        <p className="text-sm font-bold text-[#F2F3F5]">No se encontró el evento solicitado.</p>
        <Link to="/admin/events" className="text-sm font-bold text-[#4ADE80] hover:underline">
          Volver al listado de eventos
        </Link>
      </div>
    )
  }

  const handleOpenPayment = () => {
    setPaymentAmount(ev.balance > 0 ? ev.balance : 0)
    setPaymentNotes('')
    setShowPaymentForm(true)
  }

  const handleSubmitPayment = async (e: React.FormEvent) => {
    e.preventDefault()
    if (paymentAmount <= 0 || paymentAmount > ev.balance) return

    const paymentType =
      paymentAmount >= ev.balance ? 'full' : ev.paidAmount === 0 ? 'deposit' : 'partial'

    await recordPaymentMutation.mutateAsync({
      id: ev.id,
      payload: {
        amount: paymentAmount,
        paymentMethod,
        paymentType,
        notes: paymentNotes.trim() || null,
      },
    })
    setShowPaymentForm(false)
  }

  const handleConfirmCancel = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!cancelReason.trim()) return

    await cancelEventMutation.mutateAsync({
      id: ev.id,
      payload: {
        reason: cancelReason.trim(),
        refundPaidAmount: ev.paidAmount > 0 ? refundPaidAmount : false,
        refundMethod: ev.paidAmount > 0 && refundPaidAmount ? refundMethod : null,
      },
    })
    setShowCancelPanel(false)
  }

  return (
    <div className="space-y-6 pb-12">
      {/* Encabezado y acciones */}
      <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-4 border-b border-[#31343E] pb-4">
        <div className="space-y-1">
          <Link
            to="/admin/events"
            className="inline-flex items-center gap-1.5 text-sm font-semibold text-[#9497A1] hover:text-white transition-colors"
          >
            <ArrowLeft className="h-3.5 w-3.5" strokeWidth={2} />
            <span>Volver a Eventos</span>
          </Link>
          <div className="flex items-center gap-2.5 flex-wrap">
            <h1 className="text-2xl font-headline font-black text-[#F2F3F5] tracking-tight">
              {ev.title}
            </h1>
            <span
              className={cn(
                'px-2.5 py-0.5 rounded-md text-sm font-bold border',
                ev.status === 'confirmed'
                  ? 'bg-[#258653]/15 text-[#4ADE80] border-[#258653]/40'
                  : ev.status === 'completed'
                  ? 'bg-sky-950/50 text-sky-300 border-sky-500/30'
                  : 'bg-red-950/40 text-red-300 border-red-500/30'
              )}
            >
              {EVENT_STATUS_LABELS[ev.status]}
            </span>
            <span className="px-2.5 py-0.5 rounded-md text-sm font-semibold bg-[#22242B] border border-[#31343E] text-[#9497A1]">
              {EVENT_TYPE_LABELS[ev.eventType]}
            </span>
          </div>
        </div>

        {ev.status === 'confirmed' && (
          <div className="flex flex-wrap items-center gap-2.5">
            <Link
              to={`/admin/events/${ev.id}/edit`}
              className="min-h-[44px] px-4 py-2 rounded-xl bg-[#22242B] border border-[#31343E] hover:border-[#258653] text-sm font-bold text-[#F2F3F5] inline-flex items-center gap-2 transition-colors"
            >
              <Pencil className="h-4 w-4" strokeWidth={1.75} />
              <span>Editar evento</span>
            </Link>
            <button
              type="button"
              onClick={() => setShowCancelPanel((v) => !v)}
              className="min-h-[44px] px-4 py-2 rounded-xl bg-red-950/30 border border-red-500/40 hover:bg-red-950/50 text-sm font-bold text-red-300 inline-flex items-center gap-2 transition-colors cursor-pointer"
            >
              <Trash2 className="h-4 w-4" strokeWidth={1.75} />
              <span>Cancelar evento</span>
            </button>
          </div>
        )}
      </div>

      {/* Confirmación inline de cancelación (Zero-Popup Policy) */}
      {showCancelPanel && ev.status === 'confirmed' && (
        <form
          onSubmit={handleConfirmCancel}
          className="p-5 rounded-2xl bg-red-950/25 border border-red-500/50 space-y-4"
        >
          <h2 className="text-sm font-headline font-bold text-red-200">
            Confirmar cancelación del evento
          </h2>
          <p className="text-sm text-red-200/80">
            Al cancelar el evento se liberarán inmediatamente las {ev.courts.length}{' '}
            {ev.courts.length === 1 ? 'cancha reservada' : 'canchas reservadas'} en el calendario operativo. El registro histórico y los pagos quedarán preservados.
          </p>

          <div className="space-y-1.5">
            <label htmlFor="cancel-reason" className="text-sm font-bold text-red-200 block">
              Motivo de cancelación *
            </label>
            <input
              id="cancel-reason"
              type="text"
              required
              value={cancelReason}
              onChange={(e) => setCancelReason(e.target.value)}
              placeholder="Ej. Solicitud del cliente por clima adverso"
              className="w-full min-h-[44px] px-3.5 py-2 rounded-xl bg-[#17181C] border border-red-500/40 text-base sm:text-sm text-[#F2F3F5] outline-none"
            />
          </div>

          {ev.paidAmount > 0 && (
            <div className="p-3.5 rounded-xl bg-[#17181C] border border-[#31343E] space-y-3">
              <label className="flex items-center gap-2.5 text-sm font-semibold text-[#F2F3F5] cursor-pointer">
                <input
                  type="checkbox"
                  checked={refundPaidAmount}
                  onChange={(e) => setRefundPaidAmount(e.target.checked)}
                  className="h-4 w-4 accent-[#258653]"
                />
                <span>
                  Registrar reembolso negativo por el total abonado ({formatCurrency(ev.paidAmount)})
                </span>
              </label>

              {refundPaidAmount && (
                <select
                  value={refundMethod}
                  onChange={(e) => setRefundMethod(e.target.value as EventPaymentMethod)}
                  className="min-h-[42px] px-3 py-2 rounded-xl bg-[#22242B] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5]"
                >
                  <option value="cash">Devolución en Efectivo</option>
                  <option value="transfer">Devolución por Transferencia</option>
                  <option value="card">Devolución a Tarjeta</option>
                  <option value="mercadopago">Devolución por Mercado Pago</option>
                </select>
              )}
            </div>
          )}

          <div className="flex items-center justify-end gap-2.5">
            <button
              type="button"
              onClick={() => setShowCancelPanel(false)}
              className="min-h-[40px] px-4 rounded-xl bg-[#22242B] border border-[#31343E] text-sm font-bold text-[#F2F3F5] cursor-pointer"
            >
              Volver
            </button>
            <button
              type="submit"
              disabled={cancelEventMutation.isPending || !cancelReason.trim()}
              className="min-h-[40px] px-5 rounded-xl bg-red-600 hover:bg-red-700 disabled:opacity-50 text-sm font-bold text-white cursor-pointer"
            >
              {cancelEventMutation.isPending ? 'Cancelando...' : 'Confirmar cancelación'}
            </button>
          </div>
        </form>
      )}

      {/* Información general y resumen económico */}
      <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
        <div className="lg:col-span-2 space-y-6">
          {/* Datos principales */}
          <section className="bg-[#22242B] border border-[#31343E] rounded-2xl p-5 space-y-4">
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-4 text-sm">
              <div className="space-y-1">
                <span className="text-sm font-bold text-[#9497A1] block">Cliente responsable</span>
                <Link
                  to={`/admin/customers/${ev.customerId}`}
                  className="inline-flex items-center gap-2 font-bold text-[#4ADE80] hover:underline"
                >
                  <User className="h-4 w-4" strokeWidth={1.75} />
                  <span>{ev.customerName}</span>
                </Link>
                <p className="text-sm text-[#9497A1] flex items-center gap-1.5">
                  <Phone className="h-3.5 w-3.5" strokeWidth={1.75} />
                  <span>{ev.customerPhone}</span>
                </p>
              </div>

              <div className="space-y-1">
                <span className="text-sm font-bold text-[#9497A1] block">Horario reservado</span>
                <p className="font-semibold text-[#F2F3F5] flex items-center gap-1.5">
                  <Clock className="h-4 w-4 text-[#258653] shrink-0" strokeWidth={1.75} />
                  <span>{formatDateTimeAR(ev.startTimeUtc)}</span>
                </p>
                <p className="text-sm text-[#9497A1]">Hasta: {formatDateTimeAR(ev.endTimeUtc)}</p>
              </div>

              {ev.estimatedAttendees && (
                <div className="space-y-1">
                  <span className="text-sm font-bold text-[#9497A1] block">Asistentes estimados</span>
                  <p className="font-semibold text-[#F2F3F5] flex items-center gap-1.5">
                    <Users className="h-4 w-4 text-[#9497A1]" strokeWidth={1.75} />
                    <span>{ev.estimatedAttendees} personas</span>
                  </p>
                </div>
              )}
            </div>

            {ev.notes && (
              <div className="pt-3 border-t border-[#31343E]">
                <span className="text-sm font-bold text-[#9497A1] block mb-1">Observaciones</span>
                <p className="text-sm text-[#F2F3F5] whitespace-pre-wrap">{ev.notes}</p>
              </div>
            )}

            {ev.cancellationReason && (
              <div className="p-3 rounded-xl bg-red-950/30 border border-red-500/40 text-sm text-red-200">
                <span className="font-bold">Motivo de cancelación: </span>
                <span>{ev.cancellationReason}</span>
              </div>
            )}
          </section>

          {/* Canchas reservadas y desglose histórico (cuando corresponde) */}
          <section className="bg-[#22242B] border border-[#31343E] rounded-2xl p-5 space-y-4">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h2 className="text-base font-headline font-bold text-[#F2F3F5]">
                {ev.pricingMode === 'automatic_calculated'
                  ? 'Canchas reservadas y desglose histórico de precios'
                  : 'Canchas reservadas'}
              </h2>
              <span className="px-2.5 py-0.5 rounded-md text-sm font-semibold bg-[#17181C] border border-[#31343E] text-[#9497A1]">
                {ev.pricingMode === 'automatic_calculated'
                  ? 'Tarifa automática (histórico)'
                  : 'Precio definido manualmente'}
              </span>
            </div>
            <div className="space-y-3">
              {ev.courts.map((court) => {
                const hasHistoricalBreakdown =
                  ev.pricingMode === 'automatic_calculated' && court.segments.length > 0
                return (
                  <div
                    key={court.id}
                    className="p-4 rounded-xl bg-[#17181C] border border-[#31343E] space-y-2.5"
                  >
                    <div className="flex items-center justify-between gap-2">
                      <span className="text-sm font-bold text-[#F2F3F5]">{court.courtName}</span>
                      {hasHistoricalBreakdown && (
                        <span className="text-sm font-bold text-[#4ADE80]">
                          {formatCurrency(court.calculatedBaseCost)}
                        </span>
                      )}
                    </div>
                    {hasHistoricalBreakdown && (
                      <div className="space-y-1.5 pt-2 border-t border-[#31343E]/60">
                        {court.segments.map((seg, idx) => (
                          <div
                            key={`${court.id}-${idx}`}
                            className="flex flex-wrap items-center justify-between gap-2 text-sm"
                          >
                            <div className="flex items-center gap-2 text-[#9497A1]">
                              <span className="font-mono text-[#F2F3F5]">
                                {seg.localDate} · {seg.startTime}–{seg.endTime}
                              </span>
                              <span>({seg.occupiedMinutes} min)</span>
                              {seg.isOutsideOperatingHours ? (
                                <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded bg-[#D46211]/20 text-[#F59E0B] text-sm font-bold">
                                  <Moon className="h-3 w-3" strokeWidth={2} />
                                  Fuera de horario (tarifa base)
                                </span>
                              ) : (
                                <span className="text-sm">
                                  {seg.sportName} · {formatCurrency(seg.hourlyRate)}/h
                                </span>
                              )}
                            </div>
                            <span className="font-semibold text-[#F2F3F5]">
                              {formatCurrency(seg.segmentCost)}
                            </span>
                          </div>
                        ))}
                      </div>
                    )}
                  </div>
                )
              })}
            </div>
          </section>
        </div>

        {/* Columna financiera y pagos */}
        <div className="space-y-6">
          <section className="bg-[#22242B] border border-[#31343E] rounded-2xl p-5 space-y-3 text-sm">
            <h2 className="text-base font-headline font-bold text-[#F2F3F5] border-b border-[#31343E] pb-2.5">
              Resumen económico
            </h2>
            <div className="flex justify-between text-[#9497A1]">
              <span>
                {ev.pricingMode === 'automatic_calculated'
                  ? 'Costo base calculado (histórico)'
                  : 'Precio base definido'}
              </span>
              <span className="font-bold text-[#F2F3F5]">{formatCurrency(ev.baseCost)}</span>
            </div>
            {ev.referenceBaseCost !== null && ev.referenceBaseCost !== undefined && (
              <div className="flex justify-between text-[#9497A1]">
                <span>Referencia consultada</span>
                <span className="font-mono font-semibold text-[#9497A1]">
                  {formatCurrency(ev.referenceBaseCost)}
                </span>
              </div>
            )}
            <div className="flex justify-between text-[#9497A1]">
              <span>Recargo ({ev.surchargePercentage}%)</span>
              <span className="font-bold text-[#F59E0B]">+ {formatCurrency(ev.surchargeAmount)}</span>
            </div>
            <div className="flex justify-between text-[#9497A1]">
              <span>
                Descuento{' '}
                {ev.discountType === 'percentage'
                  ? `(${ev.discountValue}%)`
                  : ev.discountType === 'fixed'
                  ? '(fijo)'
                  : ''}
              </span>
              <span className="font-bold text-[#4ADE80]">- {formatCurrency(ev.discountAmount)}</span>
            </div>
            <div className="pt-2.5 border-t border-[#31343E] flex justify-between items-center">
              <span className="text-sm font-bold text-[#F2F3F5]">Precio final</span>
              <span className="text-xl font-headline font-black text-[#F2F3F5]">
                {formatCurrency(ev.finalPrice)}
              </span>
            </div>
            <div className="flex justify-between text-[#9497A1]">
              <span>Total abonado</span>
              <span className="font-bold text-[#4ADE80]">{formatCurrency(ev.paidAmount)}</span>
            </div>
            <div className="flex justify-between text-[#9497A1]">
              <span>Saldo pendiente</span>
              <span
                className={cn(
                  'font-bold text-sm',
                  ev.balance > 0 ? 'text-[#F59E0B]' : 'text-[#4ADE80]'
                )}
              >
                {formatCurrency(ev.balance)}
              </span>
            </div>
          </section>

          {/* Historial de pagos y nuevo cobro */}
          <section className="bg-[#22242B] border border-[#31343E] rounded-2xl p-5 space-y-4">
            <div className="flex items-center justify-between gap-2 border-b border-[#31343E] pb-2.5">
              <h2 className="text-base font-headline font-bold text-[#F2F3F5] flex items-center gap-2">
                <Banknote className="h-4 w-4 text-[#258653]" strokeWidth={1.75} />
                <span>Pagos y señas</span>
              </h2>
              {ev.status !== 'cancelled' && ev.balance > 0 && !showPaymentForm && (
                <button
                  type="button"
                  onClick={handleOpenPayment}
                  className="min-h-[36px] px-3 rounded-lg bg-[#258653] hover:bg-[#1E6E44] text-sm font-bold text-white inline-flex items-center gap-1 cursor-pointer"
                >
                  <Plus className="h-3.5 w-3.5" strokeWidth={2} />
                  <span>Registrar pago</span>
                </button>
              )}
            </div>

            {showPaymentForm && (
              <form
                onSubmit={handleSubmitPayment}
                className="p-3.5 rounded-xl bg-[#17181C] border border-[#258653]/50 space-y-3"
              >
                <div className="space-y-1">
                  <label className="text-sm font-bold text-[#9497A1] block">
                    Monto a cobrar (máx. {formatCurrency(ev.balance)})
                  </label>
                  <NumericInput
                    value={paymentAmount}
                    onChange={(val) => setPaymentAmount(Math.max(0, val))}
                    className="w-full min-h-[42px] px-3 py-2 rounded-lg bg-[#22242B] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] outline-none focus:border-[#258653]"
                  />
                </div>
                <select
                  value={paymentMethod}
                  onChange={(e) => setPaymentMethod(e.target.value as EventPaymentMethod)}
                  className="w-full min-h-[42px] px-3 py-2 rounded-lg bg-[#22242B] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5]"
                >
                  <option value="cash">Efectivo</option>
                  <option value="transfer">Transferencia</option>
                  <option value="card">Tarjeta</option>
                  <option value="mercadopago">Mercado Pago</option>
                </select>
                <input
                  type="text"
                  value={paymentNotes}
                  onChange={(e) => setPaymentNotes(e.target.value)}
                  placeholder="Nota opcional del pago"
                  maxLength={255}
                  className="w-full min-h-[42px] px-3 py-2 rounded-lg bg-[#22242B] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5]"
                />
                <div className="flex justify-end gap-2">
                  <button
                    type="button"
                    onClick={() => setShowPaymentForm(false)}
                    className="min-h-[38px] px-3 rounded-lg bg-[#22242B] border border-[#31343E] text-sm font-bold text-[#F2F3F5] cursor-pointer"
                  >
                    Cancelar
                  </button>
                  <button
                    type="submit"
                    disabled={
                      recordPaymentMutation.isPending ||
                      paymentAmount <= 0 ||
                      paymentAmount > ev.balance
                    }
                    className="min-h-[38px] px-4 rounded-lg bg-[#258653] hover:bg-[#1E6E44] disabled:opacity-50 text-sm font-bold text-white cursor-pointer"
                  >
                    Guardar pago
                  </button>
                </div>
              </form>
            )}

            {ev.payments.length === 0 ? (
              <p className="text-sm text-[#9497A1]">Todavía no se registraron pagos para este evento.</p>
            ) : (
              <div className="space-y-2">
                {ev.payments.map((p) => (
                  <div
                    key={p.id}
                    className="p-3 rounded-xl bg-[#17181C] border border-[#31343E] flex items-center justify-between gap-2 text-sm"
                  >
                    <div className="min-w-0">
                      <p className="font-bold text-[#F2F3F5]">
                        {p.paymentType === 'refund' ? 'Reembolso' : 'Pago'} ·{' '}
                        {PAYMENT_METHOD_LABELS[p.paymentMethod] || p.paymentMethod}
                      </p>
                      <p className="text-sm text-[#9497A1]">{formatDateTimeAR(p.createdAt)}</p>
                      {p.notes && <p className="text-sm text-[#9497A1] truncate">{p.notes}</p>}
                    </div>
                    <span
                      className={cn(
                        'font-bold shrink-0',
                        p.amount < 0 ? 'text-red-400' : 'text-[#4ADE80]'
                      )}
                    >
                      {formatCurrency(p.amount)}
                    </span>
                  </div>
                ))}
              </div>
            )}
          </section>
        </div>
      </div>
    </div>
  )
}
