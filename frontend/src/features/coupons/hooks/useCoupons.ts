import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import axios from 'axios'
import { toast } from 'sonner'
import { couponsApi } from '../api/couponsApi'
import type {
  CancelCouponRequest,
  CouponListFilters,
  CreateCouponRequest,
  UpdateCouponRequest,
  ValidateCouponRequest,
} from '../types'

export const COUPONS_QUERY_KEYS = {
  all: ['coupons'] as const,
  list: (filters: CouponListFilters) => ['coupons', 'list', filters] as const,
  detail: (id: string | null) => ['coupons', 'detail', id] as const,
  eligible: (sportId: string, customerId?: string | null, customerPhone?: string | null) =>
    ['coupons', 'eligible', sportId, customerId ?? '', customerPhone?.trim() ?? ''] as const,
}

export const extractCouponErrorMessage = (error: unknown, fallback: string): string => {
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

export const useCouponsList = (filters: CouponListFilters) =>
  useQuery({
    queryKey: COUPONS_QUERY_KEYS.list(filters),
    queryFn: () => couponsApi.getPaged(filters),
    staleTime: 1000 * 20,
  })

export const useCouponDetail = (couponId: string | null) =>
  useQuery({
    queryKey: COUPONS_QUERY_KEYS.detail(couponId),
    queryFn: () => couponsApi.getById(couponId!),
    enabled: Boolean(couponId),
  })

export const useEligibleCoupons = (params: {
  sportId: string
  customerId?: string | null
  customerPhone?: string | null
  enabled?: boolean
}) =>
  useQuery({
    queryKey: COUPONS_QUERY_KEYS.eligible(
      params.sportId,
      params.customerId,
      params.customerPhone
    ),
    queryFn: () =>
      couponsApi.getEligible({
        sportId: params.sportId,
        customerId: params.customerId,
        customerPhone: params.customerPhone,
      }),
    enabled: Boolean(params.sportId) && (params.enabled ?? true),
    staleTime: 1000 * 15,
  })

export const useCreateCoupon = () => {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (payload: CreateCouponRequest) => couponsApi.create(payload),
    onSuccess: (res) => {
      void queryClient.invalidateQueries({ queryKey: COUPONS_QUERY_KEYS.all })
      toast.success(`Cupón ${res.coupon.code} creado correctamente.`)
    },
    onError: (error: unknown) => {
      toast.error(extractCouponErrorMessage(error, 'No se pudo crear el cupón.'))
    },
  })
}

export const useUpdateCoupon = () => {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, payload }: { id: string; payload: UpdateCouponRequest }) =>
      couponsApi.update(id, payload),
    onSuccess: (res) => {
      void queryClient.invalidateQueries({ queryKey: COUPONS_QUERY_KEYS.all })
      toast.success(`Cupón ${res.coupon.code} actualizado correctamente.`)
    },
    onError: (error: unknown) => {
      toast.error(extractCouponErrorMessage(error, 'No se pudo actualizar el cupón.'))
    },
  })
}

export const useCancelCoupon = () => {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, payload }: { id: string; payload?: CancelCouponRequest }) =>
      couponsApi.cancel(id, payload),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: COUPONS_QUERY_KEYS.all })
      toast.success('Cupón dado de baja definitivamente.')
    },
    onError: (error: unknown) => {
      toast.error(extractCouponErrorMessage(error, 'No se pudo dar de baja el cupón.'))
    },
  })
}

export const useValidateCoupon = () =>
  useMutation({
    mutationFn: (payload: ValidateCouponRequest) => couponsApi.validate(payload),
  })
