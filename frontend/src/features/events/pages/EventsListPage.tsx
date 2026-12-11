import React, { useState } from 'react'
import { Link } from 'react-router-dom'
import {
  CalendarRange,
  Clock,
  Eye,
  MapPin,
  Plus,
  Search,
  Users,
} from 'lucide-react'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import { useEventsList } from '../hooks/useEvents'
import {
  EVENT_STATUS_LABELS,
  EVENT_TYPE_LABELS,
  type EventStatus,
} from '../types'

const formatCurrency = (value: number) =>
  new Intl.NumberFormat('es-AR', {
    style: 'currency',
    currency: 'ARS',
    maximumFractionDigits: 0,
  }).format(value)

const formatRangeAR = (startIso: string, endIso: string) => {
  const start = new Date(startIso)
  const end = new Date(endIso)
  const dateFmt = new Intl.DateTimeFormat('es-AR', {
    timeZone: 'America/Argentina/Buenos_Aires',
    day: '2-digit',
    month: 'short',
    year: 'numeric',
  })
  const timeFmt = new Intl.DateTimeFormat('es-AR', {
    timeZone: 'America/Argentina/Buenos_Aires',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  })
  const startDate = dateFmt.format(start)
  const endDate = dateFmt.format(end)
  if (startDate === endDate) {
    return `${startDate} · ${timeFmt.format(start)} a ${timeFmt.format(end)} hs`
  }
  return `${startDate} ${timeFmt.format(start)} hs a ${endDate} ${timeFmt.format(end)} hs`
}

const getStatusStyle = (status: EventStatus) => {
  switch (status) {
    case 'confirmed':
      return 'bg-[#258653]/15 text-[#4ADE80] border-[#258653]/40'
    case 'completed':
      return 'bg-sky-950/50 text-sky-300 border-sky-500/30'
    case 'cancelled':
      return 'bg-red-950/40 text-red-300 border-red-500/30'
  }
}

export const EventsListPage: React.FC = () => {
  const [search, setSearch] = useState('')
  const [status, setStatus] = useState<EventStatus | ''>('')
  const [fromDate, setFromDate] = useState('')
  const [toDate, setToDate] = useState('')

  const { data: events, isLoading } = useEventsList({
    search,
    status,
    fromDate: fromDate || undefined,
    toDate: toDate || undefined,
  })

  return (
    <div className="space-y-6 pb-10">
      {/* Encabezado */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4 border-b border-[#31343E] pb-4">
        <div>
          <h1 className="text-2xl font-headline font-black text-[#F2F3F5] tracking-tight">
            Eventos
          </h1>
          <p className="text-xs text-[#9497A1] mt-1">
            Gestión de cumpleaños, eventos corporativos, alquileres multi-cancha y horarios especiales
          </p>
        </div>

        <Link
          to="/admin/events/new"
          className="min-h-[44px] px-4 py-2.5 rounded-xl bg-[#258653] hover:bg-[#1E6E44] text-white text-xs font-bold inline-flex items-center justify-center gap-2 transition-colors self-start sm:self-auto"
        >
          <Plus className="h-4 w-4" strokeWidth={2} />
          <span>Nuevo Evento</span>
        </Link>
      </div>

      {/* Filtros */}
      <div className="bg-[#22242B] border border-[#31343E] rounded-2xl p-4 grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
        <div className="relative">
          <Search
            className="h-4 w-4 text-[#9497A1] absolute left-3.5 top-1/2 -translate-y-1/2 pointer-events-none"
            strokeWidth={1.75}
          />
          <input
            type="text"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder="Buscar evento o cliente..."
            className="w-full min-h-[44px] pl-10 pr-3 py-2 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-sm text-[#F2F3F5] placeholder:text-[#9497A1]/60 outline-none focus:border-[#258653]"
          />
        </div>

        <select
          value={status}
          onChange={(e) => setStatus(e.target.value as EventStatus | '')}
          aria-label="Filtrar por estado"
          className="min-h-[44px] px-3.5 py-2 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-xs font-semibold text-[#F2F3F5] outline-none focus:border-[#258653]"
        >
          <option value="">Todos los estados</option>
          <option value="confirmed">Confirmados</option>
          <option value="completed">Completados</option>
          <option value="cancelled">Cancelados</option>
        </select>

        <input
          type="date"
          value={fromDate}
          onChange={(e) => setFromDate(e.target.value)}
          aria-label="Desde fecha"
          className="min-h-[44px] px-3.5 py-2 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-xs text-[#F2F3F5] outline-none focus:border-[#258653]"
        />

        <input
          type="date"
          value={toDate}
          onChange={(e) => setToDate(e.target.value)}
          aria-label="Hasta fecha"
          className="min-h-[44px] px-3.5 py-2 rounded-xl bg-[#17181C] border border-[#31343E] text-base sm:text-xs text-[#F2F3F5] outline-none focus:border-[#258653]"
        />
      </div>

      {/* Listado */}
      {isLoading ? (
        <div className="space-y-3">
          {Array.from({ length: 4 }).map((_, idx) => (
            <Skeleton key={idx} className="h-24 w-full rounded-2xl bg-[#22242B]" />
          ))}
        </div>
      ) : !events || events.length === 0 ? (
        <div className="bg-[#22242B] border border-[#31343E] rounded-2xl p-10 text-center space-y-3">
          <div className="h-12 w-12 rounded-2xl bg-[#17181C] border border-[#31343E] flex items-center justify-center mx-auto text-[#9497A1]">
            <CalendarRange className="h-6 w-6" strokeWidth={1.75} />
          </div>
          <h2 className="text-base font-bold text-[#F2F3F5]">No hay eventos registrados</h2>
          <p className="text-xs text-[#9497A1] max-w-md mx-auto">
            Creá un nuevo evento para reservar una o varias canchas con cotización automática y horarios flexibles.
          </p>
        </div>
      ) : (
        <div className="space-y-3">
          {events.map((ev) => (
            <div
              key={ev.id}
              className="bg-[#22242B] border border-[#31343E] hover:border-[#258653]/60 rounded-2xl p-5 transition-colors flex flex-col lg:flex-row lg:items-center justify-between gap-4"
            >
              <div className="space-y-2 min-w-0">
                <div className="flex items-center gap-2.5 flex-wrap">
                  <Link
                    to={`/admin/events/${ev.id}`}
                    className="text-base font-headline font-bold text-[#F2F3F5] hover:text-[#4ADE80] transition-colors"
                  >
                    {ev.title}
                  </Link>
                  <span
                    className={cn(
                      'px-2.5 py-0.5 rounded-md text-[11px] font-bold border',
                      getStatusStyle(ev.status)
                    )}
                  >
                    {EVENT_STATUS_LABELS[ev.status]}
                  </span>
                  <span className="px-2.5 py-0.5 rounded-md text-[11px] font-semibold bg-[#17181C] text-[#9497A1] border border-[#31343E]">
                    {EVENT_TYPE_LABELS[ev.eventType]}
                  </span>
                </div>

                <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-[#9497A1]">
                  <span className="inline-flex items-center gap-1.5 text-[#F2F3F5] font-medium">
                    <Clock className="h-3.5 w-3.5 text-[#258653]" strokeWidth={1.75} />
                    {formatRangeAR(ev.startTimeUtc, ev.endTimeUtc)}
                  </span>
                  <span className="inline-flex items-center gap-1.5">
                    <Users className="h-3.5 w-3.5" strokeWidth={1.75} />
                    {ev.customerName} ({ev.customerPhone})
                  </span>
                  <span className="inline-flex items-center gap-1.5">
                    <MapPin className="h-3.5 w-3.5" strokeWidth={1.75} />
                    {ev.courtNames} ({ev.courtsCount})
                  </span>
                </div>
              </div>

              <div className="flex items-center justify-between lg:justify-end gap-5 pt-3 lg:pt-0 border-t lg:border-t-0 border-[#31343E]">
                <div className="text-left lg:text-right">
                  <p className="text-base font-headline font-black text-[#F2F3F5]">
                    {formatCurrency(ev.finalPrice)}
                  </p>
                  <p className="text-[11px] text-[#9497A1]">
                    Abonado: {formatCurrency(ev.paidAmount)} · Saldo:{' '}
                    <span className={cn('font-bold', ev.balance > 0 ? 'text-[#F59E0B]' : 'text-[#4ADE80]')}>
                      {formatCurrency(ev.balance)}
                    </span>
                  </p>
                </div>

                <Link
                  to={`/admin/events/${ev.id}`}
                  className="min-h-[40px] px-4 rounded-xl bg-[#17181C] border border-[#31343E] hover:border-[#258653] text-xs font-bold text-[#F2F3F5] inline-flex items-center gap-1.5 shrink-0 transition-colors"
                >
                  <Eye className="h-4 w-4" strokeWidth={1.75} />
                  <span>Ver detalle</span>
                </Link>
              </div>
            </div>
          ))}
        </div>
      )}
    </div>
  )
}
