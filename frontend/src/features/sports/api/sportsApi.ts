import axios from 'axios'
import { api } from '@/lib/axios'
import type {
  ComplexSportItemResponse,
  ComplexSportsCatalogResponse,
  CreateCustomSportRequest,
  UpdateCustomSportRequest,
} from '../types'

interface ProblemDetailsPayload {
  title?: string
  detail?: string
  errors?: Record<string, string[]>
}

export function extractSportApiError(error: unknown, fallback: string): string {
  if (axios.isAxiosError<ProblemDetailsPayload>(error)) {
    const payload = error.response?.data
    if (payload?.errors) {
      const firstError = Object.values(payload.errors).flat()[0]
      if (firstError) return firstError
    }
    if (payload?.detail) return payload.detail
    if (payload?.title) return payload.title
  }
  return fallback
}

export const sportsApi = {
  getCatalog: async (): Promise<ComplexSportsCatalogResponse> => {
    const { data } = await api.get<ComplexSportsCatalogResponse>('/sports')
    return data
  },

  createCustom: async (payload: CreateCustomSportRequest): Promise<ComplexSportItemResponse> => {
    const { data } = await api.post<ComplexSportItemResponse>('/sports/custom', payload)
    return data
  },

  updateCustom: async (
    id: string,
    payload: UpdateCustomSportRequest
  ): Promise<ComplexSportItemResponse> => {
    const { data } = await api.put<ComplexSportItemResponse>(`/sports/custom/${id}`, payload)
    return data
  },

  deleteCustom: async (id: string): Promise<void> => {
    await api.delete(`/sports/custom/${id}`)
  },

  enableBase: async (id: string): Promise<ComplexSportItemResponse> => {
    const { data } = await api.post<ComplexSportItemResponse>(`/sports/base/${id}/enable`)
    return data
  },

  disableBase: async (id: string): Promise<ComplexSportItemResponse> => {
    const { data } = await api.post<ComplexSportItemResponse>(`/sports/base/${id}/disable`)
    return data
  },
}
