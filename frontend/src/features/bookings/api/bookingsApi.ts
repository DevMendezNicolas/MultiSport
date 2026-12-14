import api from '@/lib/axios'
import type {
  DailyGridResponse,
  BookingResponse,
  PaymentResponse,
  CreateBookingRequest,
  CreateBlockRequest,
  UpdateBlockRequest,
  RecordPaymentRequest,
  CancelBookingRequest,
  RescheduleBookingRequest,
  PriceQuoteRequest,
  PriceQuoteResponse,
  CustomerLookupDto,
  ExtendRecurringSeriesRequest,
  ExtendRecurringSeriesResponse,
  CancelFutureSeriesRequest,
  CancelFutureSeriesResponse,
  ApplyCouponToBookingRequest,
} from '../types'

export const bookingsApi = {
  getDailyGrid: async (date: string): Promise<DailyGridResponse> => {
    const response = await api.get<DailyGridResponse>('/bookings/grid', {
      params: { date },
    })
    return response.data
  },

  getBookingById: async (id: string): Promise<BookingResponse> => {
    const response = await api.get<BookingResponse>(`/bookings/${id}`)
    return response.data
  },

  createBooking: async (payload: CreateBookingRequest): Promise<BookingResponse> => {
    const response = await api.post<BookingResponse>('/bookings', payload)
    return response.data
  },

  createBlock: async (payload: CreateBlockRequest): Promise<BookingResponse> => {
    const response = await api.post<BookingResponse>('/bookings/block', payload)
    return response.data
  },

  updateBlock: async (id: string, payload: UpdateBlockRequest): Promise<BookingResponse> => {
    const response = await api.put<BookingResponse>(`/bookings/${id}/block`, payload)
    return response.data
  },

  recordPayment: async (id: string, payload: RecordPaymentRequest): Promise<PaymentResponse> => {
    const response = await api.post<PaymentResponse>(`/bookings/${id}/payments`, payload)
    return response.data
  },

  cancelBooking: async (id: string, payload: CancelBookingRequest): Promise<void> => {
    await api.post(`/bookings/${id}/cancel`, payload)
  },

  rescheduleBooking: async (id: string, payload: RescheduleBookingRequest): Promise<BookingResponse> => {
    const response = await api.post<BookingResponse>(`/bookings/${id}/reschedule`, payload)
    return response.data
  },

  applyCoupon: async (id: string, payload: ApplyCouponToBookingRequest): Promise<BookingResponse> => {
    const response = await api.post<BookingResponse>(`/bookings/${id}/coupon`, payload)
    return response.data
  },

  getPriceQuote: async (payload: PriceQuoteRequest): Promise<PriceQuoteResponse> => {
    const response = await api.post<PriceQuoteResponse>('/bookings/quote', payload)
    return response.data
  },

  searchCustomers: async (query: string): Promise<CustomerLookupDto[]> => {
    const response = await api.get<CustomerLookupDto[]>('/bookings/customers', {
      params: { query },
    })
    return response.data
  },

  extendRecurringSeries: async (
    groupId: string,
    payload: ExtendRecurringSeriesRequest
  ): Promise<ExtendRecurringSeriesResponse> => {
    const response = await api.post<ExtendRecurringSeriesResponse>(
      `/bookings/recurring/${groupId}/extend`,
      payload
    )
    return response.data
  },

  cancelFutureSeries: async (
    groupId: string,
    payload: CancelFutureSeriesRequest
  ): Promise<CancelFutureSeriesResponse> => {
    const response = await api.post<CancelFutureSeriesResponse>(
      `/bookings/recurring/${groupId}/cancel-future`,
      payload
    )
    return response.data
  },
}
