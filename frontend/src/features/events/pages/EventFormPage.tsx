import React, { useEffect, useMemo, useState } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import axios from 'axios'
import {
  ArrowLeft,
  CalendarRange,
  Check,
  Clock,
  DollarSign,
  Percent,
} from 'lucide-react'
import { NumericInput } from '@/components/ui/numeric-input'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import { useCourts } from '@/features/courts'
import {
  getTodayLocalDateStr,
  localToUtcIso,
  QUARTER_HOUR_END_TIME_SLOTS,
  QUARTER_HOUR_TIME_SLOTS,
  utcToLocalParts,
} from '@/features/bookings/types/timeline.types'
import {
  useCreateEvent,
  useEventDetail,
  useEventQuote,
  useUpdateEvent,
} from '../hooks/useEvents'
import { InlineCustomerSelector } from '../components/InlineCustomerSelector'
import { EventPricingSummaryCard } from '../components/EventPricingSummaryCard'
import {
  EVENT_TYPE_LABELS,
  type EventDiscountType,
  type EventPaymentMethod,
  type EventQuoteRequest,
  type EventType,
} from '../types'

const addDaysToDateStr = (dateStr: string, days: number): string => {
  const [y, m, d] = dateStr.split('-').map(Number)
  const dt = new Date(y, m - 1, d)
  dt.setDate(dt.getDate() + days)
  const yr = dt.getFullYear()
  const mo = String(dt.getMonth() + 1).padStart(2, '0')
  const dy = String(dt.getDate()).padStart(2, '0')
  return `${yr}-${mo}-${dy}`
}

const isQuarterHourStr = (timeStr: string): boolean => {
  if (timeStr === '24:00') return true
  const parts = timeStr.split(':')
  if (parts.length !== 2) return false
  const m = Number(parts[1])
  return m === 0 || m === 15 || m === 30 || m === 45
}

interface EventFormPageProps {
  mode: 'create' | 'edit'
}

export const EventFormPage: React.FC<EventFormPageProps> = ({ mode }) => {
  const navigate = useNavigate()
  const { id } = useParams<{ id: string }>()
  const [searchParams] = useSearchParams()
  const preselectedCustomerId = searchParams.get('customerId') || ''

  const { data: courts = [], isLoading: isLoadingCourts } = useCourts()
  const { data: existingEvent, isLoading: isLoadingEvent } = useEventDetail(
    mode === 'edit' ? id : undefined
  )

  const today = getTodayLocalDateStr()
  const [customerId, setCustomerId] = useState(preselectedCustomerId)
  const [title, setTitle] = useState('')
  const [eventType, setEventType] = useState<EventType>('birthday')
  const [startDate, setStartDate] = useState(today)
  const [startTime, setStartTime] = useState('18:00')
  const [endDateMode, setEndDateMode] = useState<'same_day' | 'next_day'>('same_day')
  const [endTime, setEndTime] = useState('21:00')
  const [selectedCourtIds, setSelectedCourtIds] = useState<string[]>([])
  const [estimatedAttendees, setEstimatedAttendees] = useState<number | null>(null)
  const [notes, setNotes] = useState('')

  // Ajustes de precio
  const [surchargePercentage, setSurchargePercentage] = useState<number>(0)
  const [discountType, setDiscountType] = useState<EventDiscountType | 'none'>('none')
  const [discountValue, setDiscountValue] = useState<number>(0)

  // Pago / seña inicial (solo al crear)
  const [initialPaymentAmount, setInitialPaymentAmount] = useState<number>(0)
  const [initialPaymentMethod, setInitialPaymentMethod] = useState<EventPaymentMethod>('cash')

  const [initializedFromExisting, setInitializedFromExisting] = useState(false)
  const [formError, setFormError] = useState<string | null>(null)

  const createMutation = useCreateEvent()
  const updateMutation = useUpdateEvent()
  const isSubmitting = createMutation.isPending || updateMutation.isPending

  // Cargar datos iniciales en modo edición
  useEffect(() => {
    if (mode !== 'edit' || !existingEvent || initializedFromExisting) return

    const startParts = utcToLocalParts(existingEvent.startTimeUtc)
    const endParts = utcToLocalParts(existingEvent.endTimeUtc)

    setCustomerId(existingEvent.customerId)
    setTitle(existingEvent.title)
    setEventType(existingEvent.eventType)
    setStartDate(startParts.dateStr)
    setStartTime(startParts.timeStr)

    if (endParts.dateStr === startParts.dateStr) {
      setEndDateMode('same_day')
      setEndTime(endParts.timeStr)
    } else if (endParts.timeStr === '00:00' && endParts.dateStr === addDaysToDateStr(startParts.dateStr, 1)) {
      setEndDateMode('same_day')
      setEndTime('24:00')
    } else {
      setEndDateMode('next_day')
      setEndTime(endParts.timeStr)
    }

    setSelectedCourtIds(existingEvent.courts.map((c) => c.courtId))
    setEstimatedAttendees(existingEvent.estimatedAttendees ?? null)
    setNotes(existingEvent.notes || '')
    setSurchargePercentage(existingEvent.surchargePercentage)
    setDiscountType(existingEvent.discountType ?? 'none')
    setDiscountValue(existingEvent.discountValue)
    setInitializedFromExisting(true)
  }, [mode, existingEvent, initializedFromExisting])

  // Construir timestamps UTC y validar alineación de 15 minutos + duración <= 24h
  const scheduleValidation = useMemo(() => {
    if (!startDate || !startTime || !endTime) {
      return { isValid: false, error: 'Completá fecha y horarios de inicio y fin.', startUtc: '', endUtc: '' }
    }

    if (!isQuarterHourStr(startTime) || !isQuarterHourStr(endTime)) {
      return {
        isValid: false,
        error: 'Los horarios del evento deben estar alineados exactamente a intervalos de 15 minutos (:00, :15, :30, :45).',
        startUtc: '',
        endUtc: '',
      }
    }

    const startUtc = localToUtcIso(startDate, startTime)
    let endUtc: string
    if (endDateMode === 'same_day') {
      if (endTime === '24:00') {
        endUtc = localToUtcIso(addDaysToDateStr(startDate, 1), '00:00')
      } else {
        endUtc = localToUtcIso(startDate, endTime)
      }
    } else {
      endUtc = localToUtcIso(addDaysToDateStr(startDate, 1), endTime === '24:00' ? '00:00' : endTime)
    }

    const diffMs = new Date(endUtc).getTime() - new Date(startUtc).getTime()
    if (diffMs <= 0) {
      return {
        isValid: false,
        error: 'La hora de finalización debe ser posterior a la hora de inicio. Si el evento cruza medianoche, seleccioná «Día siguiente».',
        startUtc,
        endUtc,
      }
    }

    if (diffMs > 24 * 60 * 60 * 1000) {
      return {
        isValid: false,
        error: 'La duración continua de un evento no puede superar las 24 horas.',
        startUtc,
        endUtc,
      }
    }

    return { isValid: true, error: null, startUtc, endUtc }
  }, [startDate, startTime, endDateMode, endTime])

  // Payload reactivo para cotización en tiempo real
  const quotePayload = useMemo<EventQuoteRequest | null>(() => {
    if (!scheduleValidation.isValid || selectedCourtIds.length === 0) return null
    return {
      startTimeUtc: scheduleValidation.startUtc,
      endTimeUtc: scheduleValidation.endUtc,
      courtIds: selectedCourtIds,
      surchargePercentage: surchargePercentage || 0,
      discountType: discountType === 'none' ? null : discountType,
      discountValue: discountType === 'none' ? 0 : discountValue || 0,
      excludeEventId: mode === 'edit' ? id : null,
    }
  }, [
    scheduleValidation,
    selectedCourtIds,
    surchargePercentage,
    discountType,
    discountValue,
    mode,
    id,
  ])

  const { data: quote, isFetching: isQuoting, error: quoteError } = useEventQuote(quotePayload)

  const quoteErrorMessage = useMemo(() => {
    if (scheduleValidation.error) return scheduleValidation.error
    if (!quoteError) return null
    if (axios.isAxiosError(quoteError)) {
      const data = quoteError.response?.data as { detail?: string; title?: string } | undefined
      return data?.detail || data?.title || 'No se pudo cotizar el evento.'
    }
    return 'No se pudo cotizar el evento.'
  }, [scheduleValidation.error, quoteError])

  const toggleCourt = (courtId: string) => {
    setSelectedCourtIds((prev) =>
      prev.includes(courtId) ? prev.filter((item) => item !== courtId) : [...prev, courtId]
    )
  }

  const endTimeOptions =
    endDateMode === 'same_day' ? QUARTER_HOUR_END_TIME_SLOTS : QUARTER_HOUR_TIME_SLOTS

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setFormError(null)

    if (!customerId) {
      setFormError('Debés seleccionar o crear un cliente para el evento.')
      return
    }
    if (!title.trim()) {
      setFormError('Ingresá un nombre o título para el evento.')
      return
    }
    if (!scheduleValidation.isValid) {
      setFormError(scheduleValidation.error)
      return
    }
    if (selectedCourtIds.length === 0) {
      setFormError('Seleccioná al menos una cancha para reservar.')
      return
    }
    if (quote?.hasConflicts) {
      setFormError('Existen conflictos de disponibilidad en una o más canchas seleccionadas.')
      return
    }
    if (mode === 'create' && quote && initialPaymentAmount > quote.finalPrice) {
      setFormError('El pago inicial no puede superar el precio final del evento.')
      return
    }

    const commonPayload = {
      customerId,
      title: title.trim(),
      eventType,
      startTimeUtc: scheduleValidation.startUtc,
      endTimeUtc: scheduleValidation.endUtc,
      courtIds: selectedCourtIds,
      estimatedAttendees: estimatedAttendees && estimatedAttendees > 0 ? estimatedAttendees : null,
      surchargePercentage: surchargePercentage || 0,
      discountType: discountType === 'none' ? null : discountType,
      discountValue: discountType === 'none' ? 0 : discountValue || 0,
      notes: notes.trim() || null,
    }

    try {
      if (mode === 'create') {
        const created = await createMutation.mutateAsync({
          ...commonPayload,
          initialPaymentAmount: initialPaymentAmount || 0,
          initialPaymentMethod: initialPaymentAmount > 0 ? initialPaymentMethod : null,
        })
        navigate(`/admin/events/${created.id}`)
      } else if (id) {
        const updated = await updateMutation.mutateAsync({ id, payload: commonPayload })
        navigate(`/admin/events/${updated.id}`)
      }
    } catch {
      // El hook de mutación ya presenta el toast con el detalle del backend
    }
  }

  if (mode === 'edit' && isLoadingEvent) {
    return (
      <div className="space-y-4">
        <Skeleton className="h-12 w-72 rounded-xl bg-[#22242B]" />
        <Skeleton className="h-96 w-full rounded-2xl bg-[#22242B]" />
      </div>
    )
  }

  return (
    <div className="space-y-6 pb-12">
      {/* Encabezado */}
      <div className="space-y-1 border-b border-[#31343E] pb-4">
        <Link
          to={mode === 'edit' && id ? `/admin/events/${id}` : '/admin/events'}
          className="inline-flex items-center gap-1.5 text-xs font-semibold text-[#9497A1] hover:text-white transition-colors"
        >
          <ArrowLeft className="h-3.5 w-3.5" strokeWidth={2} />
          <span>{mode === 'edit' ? 'Volver al detalle del evento' : 'Volver a Eventos'}</span>
        </Link>
        <h1 className="text-2xl font-headline font-black text-[#F2F3F5] tracking-tight">
          {mode === 'edit' ? 'Editar Evento' : 'Nuevo Evento'}
        </h1>
        <p className="text-xs text-[#9497A1]">
          Los eventos pueden operar fuera del horario habitual de las canchas, respetando la grilla de 15 minutos y sin superponer reservas activas.
        </p>
      </div>

      <form onSubmit={handleSubmit} className="grid grid-cols-1 xl:grid-cols-3 gap-6 items-start">
        {/* Columna principal del formulario */}
        <div className="xl:col-span-2 space-y-6">
          {/* Cliente */}
          <section className="bg-[#22242B] border border-[#31343E] rounded-2xl p-5 space-y-4">
            <h2 className="text-sm font-headline font-bold text-[#F2F3F5]">Cliente</h2>
            <InlineCustomerSelector
              selectedCustomerId={customerId}
              onSelectCustomer={setCustomerId}
            />
          </section>

          {/* Datos del evento */}
          <section className="bg-[#22242B] border border-[#31343E] rounded-2xl p-5 space-y-4">
            <h2 className="text-sm font-headline font-bold text-[#F2F3F5]">Datos del evento</h2>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
              <div className="sm:col-span-2 space-y-1.5">
                <label htmlFor="event-title" className="text-xs font-bold text-[#9497A1] block">
                  Nombre o título del evento *
                </label>
                <input
                  id="event-title"
                  type="text"
                  value={title}
                  onChange={(e) => setTitle(e.target.value)}
                  placeholder="Ej. Cumpleaños Lucas · Jornada Corporativa Acme"
                  maxLength={180}
                  required
                  className="w-full min-h-[44px] px-3.5 py-2.5 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] outline-none focus:border-[#258653]"
                />
              </div>

              <div className="space-y-1.5">
                <label htmlFor="event-type" className="text-xs font-bold text-[#9497A1] block">
                  Categoría *
                </label>
                <select
                  id="event-type"
                  value={eventType}
                  onChange={(e) => setEventType(e.target.value as EventType)}
                  className="w-full min-h-[44px] px-3.5 py-2.5 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] outline-none focus:border-[#258653]"
                >
                  {(Object.keys(EVENT_TYPE_LABELS) as EventType[]).map((key) => (
                    <option key={key} value={key}>
                      {EVENT_TYPE_LABELS[key]}
                    </option>
                  ))}
                </select>
              </div>

              <div className="space-y-1.5">
                <label htmlFor="event-attendees" className="text-xs font-bold text-[#9497A1] block">
                  Asistentes estimados (opcional)
                </label>
                <NumericInput
                  id="event-attendees"
                  value={estimatedAttendees ?? 0}
                  onChange={(val) => setEstimatedAttendees(val > 0 ? Math.round(val) : null)}
                  placeholder="Ej. 40"
                  className="w-full min-h-[44px] px-3.5 py-2.5 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] outline-none focus:border-[#258653]"
                />
              </div>
            </div>
          </section>

          {/* Fecha y horario (grilla estricta de 15 minutos) */}
          <section className="bg-[#22242B] border border-[#31343E] rounded-2xl p-5 space-y-4">
            <div className="flex items-center justify-between gap-2">
              <h2 className="text-sm font-headline font-bold text-[#F2F3F5] flex items-center gap-2">
                <Clock className="h-4 w-4 text-[#258653]" strokeWidth={1.75} />
                <span>Fecha y franja horaria</span>
              </h2>
              <span className="text-[11px] font-semibold text-[#9497A1]">
                Intervalos de 15 min · Máx. 24 hs
              </span>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
              <div className="space-y-1.5">
                <label htmlFor="event-start-date" className="text-xs font-bold text-[#9497A1] block">
                  Fecha de inicio *
                </label>
                <input
                  id="event-start-date"
                  type="date"
                  value={startDate}
                  onChange={(e) => setStartDate(e.target.value)}
                  required
                  className="w-full min-h-[44px] px-3 py-2 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] outline-none focus:border-[#258653]"
                />
              </div>

              <div className="space-y-1.5">
                <label htmlFor="event-start-time" className="text-xs font-bold text-[#9497A1] block">
                  Hora inicio (cada 15m) *
                </label>
                <select
                  id="event-start-time"
                  value={startTime}
                  onChange={(e) => setStartTime(e.target.value)}
                  className="w-full min-h-[44px] px-3 py-2 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-sm font-mono text-[#F2F3F5] outline-none focus:border-[#258653]"
                >
                  {QUARTER_HOUR_TIME_SLOTS.map((slot) => (
                    <option key={slot} value={slot}>
                      {slot} hs
                    </option>
                  ))}
                </select>
              </div>

              <div className="space-y-1.5">
                <label htmlFor="event-end-day" className="text-xs font-bold text-[#9497A1] block">
                  Día de cierre *
                </label>
                <select
                  id="event-end-day"
                  value={endDateMode}
                  onChange={(e) => {
                    const nextMode = e.target.value as 'same_day' | 'next_day'
                    setEndDateMode(nextMode)
                    if (nextMode === 'next_day' && endTime === '24:00') {
                      setEndTime('01:00')
                    }
                  }}
                  className="w-full min-h-[44px] px-3 py-2 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] outline-none focus:border-[#258653]"
                >
                  <option value="same_day">Mismo día ({startDate})</option>
                  <option value="next_day">Día siguiente ({addDaysToDateStr(startDate, 1)})</option>
                </select>
              </div>

              <div className="space-y-1.5">
                <label htmlFor="event-end-time" className="text-xs font-bold text-[#9497A1] block">
                  Hora fin (cada 15m) *
                </label>
                <select
                  id="event-end-time"
                  value={endTime}
                  onChange={(e) => setEndTime(e.target.value)}
                  className="w-full min-h-[44px] px-3 py-2 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-sm font-mono text-[#F2F3F5] outline-none focus:border-[#258653]"
                >
                  {endTimeOptions.map((slot) => (
                    <option key={slot} value={slot}>
                      {slot} hs
                    </option>
                  ))}
                </select>
              </div>
            </div>

            {scheduleValidation.error && (
              <p className="text-xs font-semibold text-red-400">{scheduleValidation.error}</p>
            )}
          </section>

          {/* Selección de canchas */}
          <section className="bg-[#22242B] border border-[#31343E] rounded-2xl p-5 space-y-4">
            <div className="flex items-center justify-between gap-2">
              <h2 className="text-sm font-headline font-bold text-[#F2F3F5]">
                Canchas a reservar *
              </h2>
              <span className="text-xs font-bold text-[#4ADE80]">
                {selectedCourtIds.length} {selectedCourtIds.length === 1 ? 'seleccionada' : 'seleccionadas'}
              </span>
            </div>

            {isLoadingCourts ? (
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <Skeleton className="h-16 rounded-xl bg-[#17181C]" />
                <Skeleton className="h-16 rounded-xl bg-[#17181C]" />
              </div>
            ) : (
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                {courts.map((court) => {
                  const isSelected = selectedCourtIds.includes(court.id)
                  const courtConflict = quote?.conflicts.find((c) => c.courtId === court.id)
                  return (
                    <button
                      key={court.id}
                      type="button"
                      onClick={() => toggleCourt(court.id)}
                      className={cn(
                        'min-h-[60px] p-3.5 rounded-xl border text-left flex items-center justify-between gap-3 transition-all cursor-pointer',
                        isSelected && courtConflict
                          ? 'bg-red-950/30 border-red-500 text-white'
                          : isSelected
                          ? 'bg-[#258653]/15 border-[#258653] text-white'
                          : 'bg-[#17181C] border-[#31343E] text-[#F2F3F5] hover:border-[#9497A1]/60'
                      )}
                    >
                      <div className="min-w-0">
                        <p className="text-sm font-bold truncate">{court.name}</p>
                        <p className="text-[11px] text-[#9497A1] truncate">
                          {court.sports.map((s) => s.sportName).join(' · ') || court.surfaceType}
                        </p>
                      </div>
                      <div
                        className={cn(
                          'h-6 w-6 rounded-md border flex items-center justify-center shrink-0',
                          isSelected
                            ? 'bg-[#258653] border-[#258653] text-white'
                            : 'border-[#31343E] bg-[#22242B]'
                        )}
                      >
                        {isSelected && <Check className="h-4 w-4" strokeWidth={2.5} />}
                      </div>
                    </button>
                  )
                })}
              </div>
            )}
          </section>

          {/* Ajustes comerciales y pago inicial */}
          <section className="bg-[#22242B] border border-[#31343E] rounded-2xl p-5 space-y-5">
            <h2 className="text-sm font-headline font-bold text-[#F2F3F5]">
              Ajustes comerciales y condiciones
            </h2>

            <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
              <div className="space-y-1.5">
                <label htmlFor="event-surcharge" className="text-xs font-bold text-[#9497A1] block">
                  Recargo (%)
                </label>
                <div className="relative">
                  <NumericInput
                    id="event-surcharge"
                    value={surchargePercentage}
                    onChange={(val) => setSurchargePercentage(Math.max(0, val))}
                    allowZero
                    className="w-full min-h-[44px] pl-3.5 pr-9 py-2 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] outline-none focus:border-[#258653]"
                  />
                  <Percent className="h-4 w-4 text-[#9497A1] absolute right-3 top-1/2 -translate-y-1/2 pointer-events-none" />
                </div>
              </div>

              <div className="space-y-1.5">
                <label htmlFor="event-discount-type" className="text-xs font-bold text-[#9497A1] block">
                  Tipo de descuento
                </label>
                <select
                  id="event-discount-type"
                  value={discountType}
                  onChange={(e) => {
                    const next = e.target.value as EventDiscountType | 'none'
                    setDiscountType(next)
                    if (next === 'none') setDiscountValue(0)
                  }}
                  className="w-full min-h-[44px] px-3 py-2 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] outline-none focus:border-[#258653]"
                >
                  <option value="none">Sin descuento</option>
                  <option value="percentage">Porcentaje (%)</option>
                  <option value="fixed">Monto fijo ($)</option>
                </select>
              </div>

              <div className="space-y-1.5">
                <label htmlFor="event-discount-value" className="text-xs font-bold text-[#9497A1] block">
                  {discountType === 'percentage' ? 'Descuento (%)' : 'Descuento ($)'}
                </label>
                <NumericInput
                  id="event-discount-value"
                  disabled={discountType === 'none'}
                  value={discountType === 'none' ? 0 : discountValue}
                  onChange={(val) => setDiscountValue(Math.max(0, val))}
                  allowZero
                  className="w-full min-h-[44px] px-3.5 py-2 rounded-xl bg-[#17181C] border border-[#31343E] disabled:opacity-40 text-base sm:text-sm text-[#F2F3F5] outline-none focus:border-[#258653]"
                />
              </div>
            </div>

            {mode === 'create' && (
              <div className="pt-4 border-t border-[#31343E] grid grid-cols-1 sm:grid-cols-2 gap-4">
                <div className="space-y-1.5">
                  <label htmlFor="event-initial-payment" className="text-xs font-bold text-[#9497A1] block">
                    Seña o pago inicial (opcional)
                  </label>
                  <div className="relative">
                    <DollarSign className="h-4 w-4 text-[#9497A1] absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none" />
                    <NumericInput
                      id="event-initial-payment"
                      value={initialPaymentAmount}
                      onChange={(val) => setInitialPaymentAmount(Math.max(0, val))}
                      allowZero
                      className="w-full min-h-[44px] pl-9 pr-3.5 py-2 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] outline-none focus:border-[#258653]"
                    />
                  </div>
                </div>

                <div className="space-y-1.5">
                  <label htmlFor="event-payment-method" className="text-xs font-bold text-[#9497A1] block">
                    Medio de pago inicial
                  </label>
                  <select
                    id="event-payment-method"
                    value={initialPaymentMethod}
                    disabled={initialPaymentAmount <= 0}
                    onChange={(e) => setInitialPaymentMethod(e.target.value as EventPaymentMethod)}
                    className="w-full min-h-[44px] px-3 py-2 rounded-xl bg-[#17181C] border border-[#31343E] disabled:opacity-40 text-base sm:text-sm text-[#F2F3F5] outline-none focus:border-[#258653]"
                  >
                    <option value="cash">Efectivo</option>
                    <option value="transfer">Transferencia</option>
                    <option value="card">Tarjeta</option>
                    <option value="mercadopago">Mercado Pago</option>
                  </select>
                </div>
              </div>
            )}

            <div className="space-y-1.5">
              <label htmlFor="event-notes" className="text-xs font-bold text-[#9497A1] block">
                Observaciones internas (opcional)
              </label>
              <textarea
                id="event-notes"
                rows={3}
                value={notes}
                onChange={(e) => setNotes(e.target.value)}
                placeholder="Requisitos de iluminación, catering, armado especial o notas operativas"
                maxLength={2000}
                className="w-full px-3.5 py-2.5 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] outline-none focus:border-[#258653] resize-none"
              />
            </div>
          </section>

          {formError && (
            <div className="p-3.5 rounded-xl bg-red-950/40 border border-red-500/40 text-xs font-semibold text-red-200">
              {formError}
            </div>
          )}

          {/* Botones de acción */}
          <div className="flex flex-wrap items-center justify-end gap-3">
            <Link
              to={mode === 'edit' && id ? `/admin/events/${id}` : '/admin/events'}
              className="min-h-[44px] px-5 py-2.5 rounded-xl bg-[#22242B] border border-[#31343E] text-xs font-bold text-[#F2F3F5] hover:bg-[#2B2E36] inline-flex items-center"
            >
              Cancelar
            </Link>
            <button
              type="submit"
              disabled={isSubmitting || Boolean(quote?.hasConflicts) || !scheduleValidation.isValid}
              className="min-h-[44px] px-6 py-2.5 rounded-xl bg-[#258653] hover:bg-[#1E6E44] disabled:opacity-50 text-xs font-bold text-white inline-flex items-center gap-2 transition-colors cursor-pointer"
            >
              <CalendarRange className="h-4 w-4" strokeWidth={2} />
              <span>
                {isSubmitting
                  ? 'Guardando...'
                  : mode === 'edit'
                  ? 'Guardar cambios y reprogramar'
                  : 'Confirmar evento y reservar canchas'}
              </span>
            </button>
          </div>
        </div>

        {/* Columna lateral de cotización en vivo */}
        <div className="xl:col-span-1">
          <EventPricingSummaryCard
            quote={quote}
            isLoading={isQuoting}
            errorMessage={quoteErrorMessage}
            selectedCourtsCount={selectedCourtIds.length}
          />
        </div>
      </form>
    </div>
  )
}

export const CreateEventPage: React.FC = () => <EventFormPage mode="create" />
export const EditEventPage: React.FC = () => <EventFormPage mode="edit" />
