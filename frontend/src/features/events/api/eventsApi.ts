import api from '@/lib/axios'
import type {
  CancelEventRequest,
  CreateEventRequest,
  EventAvailabilityRequest,
  EventAvailabilityResponse,
  EventDetailResponse,
  EventListFilters,
  EventPaymentResponse,
  EventQuoteRequest,
  EventQuoteResponse,
  EventReferencePriceRequest,
  EventReferencePriceResponse,
  EventSummaryDto,
  RecordEventPaymentRequest,
  UpdateEventRequest,
} from '../types'

export const eventsApi = {
  getList: async (filters: EventListFilters = {}): Promise<EventSummaryDto[]> => {
    const params: Record<string, string> = {}
    if (filters.status) params.status = filters.status
    if (filters.fromDate) params.fromDate = filters.fromDate
    if (filters.toDate) params.toDate = filters.toDate
    if (filters.customerId) params.customerId = filters.customerId
    if (filters.search && filters.search.trim().length > 0) params.search = filters.search.trim()

    const response = await api.get<EventSummaryDto[]>('/events', { params })
    return response.data
  },

  getById: async (id: string): Promise<EventDetailResponse> => {
    const response = await api.get<EventDetailResponse>(`/events/${id}`)
    return response.data
  },

  checkAvailability: async (
    payload: EventAvailabilityRequest
  ): Promise<EventAvailabilityResponse> => {
    const response = await api.post<EventAvailabilityResponse>('/events/availability', payload)
    return response.data
  },

  getReferencePrice: async (
    payload: EventReferencePriceRequest
  ): Promise<EventReferencePriceResponse> => {
    const response = await api.post<EventReferencePriceResponse>(
      '/events/reference-price',
      payload
    )
    return response.data
  },

  quote: async (payload: EventQuoteRequest): Promise<EventQuoteResponse> => {
    const response = await api.post<EventQuoteResponse>('/events/quote', payload)
    return response.data
  },

  create: async (payload: CreateEventRequest): Promise<EventDetailResponse> => {
    const response = await api.post<EventDetailResponse>('/events', payload)
    return response.data
  },

  update: async (id: string, payload: UpdateEventRequest): Promise<EventDetailResponse> => {
    const response = await api.put<EventDetailResponse>(`/events/${id}`, payload)
    return response.data
  },

  recordPayment: async (
    id: string,
    payload: RecordEventPaymentRequest
  ): Promise<EventPaymentResponse> => {
    const response = await api.post<EventPaymentResponse>(`/events/${id}/payments`, payload)
    return response.data
  },

  cancel: async (id: string, payload: CancelEventRequest): Promise<void> => {
    await api.post(`/events/${id}/cancel`, payload)
  },
}
