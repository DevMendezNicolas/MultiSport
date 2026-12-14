import React, { useState } from 'react'
import {
  Ban,
  ChevronLeft,
  ChevronRight,
  Dumbbell,
  Eye,
  Pencil,
  Plus,
  Search,
  TicketPercent,
  Users,
} from 'lucide-react'
import { AlertDialog } from '@/components/ui/alert-dialog'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import { useCancelCoupon, useCouponsList } from '../hooks/useCoupons'
import {
  formatCouponValidityDate,
  formatDiscountLabel,
} from '../utils/couponPricing'
import { CouponStatusBadge } from '../components/CouponStatusBadge'
import { CouponFormSheet } from '../components/CouponFormSheet'
import { CouponDetailSheet } from '../components/CouponDetailSheet'
import type { CouponStatusFilter, CouponSummaryDto } from '../types'

const PAGE_SIZE = 10

const STATUS_TABS: { key: CouponStatusFilter; label: string }[] = [
  { key: 'all', label: 'Todos (vigentes primero)' },
  { key: 'active', label: 'Vigentes y Programados' },
  { key: 'inactive', label: 'Caducados / Cancelados' },
]

export const CouponsManagementPage: React.FC = () => {
  const [searchQuery, setSearchQuery] = useState('')
  const [statusFilter, setStatusFilter] = useState<CouponStatusFilter>('all')
  const [page, setPage] = useState(1)

  const [isFormOpen, setIsFormOpen] = useState(false)
  const [editingCoupon, setEditingCoupon] = useState<CouponSummaryDto | null>(null)
  const [detailCouponId, setDetailCouponId] = useState<string | null>(null)
  const [cancellingCoupon, setCancellingCoupon] = useState<CouponSummaryDto | null>(null)

  const { data, isLoading } = useCouponsList({
    query: searchQuery,
    statusFilter,
    page,
    pageSize: PAGE_SIZE,
  })

  const cancelMutation = useCancelCoupon()
  const totalPages = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1

  const handleOpenCreate = () => {
    setEditingCoupon(null)
    setIsFormOpen(true)
  }

  const handleOpenEdit = (coupon: CouponSummaryDto) => {
    setEditingCoupon(coupon)
    setIsFormOpen(true)
  }

  const handleConfirmCancel = async () => {
    if (!cancellingCoupon) return
    await cancelMutation.mutateAsync({
      id: cancellingCoupon.id,
      payload: { reason: 'Baja definitiva desde panel de cupones' },
    })
    setCancellingCoupon(null)
  }

  const canEdit = (c: CouponSummaryDto) => c.effectiveStatus !== 'cancelled'
  const canCancel = (c: CouponSummaryDto) => c.effectiveStatus !== 'cancelled'

  const renderUsageText = (c: CouponSummaryDto) => {
    const parts: string[] = []
    if (c.maxUsesTotal != null) {
      parts.push(`${c.activeRedemptionsCount} / ${c.maxUsesTotal} totales`)
    } else {
      parts.push(`${c.activeRedemptionsCount} uso(s)`)
    }
    if (c.maxUsesPerCustomer != null) {
      parts.push(`máx. ${c.maxUsesPerCustomer}/cliente`)
    }
    return parts.join(' · ')
  }

  return (
    <div className="p-4 sm:p-6 lg:p-8 space-y-6 bg-[#17181C] text-[#F2F3F5] min-h-full">
      {/* Cabecera */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4 border-b border-[#31343E] pb-4">
        <div>
          <h1 className="text-2xl sm:text-3xl font-headline font-black uppercase tracking-tight text-[#F2F3F5]">
            Cupones de Descuento
          </h1>
          <p className="text-sm text-[#9497A1] mt-1">
            Gestioná promociones vigentes, exclusivas por cliente o disciplina y consultá el historial completo
          </p>
        </div>

        <button
          type="button"
          onClick={handleOpenCreate}
          className="min-h-[44px] px-5 py-2.5 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-sm font-bold uppercase tracking-wider inline-flex items-center justify-center gap-2 transition-colors shadow-sm cursor-pointer self-start sm:self-auto"
        >
          <Plus className="h-4 w-4" strokeWidth={2} />
          <span>Nuevo Cupón</span>
        </button>
      </div>

      {/* Barra de búsqueda y filtro */}
      <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3">
        <div className="relative flex-1 max-w-md">
          <Search
            className="absolute left-3.5 top-3 h-4 w-4 text-[#9497A1]"
            strokeWidth={1.75}
          />
          <input
            type="text"
            value={searchQuery}
            onChange={(e) => {
              setSearchQuery(e.target.value)
              setPage(1)
            }}
            placeholder="Buscar por código o nombre..."
            className="w-full min-h-[44px] pl-10 pr-4 py-2 rounded-xl bg-[#22242B] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] placeholder:text-[#6C707E] focus:border-[#258653] outline-hidden"
          />
        </div>

        <div className="flex flex-wrap gap-2">
          {STATUS_TABS.map((tab) => (
            <button
              key={tab.key}
              type="button"
              onClick={() => {
                setStatusFilter(tab.key)
                setPage(1)
              }}
              className={cn(
                'min-h-[44px] px-3.5 py-2 rounded-xl border text-sm font-semibold transition-all cursor-pointer',
                statusFilter === tab.key
                  ? 'border-[#258653] bg-[#258653]/20 text-[#4ADE80]'
                  : 'border-[#31343E] bg-[#22242B] text-[#9497A1] hover:text-[#F2F3F5]'
              )}
            >
              {tab.label}
            </button>
          ))}
        </div>
      </div>

      {/* Listado */}
      {isLoading ? (
        <div className="space-y-3">
          {Array.from({ length: 5 }).map((_, i) => (
            <Skeleton key={i} className="h-20 w-full rounded-xl bg-[#22242B]" />
          ))}
        </div>
      ) : !data || data.items.length === 0 ? (
        <div className="rounded-2xl bg-[#22242B] border border-[#31343E] p-10 text-center space-y-3">
          <div className="mx-auto h-12 w-12 rounded-xl bg-[#17181C] border border-[#31343E] flex items-center justify-center text-[#258653]">
            <TicketPercent className="h-6 w-6" strokeWidth={1.75} />
          </div>
          <h2 className="text-lg font-headline font-bold text-[#F2F3F5]">
            No se encontraron cupones
          </h2>
          <p className="text-sm text-[#9497A1] max-w-md mx-auto">
            {searchQuery || statusFilter !== 'all'
              ? 'Probá limpiar los filtros para ver todos los cupones del complejo.'
              : 'Creá tu primer cupón de descuento por porcentaje o monto fijo para aplicarlo en turnos.'}
          </p>
          {!searchQuery && statusFilter === 'all' && (
            <div className="pt-2">
              <button
                type="button"
                onClick={handleOpenCreate}
                className="min-h-[44px] px-5 py-2.5 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-sm font-bold uppercase tracking-wider inline-flex items-center gap-2 cursor-pointer"
              >
                <Plus className="h-4 w-4" strokeWidth={2} />
                <span>Crear primer cupón</span>
              </button>
            </div>
          )}
        </div>
      ) : (
        <div className="rounded-2xl bg-[#22242B] border border-[#31343E] overflow-hidden">
          {/* Vista tabla desktop */}
          <div className="hidden lg:block overflow-x-auto">
            <table className="w-full text-left border-collapse">
              <thead>
                <tr className="border-b border-[#31343E] bg-[#1B1D23] text-sm font-bold text-[#9497A1] uppercase">
                  <th className="py-3.5 px-4">Cupón</th>
                  <th className="py-3.5 px-4">Beneficio</th>
                  <th className="py-3.5 px-4">Vigencia</th>
                  <th className="py-3.5 px-4">Alcance y Usos</th>
                  <th className="py-3.5 px-4">Estado</th>
                  <th className="py-3.5 px-4 text-right">Acciones</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[#31343E]/70 text-sm">
                {data.items.map((c) => (
                  <tr
                    key={c.id}
                    className={cn(
                      'hover:bg-[#1D1F26] transition-colors',
                      c.effectiveStatus !== 'active' &&
                        c.effectiveStatus !== 'scheduled' &&
                        'opacity-75'
                    )}
                  >
                    <td className="py-3.5 px-4">
                      <span className="font-mono font-bold text-[#F2F3F5] block">{c.code}</span>
                      <span className="text-[#9497A1] block">{c.name}</span>
                    </td>
                    <td className="py-3.5 px-4">
                      <span className="font-mono font-bold text-[#4ADE80] text-base">
                        {formatDiscountLabel(c.discountType, c.discountValue)}
                      </span>
                    </td>
                    <td className="py-3.5 px-4 text-[#F2F3F5] whitespace-nowrap">
                      <span className="block">
                        Desde {formatCouponValidityDate(c.validFrom, c.hasTimeWindow)}
                      </span>
                      <span className="text-[#9497A1] block">
                        {c.validUntil
                          ? `Hasta ${formatCouponValidityDate(c.validUntil, c.hasTimeWindow)}`
                          : 'Sin vencimiento'}
                      </span>
                    </td>
                    <td className="py-3.5 px-4 space-y-1">
                      <div className="flex flex-wrap items-center gap-2 text-[#F2F3F5]">
                        <span className="inline-flex items-center gap-1">
                          <Dumbbell className="h-3.5 w-3.5 text-[#9497A1]" strokeWidth={1.75} />
                          {c.isSportRestricted
                            ? c.sports.map((s) => s.sportName).join(', ')
                            : 'Todos los deportes'}
                        </span>
                        <span className="text-[#31343E]">|</span>
                        <span className="inline-flex items-center gap-1">
                          <Users className="h-3.5 w-3.5 text-[#9497A1]" strokeWidth={1.75} />
                          {c.isCustomerRestricted
                            ? `${c.customers.length} cliente(s)`
                            : 'General'}
                        </span>
                      </div>
                      <div className="text-[#9497A1] font-mono">{renderUsageText(c)}</div>
                    </td>
                    <td className="py-3.5 px-4">
                      <CouponStatusBadge status={c.effectiveStatus} />
                    </td>
                    <td className="py-3.5 px-4">
                      <div className="flex items-center justify-end gap-2">
                        <button
                          type="button"
                          onClick={() => setDetailCouponId(c.id)}
                          aria-label={`Ver detalle de ${c.code}`}
                          className="min-h-[40px] px-3 rounded-lg bg-[#17181C] border border-[#31343E] hover:border-[#258653] text-sm font-semibold text-[#F2F3F5] inline-flex items-center gap-1.5 transition-colors cursor-pointer"
                        >
                          <Eye className="h-4 w-4" strokeWidth={1.75} />
                          <span>Detalle</span>
                        </button>
                        {canEdit(c) && (
                          <button
                            type="button"
                            onClick={() => handleOpenEdit(c)}
                            aria-label={`Editar ${c.code}`}
                            className="min-h-[40px] min-w-[40px] px-2.5 rounded-lg bg-[#17181C] border border-[#31343E] hover:border-[#258653] text-[#9497A1] hover:text-white inline-flex items-center justify-center transition-colors cursor-pointer"
                          >
                            <Pencil className="h-4 w-4" strokeWidth={1.75} />
                          </button>
                        )}
                        {canCancel(c) && (
                          <button
                            type="button"
                            onClick={() => setCancellingCoupon(c)}
                            aria-label={`Dar de baja ${c.code}`}
                            className="min-h-[40px] min-w-[40px] px-2.5 rounded-lg bg-[#17181C] border border-[#31343E] hover:border-red-500/60 text-[#9497A1] hover:text-red-400 inline-flex items-center justify-center transition-colors cursor-pointer"
                          >
                            <Ban className="h-4 w-4" strokeWidth={1.75} />
                          </button>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          {/* Vista tarjetas mobile/tablet */}
          <div className="lg:hidden divide-y divide-[#31343E]">
            {data.items.map((c) => (
              <div
                key={c.id}
                className={cn(
                  'p-4 space-y-3',
                  c.effectiveStatus !== 'active' &&
                    c.effectiveStatus !== 'scheduled' &&
                    'opacity-80'
                )}
              >
                <div className="flex items-start justify-between gap-2">
                  <div className="min-w-0">
                    <span className="font-mono font-bold text-base text-[#F2F3F5] block truncate">
                      {c.code}
                    </span>
                    <span className="text-sm text-[#9497A1] block">{c.name}</span>
                  </div>
                  <CouponStatusBadge status={c.effectiveStatus} />
                </div>

                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="font-mono font-black text-lg text-[#4ADE80]">
                    {formatDiscountLabel(c.discountType, c.discountValue)}
                  </span>
                  <span className="text-sm text-[#9497A1] font-mono">{renderUsageText(c)}</span>
                </div>

                <div className="text-sm text-[#9497A1] space-y-1">
                  <div>
                    Desde {formatCouponValidityDate(c.validFrom, c.hasTimeWindow)} ·{' '}
                    {c.validUntil
                      ? `Hasta ${formatCouponValidityDate(c.validUntil, c.hasTimeWindow)}`
                      : 'Sin vencimiento'}
                  </div>
                  <div>
                    {c.isSportRestricted
                      ? c.sports.map((s) => s.sportName).join(', ')
                      : 'Todos los deportes'}
                    {' · '}
                    {c.isCustomerRestricted
                      ? `${c.customers.length} cliente(s) exclusivo(s)`
                      : 'General'}
                  </div>
                </div>

                <div className="flex flex-wrap gap-2 pt-1">
                  <button
                    type="button"
                    onClick={() => setDetailCouponId(c.id)}
                    className="flex-1 min-h-[44px] px-3 rounded-xl bg-[#17181C] border border-[#31343E] text-sm font-semibold text-[#F2F3F5] inline-flex items-center justify-center gap-1.5 cursor-pointer"
                  >
                    <Eye className="h-4 w-4" strokeWidth={1.75} />
                    <span>Detalle</span>
                  </button>
                  {canEdit(c) && (
                    <button
                      type="button"
                      onClick={() => handleOpenEdit(c)}
                      className="min-h-[44px] px-3.5 rounded-xl bg-[#17181C] border border-[#31343E] text-sm font-semibold text-[#F2F3F5] inline-flex items-center justify-center gap-1.5 cursor-pointer"
                    >
                      <Pencil className="h-4 w-4" strokeWidth={1.75} />
                      <span>Editar</span>
                    </button>
                  )}
                  {canCancel(c) && (
                    <button
                      type="button"
                      onClick={() => setCancellingCoupon(c)}
                      className="min-h-[44px] px-3.5 rounded-xl bg-red-500/10 border border-red-500/40 text-sm font-semibold text-red-400 inline-flex items-center justify-center gap-1.5 cursor-pointer"
                    >
                      <Ban className="h-4 w-4" strokeWidth={1.75} />
                      <span>Baja</span>
                    </button>
                  )}
                </div>
              </div>
            ))}
          </div>

          {/* Paginación fija de a 10 */}
          <div className="px-4 py-3 border-t border-[#31343E] flex flex-wrap items-center justify-between gap-3 text-sm text-[#9497A1]">
            <span>
              Mostrando {data.items.length} de {data.totalCount} cupones (10 por página)
            </span>
            <div className="flex items-center gap-2">
              <button
                type="button"
                disabled={page <= 1}
                onClick={() => setPage((p) => Math.max(1, p - 1))}
                className="min-h-[44px] px-3.5 rounded-xl bg-[#17181C] border border-[#31343E] disabled:opacity-40 text-[#F2F3F5] inline-flex items-center gap-1 cursor-pointer"
              >
                <ChevronLeft className="h-4 w-4" strokeWidth={1.75} />
                <span>Anterior</span>
              </button>
              <span className="font-semibold text-[#F2F3F5] px-1">
                Página {page} de {totalPages}
              </span>
              <button
                type="button"
                disabled={page >= totalPages}
                onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
                className="min-h-[44px] px-3.5 rounded-xl bg-[#17181C] border border-[#31343E] disabled:opacity-40 text-[#F2F3F5] inline-flex items-center gap-1 cursor-pointer"
              >
                <span>Siguiente</span>
                <ChevronRight className="h-4 w-4" strokeWidth={1.75} />
              </button>
            </div>
          </div>
        </div>
      )}

      <CouponFormSheet
        isOpen={isFormOpen}
        onClose={() => setIsFormOpen(false)}
        coupon={editingCoupon}
      />

      <CouponDetailSheet
        couponId={detailCouponId}
        isOpen={Boolean(detailCouponId)}
        onClose={() => setDetailCouponId(null)}
      />

      <AlertDialog
        isOpen={Boolean(cancellingCoupon)}
        onClose={() => setCancellingCoupon(null)}
        onConfirm={handleConfirmCancel}
        title="¿Dar de baja definitivamente este cupón?"
        description={
          cancellingCoupon ? (
            <span>
              El cupón <strong>{cancellingCoupon.code}</strong> ({cancellingCoupon.name}) dejará de
              estar disponible para nuevos turnos. Seguirá visible en tu historial paginado y los
              turnos ya otorgados no serán modificados.
            </span>
          ) : null
        }
        confirmText="Dar de baja"
        cancelText="Volver"
        isDestructive
        isLoading={cancelMutation.isPending}
      />
    </div>
  )
}
