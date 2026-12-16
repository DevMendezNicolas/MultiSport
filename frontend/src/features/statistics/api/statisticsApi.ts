import { api } from '@/lib/axios'
import type {
  StatisticsCourtsSportsResponse,
  StatisticsCustomersCouponsResponse,
  StatisticsOverviewResponse,
  StatisticsQueryParams,
  StatisticsTournamentsEventsResponse,
} from '../types'

function buildQueryParams(params: StatisticsQueryParams): Record<string, string> {
  const query: Record<string, string> = {
    fromDate: params.fromDate,
    toDate: params.toDate,
    activityType: params.activityType,
  }

  if (params.courtId) {
    query.courtId = params.courtId
  }
  if (params.sportId) {
    query.sportId = params.sportId
  }

  return query
}

export const statisticsApi = {
  getOverview: async (params: StatisticsQueryParams): Promise<StatisticsOverviewResponse> => {
    const response = await api.get<StatisticsOverviewResponse>('/statistics/overview', {
      params: buildQueryParams(params),
    })
    return response.data
  },

  getCourtsSports: async (params: StatisticsQueryParams): Promise<StatisticsCourtsSportsResponse> => {
    const response = await api.get<StatisticsCourtsSportsResponse>('/statistics/courts-sports', {
      params: buildQueryParams(params),
    })
    return response.data
  },

  getTournamentsEvents: async (
    params: StatisticsQueryParams
  ): Promise<StatisticsTournamentsEventsResponse> => {
    const response = await api.get<StatisticsTournamentsEventsResponse>(
      '/statistics/tournaments-events',
      {
        params: buildQueryParams(params),
      }
    )
    return response.data
  },

  getCustomersCoupons: async (
    params: StatisticsQueryParams
  ): Promise<StatisticsCustomersCouponsResponse> => {
    const response = await api.get<StatisticsCustomersCouponsResponse>(
      '/statistics/customers-coupons',
      {
        params: buildQueryParams(params),
      }
    )
    return response.data
  },
}
