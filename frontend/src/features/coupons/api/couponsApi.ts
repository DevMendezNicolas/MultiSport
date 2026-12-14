import api from '@/lib/axios'
import type {
  CancelCouponRequest,
  CouponDetailResponse,
  CouponListFilters,
  CreateCouponRequest,
  EligibleCouponDto,
  PagedCouponsResponse,
  UpdateCouponRequest,
  ValidateCouponRequest,
  ValidateCouponResponse,
} from '../types'

export const couponsApi = {
  getPaged: async (filters: CouponListFilters): Promise<PagedCouponsResponse> => {
    const { data } = await api.get<PagedCouponsResponse>('/coupons', {
      params: {
        query: filters.query?.trim() || undefined,
        statusFilter: filters.statusFilter || 'all',
        page: filters.page,
        pageSize: filters.pageSize,
      },
    })
    return data
  },

  getById: async (id: string): Promise<CouponDetailResponse> => {
    const { data } = await api.get<CouponDetailResponse>(`/coupons/${id}`)
    return data
  },

  create: async (payload: CreateCouponRequest): Promise<CouponDetailResponse> => {
    const { data } = await api.post<CouponDetailResponse>('/coupons', payload)
    return data
  },

  update: async (id: string, payload: UpdateCouponRequest): Promise<CouponDetailResponse> => {
    const { data } = await api.put<CouponDetailResponse>(`/coupons/${id}`, payload)
    return data
  },

  cancel: async (id: string, payload?: CancelCouponRequest): Promise<void> => {
    await api.post(`/coupons/${id}/cancel`, payload ?? {})
  },

  getEligible: async (params: {
    sportId: string
    customerId?: string | null
    customerPhone?: string | null
  }): Promise<EligibleCouponDto[]> => {
    const { data } = await api.get<EligibleCouponDto[]>('/coupons/eligible', {
      params: {
        sportId: params.sportId,
        customerId: params.customerId || undefined,
        customerPhone: params.customerPhone?.trim() || undefined,
      },
    })
    return data
  },

  validate: async (payload: ValidateCouponRequest): Promise<ValidateCouponResponse> => {
    const { data } = await api.post<ValidateCouponResponse>('/coupons/validate', payload)
    return data
  },
}
