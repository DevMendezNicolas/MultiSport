import api from '@/lib/axios'
import type {
  CreateCustomerRequest,
  CustomerActivityType,
  CustomerDetailResponse,
  CustomerHistoryResponse,
  CustomerListFilters,
  PagedCustomersResponse,
  UpdateCustomerRequest,
} from '../types'

export const customersApi = {
  getPaged: async (filters: CustomerListFilters = {}): Promise<PagedCustomersResponse> => {
    const params: Record<string, string | number | boolean> = {
      page: filters.page ?? 1,
      pageSize: filters.pageSize ?? 20,
    }
    if (filters.query && filters.query.trim().length > 0) {
      params.query = filters.query.trim()
    }
    if (filters.customerType) {
      params.customerType = filters.customerType
    }
    if (filters.isActive !== undefined && filters.isActive !== null) {
      params.isActive = filters.isActive
    }
    if (filters.sortBy) {
      params.sortBy = filters.sortBy
    }
    if (filters.sortDir) {
      params.sortDir = filters.sortDir
    }

    const response = await api.get<PagedCustomersResponse>('/customers', { params })
    return response.data
  },

  getById: async (id: string): Promise<CustomerDetailResponse> => {
    const response = await api.get<CustomerDetailResponse>(`/customers/${id}`)
    return response.data
  },

  getHistory: async (
    id: string,
    activityType?: CustomerActivityType | ''
  ): Promise<CustomerHistoryResponse> => {
    const params = activityType ? { activityType } : undefined
    const response = await api.get<CustomerHistoryResponse>(`/customers/${id}/history`, { params })
    return response.data
  },

  create: async (payload: CreateCustomerRequest): Promise<CustomerDetailResponse> => {
    const response = await api.post<CustomerDetailResponse>('/customers', payload)
    return response.data
  },

  update: async (id: string, payload: UpdateCustomerRequest): Promise<CustomerDetailResponse> => {
    const response = await api.put<CustomerDetailResponse>(`/customers/${id}`, payload)
    return response.data
  },

  updateStatus: async (id: string, isActive: boolean): Promise<CustomerDetailResponse> => {
    const response = await api.patch<CustomerDetailResponse>(`/customers/${id}/status`, { isActive })
    return response.data
  },
}
