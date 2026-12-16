import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import axios from 'axios'
import { eventsApi } from '../api/eventsApi'
import { CUSTOMERS_QUERY_KEYS } from '@/features/customers'
import type {
  CancelEventRequest,
  CreateEventRequest,
  EventAvailabilityRequest,
  EventListFilters,
  EventQuoteRequest,
  EventReferencePriceRequest,
  RecordEventPaymentRequest,
  UpdateEventRequest,
} from '../types'

export const EVENTS_QUERY_KEYS = {
  all: ['events'] as const,
  list: (filters: EventListFilters) => ['events', 'list', filters] as const,
  detail: (id: string) => ['events', 'detail', id] as const,
  availability: (payload: EventAvailabilityRequest | null) =>
    ['events', 'availability', payload] as const,
  quote: (payload: EventQuoteRequest | null) => ['events', 'quote', payload] as const,
}

const extractErrorMessage = (error: unknown, fallback: string): string => {
  if (axios.isAxiosError(error)) {
    const data = error.response?.data as
      | { detail?: string; title?: string; errors?: Record<string, string[]> }
      | undefined
    if (data?.errors) {
      const firstKey = Object.keys(data.errors)[0]
      if (firstKey && data.errors[firstKey]?.[0]) {
        return data.errors[firstKey][0]
      }
    }
    if (data?.detail) return data.detail
    if (data?.title) return data.title
  }
  return fallback
}

export const useEventsList = (filters: EventListFilters) => {
  return useQuery({
    queryKey: EVENTS_QUERY_KEYS.list(filters),
    queryFn: () => eventsApi.getList(filters),
    staleTime: 1000 * 30,
  })
}

export const useEventDetail = (id: string | undefined) => {
  return useQuery({
    queryKey: EVENTS_QUERY_KEYS.detail(id || ''),
    queryFn: () => eventsApi.getById(id!),
    enabled: Boolean(id),
    staleTime: 0,
    refetchOnWindowFocus: true,
    refetchOnReconnect: true,
    // Revalidar solo cuando un evento confirmado ya alcanzó su hora de fin hasta que el backend lo marque completado
    refetchInterval: (query) => {
      const ev = query.state.data
      if (!ev || ev.status !== 'confirmed') {
        return false
      }
      return Date.now() >= new Date(ev.endTimeUtc).getTime() ? 15000 : false
    },
  })
}

export const useEventAvailability = (payload: EventAvailabilityRequest | null) => {
  return useQuery({
    queryKey: EVENTS_QUERY_KEYS.availability(payload),
    queryFn: () => eventsApi.checkAvailability(payload!),
    enabled: Boolean(payload && payload.courtIds.length > 0),
    placeholderData: keepPreviousData,
    retry: false,
  })
}

export const useEventReferencePrice = () => {
  return useMutation({
    mutationFn: (payload: EventReferencePriceRequest) => eventsApi.getReferencePrice(payload),
    onError: (error: unknown) => {
      toast.error(extractErrorMessage(error, 'No se pudo calcular el precio de referencia'))
    },
  })
}

export const useEventQuote = (payload: EventQuoteRequest | null) => {
  return useQuery({
    queryKey: EVENTS_QUERY_KEYS.quote(payload),
    queryFn: () => eventsApi.quote(payload!),
    enabled: Boolean(payload && payload.courtIds.length > 0),
    placeholderData: keepPreviousData,
    retry: false,
  })
}

export const useCreateEvent = () => {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (payload: CreateEventRequest) => eventsApi.create(payload),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: EVENTS_QUERY_KEYS.all })
      queryClient.invalidateQueries({ queryKey: ['bookings'] })
      queryClient.invalidateQueries({ queryKey: CUSTOMERS_QUERY_KEYS.all })
      toast.success('Evento confirmado y canchas reservadas')
    },
    onError: (error: unknown) => {
      toast.error(extractErrorMessage(error, 'No se pudo crear el evento'))
    },
  })
}

export const useUpdateEvent = () => {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, payload }: { id: string; payload: UpdateEventRequest }) =>
      eventsApi.update(id, payload),
    onSuccess: (updated) => {
      queryClient.invalidateQueries({ queryKey: EVENTS_QUERY_KEYS.all })
      queryClient.invalidateQueries({ queryKey: EVENTS_QUERY_KEYS.detail(updated.id) })
      queryClient.invalidateQueries({ queryKey: ['bookings'] })
      queryClient.invalidateQueries({ queryKey: CUSTOMERS_QUERY_KEYS.all })
      toast.success('Evento actualizado correctamente')
    },
    onError: (error: unknown) => {
      toast.error(extractErrorMessage(error, 'No se pudo actualizar el evento'))
    },
  })
}

export const useRecordEventPayment = () => {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, payload }: { id: string; payload: RecordEventPaymentRequest }) =>
      eventsApi.recordPayment(id, payload),
    onSuccess: (_, variables) => {
      queryClient.invalidateQueries({ queryKey: EVENTS_QUERY_KEYS.all })
      queryClient.invalidateQueries({ queryKey: EVENTS_QUERY_KEYS.detail(variables.id) })
      queryClient.invalidateQueries({ queryKey: CUSTOMERS_QUERY_KEYS.all })
      toast.success('Pago registrado en el evento')
    },
    onError: (error: unknown) => {
      toast.error(extractErrorMessage(error, 'No se pudo registrar el pago'))
    },
  })
}

export const useCancelEvent = () => {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, payload }: { id: string; payload: CancelEventRequest }) =>
      eventsApi.cancel(id, payload),
    onSuccess: (_, variables) => {
      queryClient.invalidateQueries({ queryKey: EVENTS_QUERY_KEYS.all })
      queryClient.invalidateQueries({ queryKey: EVENTS_QUERY_KEYS.detail(variables.id) })
      queryClient.invalidateQueries({ queryKey: ['bookings'] })
      queryClient.invalidateQueries({ queryKey: CUSTOMERS_QUERY_KEYS.all })
      toast.success('Evento cancelado y canchas liberadas')
    },
    onError: (error: unknown) => {
      toast.error(extractErrorMessage(error, 'No se pudo cancelar el evento'))
    },
  })
}
