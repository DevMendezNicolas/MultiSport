import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import axios from 'axios'
import { customersApi } from '../api/customersApi'
import type {
  CreateCustomerRequest,
  CustomerActivityType,
  CustomerListFilters,
  UpdateCustomerRequest,
} from '../types'

export const CUSTOMERS_QUERY_KEYS = {
  all: ['customers'] as const,
  list: (filters: CustomerListFilters) => ['customers', 'list', filters] as const,
  detail: (id: string) => ['customers', 'detail', id] as const,
  history: (id: string, activityType?: CustomerActivityType | '') =>
    ['customers', 'history', id, activityType ?? 'all'] as const,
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

export const useCustomersList = (filters: CustomerListFilters) => {
  return useQuery({
    queryKey: CUSTOMERS_QUERY_KEYS.list(filters),
    queryFn: () => customersApi.getPaged(filters),
    staleTime: 1000 * 30,
  })
}

export const useCustomerDetail = (id: string | undefined) => {
  return useQuery({
    queryKey: CUSTOMERS_QUERY_KEYS.detail(id || ''),
    queryFn: () => customersApi.getById(id!),
    enabled: Boolean(id),
  })
}

export const useCustomerHistory = (
  id: string | undefined,
  activityType?: CustomerActivityType | ''
) => {
  return useQuery({
    queryKey: CUSTOMERS_QUERY_KEYS.history(id || '', activityType),
    queryFn: () => customersApi.getHistory(id!, activityType),
    enabled: Boolean(id),
  })
}

export const useCreateCustomer = () => {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (payload: CreateCustomerRequest) => customersApi.create(payload),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: CUSTOMERS_QUERY_KEYS.all })
      queryClient.invalidateQueries({ queryKey: ['bookings', 'customers'] })
      toast.success('Cliente registrado correctamente')
    },
    onError: (error: unknown) => {
      toast.error(extractErrorMessage(error, 'No se pudo registrar el cliente'))
    },
  })
}

export const useUpdateCustomer = () => {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, payload }: { id: string; payload: UpdateCustomerRequest }) =>
      customersApi.update(id, payload),
    onSuccess: (updated) => {
      queryClient.invalidateQueries({ queryKey: CUSTOMERS_QUERY_KEYS.all })
      queryClient.invalidateQueries({ queryKey: CUSTOMERS_QUERY_KEYS.detail(updated.id) })
      queryClient.invalidateQueries({ queryKey: ['bookings', 'customers'] })
      toast.success('Datos del cliente actualizados')
    },
    onError: (error: unknown) => {
      toast.error(extractErrorMessage(error, 'No se pudieron actualizar los datos del cliente'))
    },
  })
}

export const useUpdateCustomerStatus = () => {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, isActive }: { id: string; isActive: boolean }) =>
      customersApi.updateStatus(id, isActive),
    onSuccess: (updated) => {
      queryClient.invalidateQueries({ queryKey: CUSTOMERS_QUERY_KEYS.all })
      queryClient.invalidateQueries({ queryKey: CUSTOMERS_QUERY_KEYS.detail(updated.id) })
      queryClient.invalidateQueries({ queryKey: ['bookings', 'customers'] })
      toast.success(updated.isActive ? 'Cliente reactivado' : 'Cliente desactivado')
    },
    onError: (error: unknown) => {
      toast.error(extractErrorMessage(error, 'No se pudo cambiar el estado del cliente'))
    },
  })
}
