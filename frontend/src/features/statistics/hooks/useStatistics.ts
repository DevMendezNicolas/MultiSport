import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { statisticsApi } from '../api/statisticsApi'
import type { StatisticsQueryParams } from '../types'

export const STATISTICS_QUERY_KEY = ['statistics'] as const

export const useStatisticsOverview = (params: StatisticsQueryParams, enabled: boolean) =>
  useQuery({
    queryKey: [...STATISTICS_QUERY_KEY, 'overview', params],
    queryFn: () => statisticsApi.getOverview(params),
    enabled: enabled && Boolean(params.fromDate && params.toDate),
    staleTime: 60_000,
    placeholderData: keepPreviousData,
  })

export const useStatisticsCourtsSports = (params: StatisticsQueryParams, enabled: boolean) =>
  useQuery({
    queryKey: [...STATISTICS_QUERY_KEY, 'courts-sports', params],
    queryFn: () => statisticsApi.getCourtsSports(params),
    enabled: enabled && Boolean(params.fromDate && params.toDate),
    staleTime: 60_000,
    placeholderData: keepPreviousData,
  })

export const useStatisticsTournamentsEvents = (params: StatisticsQueryParams, enabled: boolean) =>
  useQuery({
    queryKey: [...STATISTICS_QUERY_KEY, 'tournaments-events', params],
    queryFn: () => statisticsApi.getTournamentsEvents(params),
    enabled: enabled && Boolean(params.fromDate && params.toDate),
    staleTime: 60_000,
    placeholderData: keepPreviousData,
  })

export const useStatisticsCustomersCoupons = (params: StatisticsQueryParams, enabled: boolean) =>
  useQuery({
    queryKey: [...STATISTICS_QUERY_KEY, 'customers-coupons', params],
    queryFn: () => statisticsApi.getCustomersCoupons(params),
    enabled: enabled && Boolean(params.fromDate && params.toDate),
    staleTime: 60_000,
    placeholderData: keepPreviousData,
  })
