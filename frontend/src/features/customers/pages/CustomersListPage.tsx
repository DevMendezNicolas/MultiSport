import React, { useState } from 'react'
import { Link } from 'react-router-dom'
import {
  ArrowUpDown,
  Building2,
  ChevronLeft,
  ChevronRight,
  Eye,
  Mail,
  Pencil,
  Phone,
  Plus,
  Search,
  User,
  Users,
} from 'lucide-react'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import { useCustomersList } from '../hooks/useCustomers'
import { CustomerFormSheet } from '../components/CustomerFormSheet'
import type {
  CustomerSortBy,
  CustomerSummaryDto,
  CustomerType,
  SortDirection,
} from '../types'

interface SortPresetOption {
  key: string
  sortBy: CustomerSortBy
  sortDir: SortDirection
  label: string
}

const SORT_PRESETS: SortPresetOption[] = [
  { key: 'name:asc', sortBy: 'name', sortDir: 'asc', label: 'Nombre (A–Z)' },
  { key: 'name:desc', sortBy: 'name', sortDir: 'desc', label: 'Nombre (Z–A)' },
  { key: 'total_activities:desc', sortBy: 'total_activities', sortDir: 'desc', label: 'Más activos' },
  { key: 'total_activities:asc', sortBy: 'total_activities', sortDir: 'asc', label: 'Menos activos' },
  { key: 'last_activity_at:desc', sortBy: 'last_activity_at', sortDir: 'desc', label: 'Actividad más reciente' },
  { key: 'last_activity_at:asc', sortBy: 'last_activity_at', sortDir: 'asc', label: 'Actividad más antigua' },
  { key: 'total_events:desc', sortBy: 'total_events', sortDir: 'desc', label: 'Más eventos' },
  { key: 'total_events:asc', sortBy: 'total_events', sortDir: 'asc', label: 'Menos eventos' },
  { key: 'total_bookings:desc', sortBy: 'total_bookings', sortDir: 'desc', label: 'Más turnos' },
  { key: 'total_bookings:asc', sortBy: 'total_bookings', sortDir: 'asc', label: 'Menos turnos' },
  { key: 'total_recurring_rules:desc', sortBy: 'total_recurring_rules', sortDir: 'desc', label: 'Más turnos fijos' },
  { key: 'total_paid_amount:desc', sortBy: 'total_paid_amount', sortDir: 'desc', label: 'Mayor monto abonado' },
  { key: 'total_paid_amount:asc', sortBy: 'total_paid_amount', sortDir: 'asc', label: 'Menor monto abonado' },
  { key: 'created_at:desc', sortBy: 'created_at', sortDir: 'desc', label: 'Registrados recientemente' },
  { key: 'created_at:asc', sortBy: 'created_at', sortDir: 'asc', label: 'Registrados más antiguos' },
]

const formatCurrency = (value: number) =>
  new Intl.NumberFormat('es-AR', {
    style: 'currency',
    currency: 'ARS',
    maximumFractionDigits: 0,
  }).format(value)

const formatShortDateAR = (iso: string) =>
  new Intl.DateTimeFormat('es-AR', {
    timeZone: 'America/Argentina/Buenos_Aires',
    day: '2-digit',
    month: 'short',
    year: 'numeric',
  }).format(new Date(iso))

export const CustomersListPage: React.FC = () => {
  const [searchQuery, setSearchQuery] = useState('')
  const [typeFilter, setTypeFilter] = useState<CustomerType | ''>('')
  const [statusFilter, setStatusFilter] = useState<'all' | 'active' | 'inactive'>('active')
  const [sortPresetKey, setSortPresetKey] = useState<string>('name:asc')
  const [page, setPage] = useState(1)
  const pageSize = 15

  const [isSheetOpen, setIsSheetOpen] = useState(false)
  const [editingCustomer, setEditingCustomer] = useState<CustomerSummaryDto | null>(null)

  const activeSort = SORT_PRESETS.find((p) => p.key === sortPresetKey) ?? SORT_PRESETS[0]

  const { data, isLoading } = useCustomersList({
    query: searchQuery,
    customerType: typeFilter,
    isActive: statusFilter === 'all' ? null : statusFilter === 'active',
    sortBy: activeSort.sortBy,
    sortDir: activeSort.sortDir,
    page,
    pageSize,
  })

  const totalPages = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1

  const handleOpenCreate = () => {
    setEditingCustomer(null)
    setIsSheetOpen(true)
  }

  const handleOpenEdit = (customer: CustomerSummaryDto) => {
    setEditingCustomer(customer)
    setIsSheetOpen(true)
  }

  const showPaidAmountSubtext = activeSort.sortBy === 'total_paid_amount'

  return (
    <div className="space-y-6 pb-10">
      {/* Encabezado */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4 border-b border-[#31343E] pb-4">
        <div>
          <h1 className="text-2xl font-headline font-black text-[#F2F3F5] tracking-tight">
            Clientes
          </h1>
          <p className="text-sm text-[#9497A1] mt-1">
            Directorio comercial de personas y organizaciones vinculadas a turnos y eventos
          </p>
        </div>

        <button
          type="button"
          onClick={handleOpenCreate}
          className="min-h-[44px] px-4 py-2.5 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-sm font-bold inline-flex items-center justify-center gap-2 transition-colors cursor-pointer self-start sm:self-auto"
        >
          <Plus className="h-4 w-4" strokeWidth={2} />
          <span>Nuevo Cliente</span>
        </button>
      </div>

      {/* Barra de búsqueda, filtros y ordenamiento */}
      <div className="bg-[#22242B] border border-[#31343E] rounded-2xl p-4 flex flex-col xl:flex-row gap-3">
        <div className="relative flex-1">
          <Search
            className="h-4 w-4 text-[#9497A1] absolute left-3.5 top-1/2 -translate-y-1/2 pointer-events-none"
            strokeWidth={1.75}
          />
          <input
            type="text"
            value={searchQuery}
            onChange={(e) => {
              setSearchQuery(e.target.value)
              setPage(1)
            }}
            placeholder="Buscar por nombre, teléfono, DNI/CUIT o email..."
            className="w-full min-h-[44px] pl-10 pr-4 py-2 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] placeholder:text-[#9497A1]/60 outline-none focus:border-[#258653]"
          />
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <select
            value={typeFilter}
            onChange={(e) => {
              setTypeFilter(e.target.value as CustomerType | '')
              setPage(1)
            }}
            aria-label="Filtrar por tipo de cliente"
            className="min-h-[44px] px-3.5 py-2 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-sm font-semibold text-[#F2F3F5] outline-none focus:border-[#258653]"
          >
            <option value="">Todos los tipos</option>
            <option value="individual">Personas</option>
            <option value="organization">Organizaciones</option>
          </select>

          <select
            value={statusFilter}
            onChange={(e) => {
              setStatusFilter(e.target.value as 'all' | 'active' | 'inactive')
              setPage(1)
            }}
            aria-label="Filtrar por estado"
            className="min-h-[44px] px-3.5 py-2 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-sm font-semibold text-[#F2F3F5] outline-none focus:border-[#258653]"
          >
            <option value="active">Activos</option>
            <option value="inactive">Inactivos</option>
            <option value="all">Todos</option>
          </select>

          <div className="relative flex items-center">
            <ArrowUpDown
              className="h-4 w-4 text-[#4ADE80] absolute left-3 pointer-events-none"
              strokeWidth={1.75}
            />
            <select
              value={sortPresetKey}
              onChange={(e) => {
                setSortPresetKey(e.target.value)
                setPage(1)
              }}
              aria-label="Ordenar clientes"
              className="min-h-[44px] pl-9 pr-4 py-2 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-sm font-semibold text-[#F2F3F5] outline-none focus:border-[#258653]"
            >
              {SORT_PRESETS.map((preset) => (
                <option key={preset.key} value={preset.key}>
                  Ordenar: {preset.label}
                </option>
              ))}
            </select>
          </div>
        </div>
      </div>

      {/* Listado */}
      {isLoading ? (
        <div className="space-y-3">
          {Array.from({ length: 5 }).map((_, idx) => (
            <Skeleton key={idx} className="h-20 w-full rounded-xl bg-[#22242B]" />
          ))}
        </div>
      ) : !data || data.items.length === 0 ? (
        <div className="bg-[#22242B] border border-[#31343E] rounded-2xl p-10 text-center space-y-3">
          <div className="h-12 w-12 rounded-2xl bg-[#17181C] border border-[#31343E] flex items-center justify-center mx-auto text-[#9497A1]">
            <Users className="h-6 w-6" strokeWidth={1.75} />
          </div>
          <h2 className="text-base font-bold text-[#F2F3F5]">No se encontraron clientes</h2>
          <p className="text-sm text-[#9497A1] max-w-md mx-auto">
            Probá ajustar los filtros de búsqueda o registrá un nuevo cliente comercial.
          </p>
        </div>
      ) : (
        <div className="bg-[#22242B] border border-[#31343E] rounded-2xl overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full text-left border-collapse">
              <thead>
                <tr className="border-b border-[#31343E] bg-[#17181C]/70 text-sm uppercase tracking-wider text-[#9497A1]">
                  <th className="py-3 px-4 font-bold">Cliente</th>
                  <th className="py-3 px-4 font-bold">Contacto</th>
                  <th className="py-3 px-4 font-bold text-center">Turnos</th>
                  <th className="py-3 px-4 font-bold text-center">Eventos</th>
                  <th className="py-3 px-4 font-bold">
                    {showPaidAmountSubtext ? 'Abonado neto' : 'Última actividad'}
                  </th>
                  <th className="py-3 px-4 font-bold">Estado</th>
                  <th className="py-3 px-4 font-bold text-right">Acciones</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[#31343E]/60 text-sm">
                {data.items.map((c) => (
                  <tr key={c.id} className="hover:bg-[#17181C]/50 transition-colors">
                    <td className="py-3.5 px-4">
                      <div className="flex items-center gap-3">
                        <div className="h-9 w-9 rounded-lg bg-[#17181C] border border-[#31343E] flex items-center justify-center text-[#258653] shrink-0">
                          {c.customerType === 'organization' ? (
                            <Building2 className="h-4 w-4" strokeWidth={1.75} />
                          ) : (
                            <User className="h-4 w-4" strokeWidth={1.75} />
                          )}
                        </div>
                        <div className="min-w-0">
                          <Link
                            to={`/admin/customers/${c.id}`}
                            className="font-bold text-[#F2F3F5] hover:text-[#4ADE80] transition-colors block truncate"
                          >
                            {c.name}
                          </Link>
                          <span className="text-sm text-[#9497A1] block truncate">
                            {c.customerType === 'organization' ? 'Organización' : 'Persona'}
                            {c.documentNumber ? ` · ${c.documentNumber}` : ''}
                          </span>
                        </div>
                      </div>
                    </td>
                    <td className="py-3.5 px-4">
                      <div className="space-y-0.5 text-sm">
                        <div className="flex items-center gap-1.5 text-[#F2F3F5]">
                          <Phone className="h-3.5 w-3.5 text-[#9497A1] shrink-0" strokeWidth={1.75} />
                          <span>{c.phone}</span>
                        </div>
                        {c.email && (
                          <div className="flex items-center gap-1.5 text-[#9497A1]">
                            <Mail className="h-3.5 w-3.5 shrink-0" strokeWidth={1.75} />
                            <span className="truncate max-w-[200px]">{c.email}</span>
                          </div>
                        )}
                      </div>
                    </td>
                    <td className="py-3.5 px-4 text-center">
                      <span className="text-sm font-bold text-[#F2F3F5] block">
                        {c.totalBookings}
                      </span>
                      {(c.totalRecurringRules > 0 ||
                        activeSort.sortBy === 'total_recurring_rules') && (
                        <span className="text-sm text-[#9497A1]">
                          {c.totalRecurringRules}{' '}
                          {c.totalRecurringRules === 1 ? 'fijo' : 'fijos'}
                        </span>
                      )}
                    </td>
                    <td className="py-3.5 px-4 text-center text-sm font-bold text-[#F2F3F5]">
                      {c.totalEvents}
                    </td>
                    <td className="py-3.5 px-4 text-sm">
                      {showPaidAmountSubtext ? (
                        <div>
                          <span className="font-bold text-[#4ADE80] block">
                            {formatCurrency(c.totalPaidAmount)}
                          </span>
                          <span className="text-sm text-[#9497A1]">
                            {c.totalActivities}{' '}
                            {c.totalActivities === 1 ? 'actividad' : 'actividades'}
                          </span>
                        </div>
                      ) : (
                        <div>
                          <span className="text-[#F2F3F5] font-medium block">
                            {c.lastActivityAt
                              ? formatShortDateAR(c.lastActivityAt)
                              : 'Sin actividad'}
                          </span>
                          {activeSort.sortBy === 'total_activities' && (
                            <span className="text-sm text-[#9497A1]">
                              Total: {c.totalActivities}
                            </span>
                          )}
                          {activeSort.sortBy === 'created_at' && (
                            <span className="text-sm text-[#9497A1]">
                              Alta: {formatShortDateAR(c.createdAt)}
                            </span>
                          )}
                        </div>
                      )}
                    </td>
                    <td className="py-3.5 px-4">
                      <span
                        className={cn(
                          'inline-flex items-center px-2.5 py-1 rounded-md text-sm font-bold border',
                          c.isActive
                            ? 'bg-[#258653]/15 text-[#4ADE80] border-[#258653]/40'
                            : 'bg-[#17181C] text-[#9497A1] border-[#31343E]'
                        )}
                      >
                        {c.isActive ? 'Activo' : 'Inactivo'}
                      </span>
                    </td>
                    <td className="py-3.5 px-4">
                      <div className="flex items-center justify-end gap-2">
                        <Link
                          to={`/admin/customers/${c.id}`}
                          className="min-h-[38px] px-3 rounded-lg bg-[#17181C] border border-[#31343E] hover:border-[#258653] text-sm font-semibold text-[#F2F3F5] inline-flex items-center gap-1.5 transition-colors"
                        >
                          <Eye className="h-3.5 w-3.5" strokeWidth={1.75} />
                          <span>Detalle</span>
                        </Link>
                        <button
                          type="button"
                          onClick={() => handleOpenEdit(c)}
                          aria-label={`Editar ${c.name}`}
                          className="min-h-[38px] min-w-[38px] px-2.5 rounded-lg bg-[#17181C] border border-[#31343E] hover:border-[#258653] text-[#9497A1] hover:text-white inline-flex items-center justify-center transition-colors cursor-pointer"
                        >
                          <Pencil className="h-3.5 w-3.5" strokeWidth={1.75} />
                        </button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          {/* Paginación */}
          <div className="px-4 py-3 border-t border-[#31343E] flex flex-wrap items-center justify-between gap-2 text-sm text-[#9497A1]">
            <span>
              Mostrando {data.items.length} de {data.totalCount} clientes · Orden:{' '}
              <strong className="text-[#F2F3F5]">{activeSort.label}</strong>
            </span>
            <div className="flex items-center gap-2">
              <button
                type="button"
                disabled={page <= 1}
                onClick={() => setPage((p) => Math.max(1, p - 1))}
                className="min-h-[36px] px-3 rounded-lg bg-[#17181C] border border-[#31343E] disabled:opacity-40 text-[#F2F3F5] inline-flex items-center gap-1 cursor-pointer"
              >
                <ChevronLeft className="h-4 w-4" strokeWidth={1.75} />
                <span>Anterior</span>
              </button>
              <span className="font-semibold text-[#F2F3F5]">
                Página {page} de {totalPages}
              </span>
              <button
                type="button"
                disabled={page >= totalPages}
                onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
                className="min-h-[36px] px-3 rounded-lg bg-[#17181C] border border-[#31343E] disabled:opacity-40 text-[#F2F3F5] inline-flex items-center gap-1 cursor-pointer"
              >
                <span>Siguiente</span>
                <ChevronRight className="h-4 w-4" strokeWidth={1.75} />
              </button>
            </div>
          </div>
        </div>
      )}

      <CustomerFormSheet
        isOpen={isSheetOpen}
        onClose={() => setIsSheetOpen(false)}
        customer={editingCustomer}
      />
    </div>
  )
}
