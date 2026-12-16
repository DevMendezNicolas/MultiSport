import React, { useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import {
  ArrowLeft,
  Building2,
  Calendar,
  CalendarRange,
  FileText,
  Mail,
  Pencil,
  Phone,
  Power,
  Repeat,
  User,
} from 'lucide-react'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import {
  useCustomerDetail,
  useCustomerHistory,
  useUpdateCustomerStatus,
} from '../hooks/useCustomers'
import { CustomerFormSheet } from '../components/CustomerFormSheet'
import type { CustomerActivityType } from '../types'

const DAY_NAMES = ['Domingo', 'Lunes', 'Martes', 'Miércoles', 'Jueves', 'Viernes', 'Sábado']

const formatCurrency = (value: number) =>
  new Intl.NumberFormat('es-AR', {
    style: 'currency',
    currency: 'ARS',
    maximumFractionDigits: 0,
  }).format(value)

const formatDateTimeAR = (iso: string) => {
  const date = new Date(iso)
  return new Intl.DateTimeFormat('es-AR', {
    timeZone: 'America/Argentina/Buenos_Aires',
    day: '2-digit',
    month: 'short',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).format(date)
}

const getStatusBadge = (status: string) => {
  switch (status) {
    case 'confirmed':
    case 'active':
      return { label: status === 'active' ? 'Activo' : 'Confirmado', className: 'bg-[#258653]/15 text-[#4ADE80] border-[#258653]/40' }
    case 'completed':
      return { label: 'Completado', className: 'bg-sky-950/50 text-sky-300 border-sky-500/30' }
    case 'pending':
      return { label: 'Pendiente', className: 'bg-[#D46211]/15 text-[#F59E0B] border-[#D46211]/40' }
    case 'cancelled':
    case 'inactive':
      return { label: status === 'inactive' ? 'Inactivo' : 'Cancelado', className: 'bg-red-950/40 text-red-300 border-red-500/30' }
    default:
      return { label: status, className: 'bg-[#17181C] text-[#9497A1] border-[#31343E]' }
  }
}

export const CustomerDetailPage: React.FC = () => {
  const { id } = useParams<{ id: string }>()
  const [activityFilter, setActivityFilter] = useState<CustomerActivityType | ''>('')
  const [isEditOpen, setIsEditOpen] = useState(false)

  const { data: customer, isLoading } = useCustomerDetail(id)
  const { data: history, isLoading: isLoadingHistory } = useCustomerHistory(id, activityFilter)
  const updateStatusMutation = useUpdateCustomerStatus()

  if (isLoading) {
    return (
      <div className="space-y-4">
        <Skeleton className="h-10 w-60 rounded-xl bg-[#22242B]" />
        <Skeleton className="h-44 w-full rounded-2xl bg-[#22242B]" />
        <Skeleton className="h-64 w-full rounded-2xl bg-[#22242B]" />
      </div>
    )
  }

  if (!customer) {
    return (
      <div className="bg-[#22242B] border border-[#31343E] rounded-2xl p-8 text-center space-y-4">
        <p className="text-sm font-bold text-[#F2F3F5]">No se encontró el cliente solicitado.</p>
        <Link
          to="/admin/customers"
          className="inline-flex items-center gap-2 text-sm font-bold text-[#4ADE80] hover:underline"
        >
          <ArrowLeft className="h-4 w-4" strokeWidth={1.75} />
          <span>Volver a Clientes</span>
        </Link>
      </div>
    )
  }

  return (
    <div className="space-y-6 pb-10">
      {/* Navegación y acciones */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4 border-b border-[#31343E] pb-4">
        <div className="space-y-1">
          <Link
            to="/admin/customers"
            className="inline-flex items-center gap-1.5 text-sm font-semibold text-[#9497A1] hover:text-white transition-colors"
          >
            <ArrowLeft className="h-3.5 w-3.5" strokeWidth={2} />
            <span>Volver al directorio de clientes</span>
          </Link>
          <div className="flex items-center gap-3 flex-wrap">
            <h1 className="text-2xl font-headline font-black text-[#F2F3F5] tracking-tight">
              {customer.name}
            </h1>
            <span
              className={cn(
                'px-2.5 py-0.5 rounded-md text-sm font-bold border',
                customer.isActive
                  ? 'bg-[#258653]/15 text-[#4ADE80] border-[#258653]/40'
                  : 'bg-[#17181C] text-[#9497A1] border-[#31343E]'
              )}
            >
              {customer.isActive ? 'Activo' : 'Inactivo'}
            </span>
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2.5">
          <Link
            to={`/admin/events/new?customerId=${customer.id}`}
            className="min-h-[44px] px-4 py-2 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-sm font-bold inline-flex items-center gap-2 transition-colors"
          >
            <CalendarRange className="h-4 w-4" strokeWidth={1.75} />
            <span>Nuevo Evento</span>
          </Link>
          <button
            type="button"
            onClick={() => setIsEditOpen(true)}
            className="min-h-[44px] px-4 py-2 rounded-xl bg-[#22242B] border border-[#31343E] hover:border-[#258653] text-[#F2F3F5] text-sm font-bold inline-flex items-center gap-2 transition-colors cursor-pointer"
          >
            <Pencil className="h-4 w-4" strokeWidth={1.75} />
            <span>Editar</span>
          </button>
          <button
            type="button"
            disabled={updateStatusMutation.isPending}
            onClick={() =>
              updateStatusMutation.mutate({ id: customer.id, isActive: !customer.isActive })
            }
            className={cn(
              'min-h-[44px] px-4 py-2 rounded-xl border text-sm font-bold inline-flex items-center gap-2 transition-colors cursor-pointer',
              customer.isActive
                ? 'bg-red-950/30 border-red-500/40 text-red-300 hover:bg-red-950/50'
                : 'bg-[#258653]/20 border-[#258653]/40 text-[#4ADE80] hover:bg-[#258653]/30'
            )}
          >
            <Power className="h-4 w-4" strokeWidth={1.75} />
            <span>{customer.isActive ? 'Desactivar' : 'Reactivar'}</span>
          </button>
        </div>
      </div>

      {/* Tarjetas de perfil y métricas */}
      <div className="grid grid-cols-1 lg:grid-cols-3 gap-5">
        <div className="lg:col-span-2 bg-[#22242B] border border-[#31343E] rounded-2xl p-5 space-y-4">
          <div className="flex items-center gap-2 text-sm font-bold text-[#9497A1]">
            {customer.customerType === 'organization' ? (
              <Building2 className="h-4 w-4 text-[#258653]" strokeWidth={1.75} />
            ) : (
              <User className="h-4 w-4 text-[#258653]" strokeWidth={1.75} />
            )}
            <span>
              {customer.customerType === 'organization' ? 'Organización / Empresa' : 'Persona física'}
            </span>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4 text-sm">
            <div className="space-y-1">
              <span className="text-sm font-bold text-[#9497A1] block">Teléfono</span>
              <div className="flex items-center gap-2 text-[#F2F3F5] font-semibold">
                <Phone className="h-4 w-4 text-[#9497A1]" strokeWidth={1.75} />
                <span>{customer.phone}</span>
              </div>
            </div>

            <div className="space-y-1">
              <span className="text-sm font-bold text-[#9497A1] block">
                {customer.customerType === 'organization' ? 'CUIT' : 'DNI'}
              </span>
              <div className="flex items-center gap-2 text-[#F2F3F5] font-mono font-semibold">
                <FileText className="h-4 w-4 text-[#9497A1]" strokeWidth={1.75} />
                <span>{customer.documentNumber || 'No registrado'}</span>
              </div>
            </div>

            <div className="space-y-1">
              <span className="text-sm font-bold text-[#9497A1] block">Correo electrónico</span>
              <div className="flex items-center gap-2 text-[#F2F3F5] font-semibold">
                <Mail className="h-4 w-4 text-[#9497A1]" strokeWidth={1.75} />
                <span>{customer.email || 'No registrado'}</span>
              </div>
            </div>

            <div className="space-y-1">
              <span className="text-sm font-bold text-[#9497A1] block">Última actividad</span>
              <span className="text-[#F2F3F5] font-semibold">
                {customer.lastActivityAt ? formatDateTimeAR(customer.lastActivityAt) : 'Sin actividad'}
              </span>
            </div>
          </div>

          {customer.notes && (
            <div className="pt-3 border-t border-[#31343E]">
              <span className="text-sm font-bold text-[#9497A1] block mb-1">Notas</span>
              <p className="text-sm text-[#F2F3F5] whitespace-pre-wrap">{customer.notes}</p>
            </div>
          )}
        </div>

        <div className="grid grid-cols-2 lg:grid-cols-1 gap-3">
          <div className="bg-[#22242B] border border-[#31343E] rounded-2xl p-4">
            <span className="text-sm text-[#9497A1] font-semibold">Total abonado neto</span>
            <p className="text-2xl font-headline font-black text-[#4ADE80] mt-1">
              {formatCurrency(customer.totalPaidAmount)}
            </p>
          </div>
          <div className="bg-[#22242B] border border-[#31343E] rounded-2xl p-4">
            <span className="text-sm text-[#9497A1] font-semibold">Turnos activos / jugados</span>
            <p className="text-2xl font-headline font-black text-[#F2F3F5] mt-1">
              {customer.totalBookings}
            </p>
          </div>
          <div className="bg-[#22242B] border border-[#31343E] rounded-2xl p-4">
            <span className="text-sm text-[#9497A1] font-semibold">Eventos contratados</span>
            <p className="text-2xl font-headline font-black text-[#F2F3F5] mt-1">
              {customer.totalEvents}
            </p>
          </div>
          <div className="bg-[#22242B] border border-[#31343E] rounded-2xl p-4">
            <span className="text-sm text-[#9497A1] font-semibold">Turnos fijos activos</span>
            <p className="text-2xl font-headline font-black text-[#F2F3F5] mt-1">
              {customer.totalRecurringRules}
            </p>
          </div>
        </div>
      </div>

      {/* Historial cronológico */}
      <section className="bg-[#22242B] border border-[#31343E] rounded-2xl p-5 space-y-4">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 border-b border-[#31343E] pb-3">
          <h2 className="text-base font-headline font-bold text-[#F2F3F5]">
            Historial de actividad
          </h2>
          <div className="flex flex-wrap gap-1.5">
            {(
              [
                { value: '', label: 'Todo' },
                { value: 'event', label: 'Eventos' },
                { value: 'booking', label: 'Turnos' },
                { value: 'recurring_rule', label: 'Turnos Fijos' },
              ] as const
            ).map((tab) => (
              <button
                key={tab.value || 'all'}
                type="button"
                onClick={() => setActivityFilter(tab.value)}
                className={cn(
                  'min-h-[36px] px-3 rounded-lg text-sm font-bold transition-colors cursor-pointer',
                  activityFilter === tab.value
                    ? 'bg-[#258653] text-white'
                    : 'bg-[#17181C] text-[#9497A1] hover:text-white border border-[#31343E]'
                )}
              >
                {tab.label}
              </button>
            ))}
          </div>
        </div>

        {isLoadingHistory ? (
          <div className="space-y-3">
            <Skeleton className="h-16 w-full rounded-xl bg-[#17181C]" />
            <Skeleton className="h-16 w-full rounded-xl bg-[#17181C]" />
          </div>
        ) : !history || history.items.length === 0 ? (
          <p className="text-sm text-[#9497A1] py-6 text-center">
            Este cliente no registra movimientos para el filtro seleccionado.
          </p>
        ) : (
          <div className="space-y-3">
            {history.items.map((item) => {
              const badge = getStatusBadge(item.status)
              const icon =
                item.activityType === 'event' ? (
                  <CalendarRange className="h-4 w-4 text-[#4ADE80]" strokeWidth={1.75} />
                ) : item.activityType === 'recurring_rule' ? (
                  <Repeat className="h-4 w-4 text-[#D46211]" strokeWidth={1.75} />
                ) : (
                  <Calendar className="h-4 w-4 text-[#9497A1]" strokeWidth={1.75} />
                )

              return (
                <div
                  key={`${item.activityType}-${item.id}`}
                  className="p-4 rounded-xl bg-[#17181C] border border-[#31343E] flex flex-col sm:flex-row sm:items-center justify-between gap-3"
                >
                  <div className="flex items-start gap-3 min-w-0">
                    <div className="h-9 w-9 rounded-lg bg-[#22242B] border border-[#31343E] flex items-center justify-center shrink-0 mt-0.5">
                      {icon}
                    </div>
                    <div className="min-w-0 space-y-1">
                      <div className="flex items-center gap-2 flex-wrap">
                        {item.activityType === 'event' ? (
                          <Link
                            to={`/admin/events/${item.id}`}
                            className="text-sm font-bold text-[#F2F3F5] hover:text-[#4ADE80] transition-colors"
                          >
                            {item.title}
                          </Link>
                        ) : (
                          <span className="text-sm font-bold text-[#F2F3F5]">{item.title}</span>
                        )}
                        <span className={cn('px-2 py-0.5 rounded-md text-sm font-bold border', badge.className)}>
                          {badge.label}
                        </span>
                      </div>

                      <div className="text-sm text-[#9497A1] flex flex-wrap items-center gap-x-2 gap-y-0.5">
                        {item.courtSummary && <span>{item.courtSummary}</span>}
                        {item.startTimeUtc && (
                          <>
                            <span>·</span>
                            <span>{formatDateTimeAR(item.startTimeUtc)}</span>
                          </>
                        )}
                        {item.activityType === 'recurring_rule' &&
                          item.dayOfWeek !== null &&
                          item.dayOfWeek !== undefined && (
                            <>
                              <span>·</span>
                              <span>
                                {DAY_NAMES[item.dayOfWeek]} {item.recurringStartTime} a{' '}
                                {item.recurringEndTime} hs
                              </span>
                            </>
                          )}
                      </div>
                    </div>
                  </div>

                  <div className="text-right shrink-0">
                    <p className="text-sm font-bold text-[#F2F3F5]">{formatCurrency(item.amount)}</p>
                    {item.activityType !== 'recurring_rule' && (
                      <p className="text-sm text-[#9497A1]">
                        Abonado: {formatCurrency(item.paidAmount)}
                      </p>
                    )}
                  </div>
                </div>
              )
            })}
          </div>
        )}
      </section>

      <CustomerFormSheet
        isOpen={isEditOpen}
        onClose={() => setIsEditOpen(false)}
        customer={customer}
      />
    </div>
  )
}
