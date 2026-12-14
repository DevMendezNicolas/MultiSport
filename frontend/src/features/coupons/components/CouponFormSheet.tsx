import React, { useMemo, useState } from 'react'
import {
  Check,
  Dumbbell,
  Lock,
  Percent,
  DollarSign,
  Search,
  Sparkles,
  TicketPercent,
  Users,
  X,
} from 'lucide-react'
import { Sheet, SheetBody, SheetFooter, SheetHeader } from '@/components/ui/sheet'
import { NumericInput } from '@/components/ui/numeric-input'
import { cn } from '@/lib/utils'
import { useSportsCatalog } from '@/features/sports'
import { useCustomersList } from '@/features/customers'
import { useCreateCoupon, useUpdateCoupon } from '../hooks/useCoupons'
import {
  argentinaLocalToUtcIso,
  getTodayArgentinaDateString,
  utcIsoToArgentinaParts,
} from '../utils/couponPricing'
import type { CouponDiscountType, CouponSummaryDto, CreateCouponRequest } from '../types'

interface CouponFormSheetProps {
  isOpen: boolean
  onClose: () => void
  coupon: CouponSummaryDto | null
}

interface SelectedCustomerChip {
  id: string
  name: string
  phone: string
}

const generateRandomCode = (): string => {
  const chars = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789'
  let out = 'PROMO-'
  for (let i = 0; i < 6; i += 1) {
    out += chars[Math.floor(Math.random() * chars.length)]
  }
  return out
}

const CouponFormBody: React.FC<{
  coupon: CouponSummaryDto | null
  onClose: () => void
}> = ({ coupon, onClose }) => {
  const isEditing = Boolean(coupon)
  const hasRedemptions = Boolean(coupon && coupon.totalRedemptionsCount > 0)

  const initialFromParts = coupon
    ? utcIsoToArgentinaParts(coupon.validFrom)
    : { date: getTodayArgentinaDateString(), time: '00:00' }

  const initialUntilParts = coupon?.validUntil
    ? utcIsoToArgentinaParts(coupon.validUntil)
    : { date: '', time: '23:59' }

  const [code, setCode] = useState(coupon?.code ?? '')
  const [name, setName] = useState(coupon?.name ?? '')
  const [description, setDescription] = useState(coupon?.description ?? '')
  const [discountType, setDiscountType] = useState<CouponDiscountType>(
    coupon?.discountType ?? 'percentage'
  )
  const [discountValue, setDiscountValue] = useState<number>(coupon?.discountValue ?? 10)

  const [validFromDate, setValidFromDate] = useState(initialFromParts.date)
  const [validFromTime, setValidFromTime] = useState(
    coupon?.hasTimeWindow ? initialFromParts.time : '00:00'
  )
  const [validUntilDate, setValidUntilDate] = useState(initialUntilParts.date)
  const [validUntilTime, setValidUntilTime] = useState(
    coupon?.hasTimeWindow && coupon.validUntil ? initialUntilParts.time : '23:59'
  )
  const [hasTimeWindow, setHasTimeWindow] = useState(coupon?.hasTimeWindow ?? false)

  const [isSportRestricted, setIsSportRestricted] = useState(coupon?.isSportRestricted ?? false)
  const [selectedSportIds, setSelectedSportIds] = useState<string[]>(
    coupon?.sports.map((s) => s.sportId) ?? []
  )

  const [isCustomerRestricted, setIsCustomerRestricted] = useState(
    coupon?.isCustomerRestricted ?? false
  )
  const [selectedCustomers, setSelectedCustomers] = useState<SelectedCustomerChip[]>(
    coupon?.customers.map((c) => ({
      id: c.customerId,
      name: c.name,
      phone: c.phone,
    })) ?? []
  )
  const [customerSearch, setCustomerSearch] = useState('')

  const [maxUsesTotalStr, setMaxUsesTotalStr] = useState(
    coupon?.maxUsesTotal != null ? String(coupon.maxUsesTotal) : ''
  )
  const [maxUsesPerCustomerStr, setMaxUsesPerCustomerStr] = useState(
    coupon?.maxUsesPerCustomer != null ? String(coupon.maxUsesPerCustomer) : ''
  )
  const [formError, setFormError] = useState<string | null>(null)

  const { data: sportsCatalog } = useSportsCatalog()
  const enabledSports = useMemo(
    () => sportsCatalog?.enabledSports ?? [],
    [sportsCatalog]
  )

  const { data: customersSearchData, isLoading: isLoadingCustomers } = useCustomersList({
    query: customerSearch,
    isActive: true,
    sortBy: 'name',
    sortDir: 'asc',
    page: 1,
    pageSize: 8,
  })

  const createMutation = useCreateCoupon()
  const updateMutation = useUpdateCoupon()
  const isSubmitting = createMutation.isPending || updateMutation.isPending

  const toggleSport = (sportId: string) => {
    setSelectedSportIds((prev) =>
      prev.includes(sportId) ? prev.filter((id) => id !== sportId) : [...prev, sportId]
    )
  }

  const addCustomer = (customer: SelectedCustomerChip) => {
    setSelectedCustomers((prev) =>
      prev.some((c) => c.id === customer.id) ? prev : [...prev, customer]
    )
  }

  const removeCustomer = (customerId: string) => {
    setSelectedCustomers((prev) => prev.filter((c) => c.id !== customerId))
  }

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setFormError(null)

    const cleanCode = code.trim().toUpperCase()
    if (cleanCode.length < 3) {
      setFormError('El código debe tener al menos 3 caracteres.')
      return
    }
    if (!name.trim()) {
      setFormError('Ingresá un nombre descriptivo para el cupón.')
      return
    }
    if (discountValue <= 0) {
      setFormError('El valor del descuento debe ser mayor a 0.')
      return
    }
    if (discountType === 'percentage' && discountValue > 100) {
      setFormError('El descuento porcentual no puede superar el 100%.')
      return
    }
    if (!validFromDate) {
      setFormError('Indicá la fecha de inicio de vigencia.')
      return
    }

    const validFromIso = argentinaLocalToUtcIso(
      validFromDate,
      hasTimeWindow ? validFromTime : '00:00',
      false
    )
    const validUntilIso = validUntilDate
      ? argentinaLocalToUtcIso(
          validUntilDate,
          hasTimeWindow ? validUntilTime : '23:59',
          !hasTimeWindow
        )
      : null

    if (validUntilIso && new Date(validUntilIso).getTime() < new Date(validFromIso).getTime()) {
      setFormError('La fecha de fin de vigencia no puede ser anterior al inicio.')
      return
    }

    if (isSportRestricted && selectedSportIds.length === 0) {
      setFormError('Seleccioná al menos un deporte o marcá "Todos los deportes".')
      return
    }

    if (isCustomerRestricted && selectedCustomers.length === 0) {
      setFormError('Seleccioná al menos un cliente para un cupón exclusivo.')
      return
    }

    const parsedMaxTotal =
      maxUsesTotalStr.trim() !== '' ? Number.parseInt(maxUsesTotalStr, 10) : null
    const parsedMaxPerCustomer =
      maxUsesPerCustomerStr.trim() !== ''
        ? Number.parseInt(maxUsesPerCustomerStr, 10)
        : null

    if (parsedMaxTotal !== null && (Number.isNaN(parsedMaxTotal) || parsedMaxTotal < 1)) {
      setFormError('El límite global de usos debe ser un entero mayor o igual a 1.')
      return
    }
    if (
      parsedMaxPerCustomer !== null &&
      (Number.isNaN(parsedMaxPerCustomer) || parsedMaxPerCustomer < 1)
    ) {
      setFormError('El límite de usos por cliente debe ser un entero mayor o igual a 1.')
      return
    }
    if (
      parsedMaxTotal !== null &&
      parsedMaxPerCustomer !== null &&
      parsedMaxPerCustomer > parsedMaxTotal
    ) {
      setFormError('El límite por cliente no puede superar el límite global total.')
      return
    }

    const payload: CreateCouponRequest = {
      code: cleanCode,
      name: name.trim(),
      description: description.trim() || null,
      discountType,
      discountValue,
      validFrom: validFromIso,
      validUntil: validUntilIso,
      hasTimeWindow,
      isSportRestricted,
      sportIds: isSportRestricted ? selectedSportIds : null,
      isCustomerRestricted,
      customerIds: isCustomerRestricted ? selectedCustomers.map((c) => c.id) : null,
      maxUsesTotal: parsedMaxTotal,
      maxUsesPerCustomer: parsedMaxPerCustomer,
    }

    try {
      if (isEditing && coupon) {
        await updateMutation.mutateAsync({ id: coupon.id, payload })
      } else {
        await createMutation.mutateAsync(payload)
      }
      onClose()
    } catch {
      // Error notificado vía toast en el hook
    }
  }

  return (
    <form onSubmit={handleSubmit} className="flex flex-col h-full">
      <SheetHeader onClose={onClose}>
        <div className="flex items-center gap-3">
          <div className="h-10 w-10 rounded-xl bg-[#22242B] border border-[#31343E] flex items-center justify-center text-[#258653]">
            <TicketPercent className="h-5 w-5" strokeWidth={1.75} />
          </div>
          <div>
            <h2 className="text-lg font-headline font-bold text-[#F2F3F5] leading-tight">
              {isEditing ? `Editar Cupón ${coupon?.code}` : 'Nuevo Cupón de Descuento'}
            </h2>
            <p className="text-sm text-[#9497A1] mt-0.5">
              {isEditing
                ? 'Ajustá vigencia, límites o destinatarios sin alterar turnos previos'
                : 'Configurá beneficio, vigencia, deportes y alcance de clientes'}
            </p>
          </div>
        </div>
      </SheetHeader>

      <SheetBody className="space-y-6 bg-[#17181C] text-[#F2F3F5]">
        {hasRedemptions && (
          <div className="p-3.5 rounded-xl bg-amber-500/10 border border-amber-500/30 flex items-start gap-2.5 text-sm text-amber-200">
            <Lock className="h-4 w-4 shrink-0 mt-0.5 text-amber-400" strokeWidth={2} />
            <span>
              Este cupón ya registra canjes ({coupon?.totalRedemptionsCount}). El código, tipo y
              valor del descuento están bloqueados para preservar la trazabilidad contable.
            </span>
          </div>
        )}

        {formError && (
          <div className="p-3.5 rounded-xl bg-red-500/10 border border-red-500/40 text-sm text-red-300 font-medium">
            {formError}
          </div>
        )}

        {/* Identificación */}
        <div className="space-y-4">
          <div>
            <div className="flex items-center justify-between mb-1.5">
              <label className="text-sm font-bold text-[#F2F3F5]">Código del cupón *</label>
              {!hasRedemptions && (
                <button
                  type="button"
                  onClick={() => setCode(generateRandomCode())}
                  className="text-sm font-semibold text-[#4ADE80] hover:text-[#258653] inline-flex items-center gap-1 cursor-pointer"
                >
                  <Sparkles className="h-3.5 w-3.5" strokeWidth={2} />
                  <span>Generar código</span>
                </button>
              )}
            </div>
            <input
              type="text"
              required
              disabled={hasRedemptions}
              maxLength={40}
              value={code}
              onChange={(e) =>
                setCode(e.target.value.replace(/[^A-Za-z0-9_-]/g, '').toUpperCase())
              }
              placeholder="Ej: VERANO20"
              className="w-full min-h-[44px] px-3.5 py-2.5 rounded-xl border border-[#31343E] bg-[#22242B] text-base sm:text-sm font-mono font-bold tracking-wider text-[#F2F3F5] placeholder:text-[#6C707E] focus:border-[#258653] outline-hidden disabled:opacity-60 disabled:cursor-not-allowed"
            />
          </div>

          <div>
            <label className="block text-sm font-bold text-[#F2F3F5] mb-1.5">
              Nombre descriptivo *
            </label>
            <input
              type="text"
              required
              maxLength={120}
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder="Ej: Descuento Clientes Frecuentes Pádel"
              className="w-full min-h-[44px] px-3.5 py-2.5 rounded-xl border border-[#31343E] bg-[#22242B] text-base sm:text-sm text-[#F2F3F5] placeholder:text-[#6C707E] focus:border-[#258653] outline-hidden"
            />
          </div>

          <div>
            <label className="block text-sm font-bold text-[#F2F3F5] mb-1.5">
              Descripción u observaciones
            </label>
            <textarea
              rows={2}
              maxLength={500}
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              placeholder="Notas internas sobre la promoción..."
              className="w-full px-3.5 py-2.5 rounded-xl border border-[#31343E] bg-[#22242B] text-base sm:text-sm text-[#F2F3F5] placeholder:text-[#6C707E] focus:border-[#258653] outline-hidden"
            />
          </div>
        </div>

        {/* Tipo y valor de descuento */}
        <div className="p-4 rounded-xl bg-[#22242B] border border-[#31343E] space-y-4">
          <span className="block text-sm font-bold text-[#F2F3F5]">Beneficio del cupón</span>

          <div className="grid grid-cols-2 gap-2.5">
            <button
              type="button"
              disabled={hasRedemptions}
              onClick={() => setDiscountType('percentage')}
              className={cn(
                'min-h-[44px] px-3 py-2.5 rounded-xl border text-sm font-bold flex items-center justify-center gap-2 transition-all cursor-pointer disabled:opacity-60 disabled:cursor-not-allowed',
                discountType === 'percentage'
                  ? 'border-[#258653] bg-[#258653]/20 text-[#4ADE80]'
                  : 'border-[#31343E] bg-[#17181C] text-[#9497A1] hover:text-[#F2F3F5]'
              )}
            >
              <Percent className="h-4 w-4" strokeWidth={2} />
              <span>Porcentaje (%)</span>
            </button>
            <button
              type="button"
              disabled={hasRedemptions}
              onClick={() => setDiscountType('fixed_amount')}
              className={cn(
                'min-h-[44px] px-3 py-2.5 rounded-xl border text-sm font-bold flex items-center justify-center gap-2 transition-all cursor-pointer disabled:opacity-60 disabled:cursor-not-allowed',
                discountType === 'fixed_amount'
                  ? 'border-[#258653] bg-[#258653]/20 text-[#4ADE80]'
                  : 'border-[#31343E] bg-[#17181C] text-[#9497A1] hover:text-[#F2F3F5]'
              )}
            >
              <DollarSign className="h-4 w-4" strokeWidth={2} />
              <span>Monto Fijo ($)</span>
            </button>
          </div>

          <div>
            <label className="block text-sm font-semibold text-[#9497A1] mb-1.5">
              {discountType === 'percentage'
                ? 'Porcentaje de descuento (1 a 100%, redondeo a $100)'
                : 'Importe fijo a descontar en pesos ($ ARS)'}
            </label>
            <NumericInput
              min="1"
              max={discountType === 'percentage' ? '100' : undefined}
              disabled={hasRedemptions}
              value={discountValue}
              onChange={(val) => setDiscountValue(Math.max(0, val))}
              className="w-full min-h-[44px] px-3.5 py-2.5 rounded-xl border border-[#31343E] bg-[#17181C] text-base sm:text-sm font-mono font-bold text-[#F2F3F5] focus:border-[#258653] outline-hidden disabled:opacity-60 disabled:cursor-not-allowed"
            />
          </div>
        </div>

        {/* Vigencia temporal */}
        <div className="p-4 rounded-xl bg-[#22242B] border border-[#31343E] space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <span className="text-sm font-bold text-[#F2F3F5]">Vigencia temporal</span>
            <label className="inline-flex items-center gap-2 text-sm text-[#9497A1] cursor-pointer">
              <input
                type="checkbox"
                checked={hasTimeWindow}
                onChange={(e) => setHasTimeWindow(e.target.checked)}
                className="h-4 w-4 rounded accent-[#258653] cursor-pointer"
              />
              <span>Definir horario exacto</span>
            </label>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <label className="block text-sm font-semibold text-[#9497A1] mb-1">
                Vigente desde *
              </label>
              <input
                type="date"
                required
                value={validFromDate}
                onChange={(e) => setValidFromDate(e.target.value)}
                className="w-full min-h-[44px] px-3 py-2 rounded-xl border border-[#31343E] bg-[#17181C] text-base sm:text-sm text-[#F2F3F5] focus:border-[#258653] outline-hidden"
              />
              {hasTimeWindow && (
                <input
                  type="time"
                  value={validFromTime}
                  onChange={(e) => setValidFromTime(e.target.value)}
                  className="mt-2 w-full min-h-[44px] px-3 py-2 rounded-xl border border-[#31343E] bg-[#17181C] text-base sm:text-sm text-[#F2F3F5] focus:border-[#258653] outline-hidden"
                />
              )}
            </div>

            <div>
              <label className="block text-sm font-semibold text-[#9497A1] mb-1">
                Vigente hasta (opcional)
              </label>
              <input
                type="date"
                min={validFromDate || undefined}
                value={validUntilDate}
                onChange={(e) => setValidUntilDate(e.target.value)}
                className="w-full min-h-[44px] px-3 py-2 rounded-xl border border-[#31343E] bg-[#17181C] text-base sm:text-sm text-[#F2F3F5] focus:border-[#258653] outline-hidden"
              />
              {hasTimeWindow && validUntilDate && (
                <input
                  type="time"
                  value={validUntilTime}
                  onChange={(e) => setValidUntilTime(e.target.value)}
                  className="mt-2 w-full min-h-[44px] px-3 py-2 rounded-xl border border-[#31343E] bg-[#17181C] text-base sm:text-sm text-[#F2F3F5] focus:border-[#258653] outline-hidden"
                />
              )}
            </div>
          </div>

          <p className="text-sm text-[#9497A1]">
            {hasTimeWindow
              ? 'Horario interpretado en hora oficial Argentina (UTC-3).'
              : 'Sin horario exacto: rige el día completo (00:00 hs a 23:59 hs Argentina).'}
          </p>
        </div>

        {/* Deportes */}
        <div className="p-4 rounded-xl bg-[#22242B] border border-[#31343E] space-y-3">
          <div className="flex items-center gap-2 text-sm font-bold text-[#F2F3F5]">
            <Dumbbell className="h-4 w-4 text-[#258653]" strokeWidth={2} />
            <span>Deportes habilitados</span>
          </div>

          <div className="grid grid-cols-2 gap-2">
            <button
              type="button"
              onClick={() => setIsSportRestricted(false)}
              className={cn(
                'min-h-[44px] px-3 py-2 rounded-xl border text-sm font-bold transition-all cursor-pointer',
                !isSportRestricted
                  ? 'border-[#258653] bg-[#258653]/20 text-[#4ADE80]'
                  : 'border-[#31343E] bg-[#17181C] text-[#9497A1] hover:text-[#F2F3F5]'
              )}
            >
              Todos los deportes
            </button>
            <button
              type="button"
              onClick={() => setIsSportRestricted(true)}
              className={cn(
                'min-h-[44px] px-3 py-2 rounded-xl border text-sm font-bold transition-all cursor-pointer',
                isSportRestricted
                  ? 'border-[#258653] bg-[#258653]/20 text-[#4ADE80]'
                  : 'border-[#31343E] bg-[#17181C] text-[#9497A1] hover:text-[#F2F3F5]'
              )}
            >
              Deportes específicos
            </button>
          </div>

          {isSportRestricted && (
            <div className="flex flex-wrap gap-2 pt-1">
              {enabledSports.map((sport) => {
                const selected = selectedSportIds.includes(sport.id)
                return (
                  <button
                    key={sport.id}
                    type="button"
                    onClick={() => toggleSport(sport.id)}
                    className={cn(
                      'min-h-[40px] px-3 py-1.5 rounded-lg border text-sm font-semibold transition-all cursor-pointer inline-flex items-center gap-1.5',
                      selected
                        ? 'border-[#258653] bg-[#258653] text-white'
                        : 'border-[#31343E] bg-[#17181C] text-[#9497A1] hover:text-[#F2F3F5]'
                    )}
                  >
                    {selected && <Check className="h-3.5 w-3.5" strokeWidth={2.25} />}
                    <span>{sport.name}</span>
                  </button>
                )
              })}
            </div>
          )}
        </div>

        {/* Clientes y Límites de Uso */}
        <div className="p-4 rounded-xl bg-[#22242B] border border-[#31343E] space-y-4">
          <div className="flex items-center gap-2 text-sm font-bold text-[#F2F3F5]">
            <Users className="h-4 w-4 text-[#258653]" strokeWidth={2} />
            <span>Destinatarios y límites de uso</span>
          </div>

          <div className="grid grid-cols-2 gap-2">
            <button
              type="button"
              onClick={() => setIsCustomerRestricted(false)}
              className={cn(
                'min-h-[44px] px-3 py-2 rounded-xl border text-sm font-bold transition-all cursor-pointer',
                !isCustomerRestricted
                  ? 'border-[#258653] bg-[#258653]/20 text-[#4ADE80]'
                  : 'border-[#31343E] bg-[#17181C] text-[#9497A1] hover:text-[#F2F3F5]'
              )}
            >
              General (todos)
            </button>
            <button
              type="button"
              onClick={() => setIsCustomerRestricted(true)}
              className={cn(
                'min-h-[44px] px-3 py-2 rounded-xl border text-sm font-bold transition-all cursor-pointer',
                isCustomerRestricted
                  ? 'border-[#258653] bg-[#258653]/20 text-[#4ADE80]'
                  : 'border-[#31343E] bg-[#17181C] text-[#9497A1] hover:text-[#F2F3F5]'
              )}
            >
              Clientes exclusivos
            </button>
          </div>

          {isCustomerRestricted && (
            <div className="space-y-3">
              <div className="relative">
                <Search className="absolute left-3 top-3 h-4 w-4 text-[#9497A1]" strokeWidth={1.75} />
                <input
                  type="text"
                  value={customerSearch}
                  onChange={(e) => setCustomerSearch(e.target.value)}
                  placeholder="Buscar cliente por nombre o teléfono..."
                  className="w-full min-h-[44px] pl-9 pr-3 py-2 rounded-xl border border-[#31343E] bg-[#17181C] text-base sm:text-sm text-[#F2F3F5] placeholder:text-[#6C707E] focus:border-[#258653] outline-hidden"
                />
              </div>

              {/* Resultados de búsqueda */}
              {!isLoadingCustomers && customersSearchData && customersSearchData.items.length > 0 && (
                <div className="max-h-40 overflow-y-auto rounded-xl border border-[#31343E] bg-[#17181C] divide-y divide-[#31343E]/60">
                  {customersSearchData.items.map((c) => {
                    const isPicked = selectedCustomers.some((sc) => sc.id === c.id)
                    return (
                      <button
                        key={c.id}
                        type="button"
                        onClick={() =>
                          isPicked
                            ? removeCustomer(c.id)
                            : addCustomer({ id: c.id, name: c.name, phone: c.phone })
                        }
                        className="w-full px-3 py-2 text-left text-sm flex items-center justify-between hover:bg-[#22242B] transition-colors cursor-pointer"
                      >
                        <div className="min-w-0">
                          <span className="font-semibold text-[#F2F3F5] block truncate">
                            {c.name}
                          </span>
                          <span className="text-sm text-[#9497A1] font-mono">{c.phone}</span>
                        </div>
                        <span
                          className={cn(
                            'px-2.5 py-1 rounded-md text-sm font-bold border',
                            isPicked
                              ? 'bg-[#258653]/20 border-[#258653] text-[#4ADE80]'
                              : 'bg-[#22242B] border-[#31343E] text-[#9497A1]'
                          )}
                        >
                          {isPicked ? 'Seleccionado' : 'Agregar'}
                        </span>
                      </button>
                    )
                  })}
                </div>
              )}

              {/* Chips de clientes seleccionados */}
              {selectedCustomers.length > 0 && (
                <div className="flex flex-wrap gap-2">
                  {selectedCustomers.map((sc) => (
                    <span
                      key={sc.id}
                      className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-lg bg-[#258653]/15 border border-[#258653]/40 text-sm text-[#F2F3F5]"
                    >
                      <span className="font-semibold">{sc.name}</span>
                      <button
                        type="button"
                        onClick={() => removeCustomer(sc.id)}
                        aria-label={`Quitar a ${sc.name}`}
                        className="text-[#9497A1] hover:text-red-400 cursor-pointer"
                      >
                        <X className="h-3.5 w-3.5" strokeWidth={2} />
                      </button>
                    </span>
                  ))}
                </div>
              )}
            </div>
          )}

          {/* Límites de usos */}
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 pt-1">
            <div>
              <label className="block text-sm font-semibold text-[#9497A1] mb-1">
                Usos por cliente (opcional)
              </label>
              <input
                type="number"
                min={1}
                step={1}
                value={maxUsesPerCustomerStr}
                onChange={(e) => setMaxUsesPerCustomerStr(e.target.value)}
                placeholder="Sin límite por cliente"
                className="w-full min-h-[44px] px-3 py-2 rounded-xl border border-[#31343E] bg-[#17181C] text-base sm:text-sm text-[#F2F3F5] placeholder:text-[#6C707E] focus:border-[#258653] outline-hidden"
              />
              <span className="text-sm text-[#9497A1] mt-1 block">
                {isCustomerRestricted
                  ? 'Cada cliente asignado recibe esta cantidad individual.'
                  : 'Tope máximo por cada persona que lo utilice.'}
              </span>
            </div>

            <div>
              <label className="block text-sm font-semibold text-[#9497A1] mb-1">
                Usos totales globales (opcional)
              </label>
              <input
                type="number"
                min={1}
                step={1}
                value={maxUsesTotalStr}
                onChange={(e) => setMaxUsesTotalStr(e.target.value)}
                placeholder="Sin tope global"
                className="w-full min-h-[44px] px-3 py-2 rounded-xl border border-[#31343E] bg-[#17181C] text-base sm:text-sm text-[#F2F3F5] placeholder:text-[#6C707E] focus:border-[#258653] outline-hidden"
              />
              <span className="text-sm text-[#9497A1] mt-1 block">
                Cantidad máxima acumulada en todo el complejo.
              </span>
            </div>
          </div>
        </div>
      </SheetBody>

      <SheetFooter>
        <button
          type="button"
          disabled={isSubmitting}
          onClick={onClose}
          className="w-full sm:w-auto min-h-[44px] px-5 py-2.5 rounded-xl border border-[#31343E] text-sm font-bold uppercase tracking-wider text-[#9497A1] bg-[#22242B] hover:text-[#F2F3F5] transition-colors cursor-pointer"
        >
          Cancelar
        </button>
        <button
          type="submit"
          disabled={isSubmitting}
          className="w-full sm:w-auto min-h-[44px] px-6 py-2.5 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-sm font-bold uppercase tracking-wider transition-colors shadow-sm disabled:opacity-50 cursor-pointer inline-flex items-center justify-center gap-2"
        >
          <Check className="h-4 w-4" strokeWidth={2} />
          <span>
            {isSubmitting
              ? 'Guardando...'
              : isEditing
                ? 'Guardar Cambios'
                : 'Crear Cupón'}
          </span>
        </button>
      </SheetFooter>
    </form>
  )
}

export const CouponFormSheet: React.FC<CouponFormSheetProps> = ({
  isOpen,
  onClose,
  coupon,
}) => {
  return (
    <Sheet isOpen={isOpen} onClose={onClose} side="right">
      {isOpen && (
        <CouponFormBody
          key={coupon ? `${coupon.id}-${coupon.activeRedemptionsCount}` : 'new-coupon'}
          coupon={coupon}
          onClose={onClose}
        />
      )}
    </Sheet>
  )
}
