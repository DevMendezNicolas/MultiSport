import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { SPORTS_QUERY_KEY } from '@/features/courts'
import { sportsApi } from '../api/sportsApi'
import type { CreateCustomSportRequest, UpdateCustomSportRequest } from '../types'

export const SPORTS_CATALOG_QUERY_KEY = ['sports', 'catalog'] as const

export const useSportsCatalog = () =>
  useQuery({
    queryKey: SPORTS_CATALOG_QUERY_KEY,
    queryFn: sportsApi.getCatalog,
    staleTime: 1000 * 30,
  })

function invalidateSportsQueries(queryClient: ReturnType<typeof useQueryClient>) {
  void queryClient.invalidateQueries({ queryKey: SPORTS_CATALOG_QUERY_KEY })
  void queryClient.invalidateQueries({ queryKey: SPORTS_QUERY_KEY })
}

export const useCreateCustomSport = () => {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (payload: CreateCustomSportRequest) => sportsApi.createCustom(payload),
    onSuccess: () => invalidateSportsQueries(queryClient),
  })
}

export const useUpdateCustomSport = () => {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, payload }: { id: string; payload: UpdateCustomSportRequest }) =>
      sportsApi.updateCustom(id, payload),
    onSuccess: () => invalidateSportsQueries(queryClient),
  })
}

export const useDeleteCustomSport = () => {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => sportsApi.deleteCustom(id),
    onSuccess: () => invalidateSportsQueries(queryClient),
  })
}

export const useEnableBaseSport = () => {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => sportsApi.enableBase(id),
    onSuccess: () => invalidateSportsQueries(queryClient),
  })
}

export const useDisableBaseSport = () => {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => sportsApi.disableBase(id),
    onSuccess: () => invalidateSportsQueries(queryClient),
  })
}
