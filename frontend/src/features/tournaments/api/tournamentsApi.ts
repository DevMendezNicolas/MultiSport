import axios from 'axios'
import { api } from '@/lib/axios'
import type {
  BatchScheduleResponse,
  BatchScheduleRoundRequest,
  CancelTournamentRequest,
  CatalogTeamDetailResponse,
  CatalogTeamSummaryResponse,
  CompatibleCourtResponse,
  CreateTournamentRequest,
  CreateTournamentTeamRequest,
  GenerateFixtureRequest,
  GeneratePlayoffsRequest,
  ManualMatchWriteResponse,
  PlayerLookupResponse,
  PlayoffPreviewSeedResponse,
  RecordMatchResultRequest,
  RecordTournamentPaymentRequest,
  ReplaceTournamentTeamRequest,
  ScheduleTournamentMatchRequest,
  TournamentDetailResponse,
  TournamentFixtureResponse,
  TournamentLedgerResponse,
  TournamentMatchResponse,
  TournamentPaymentResponse,
  TournamentStandingsResponse,
  TournamentStatsResponse,
  TournamentSummaryResponse,
  TournamentSuspensionResponse,
  TournamentTeamResponse,
  UpdateSuspensionRequest,
  UpdateTournamentRequest,
  UpdateTournamentTeamRequest,
  UpsertManualMatchRequest,
} from '../types'

interface ProblemDetailsPayload {
  title?: string
  detail?: string
  errors?: Record<string, string[]>
  requiresSuspendedOverride?: boolean
  suspendedPlayers?: string[]
}

export interface ExtractedTournamentError {
  message: string
  requiresSuspendedOverride: boolean
  suspendedPlayers: string[]
}

export function extractTournamentError(error: unknown, fallback: string): ExtractedTournamentError {
  if (axios.isAxiosError<ProblemDetailsPayload>(error)) {
    const payload = error.response?.data
    if (payload) {
      if (payload.errors) {
        const firstFieldErrors = Object.values(payload.errors).flat()
        if (firstFieldErrors.length > 0) {
          return {
            message: firstFieldErrors[0],
            requiresSuspendedOverride: false,
            suspendedPlayers: [],
          }
        }
      }
      return {
        message: payload.detail || payload.title || fallback,
        requiresSuspendedOverride: Boolean(payload.requiresSuspendedOverride),
        suspendedPlayers: Array.isArray(payload.suspendedPlayers) ? payload.suspendedPlayers : [],
      }
    }
  }
  return {
    message: fallback,
    requiresSuspendedOverride: false,
    suspendedPlayers: [],
  }
}

export const tournamentsApi = {
  getAll: async (params?: { status?: string; sportId?: string }): Promise<TournamentSummaryResponse[]> => {
    const { data } = await api.get<TournamentSummaryResponse[]>('/tournaments', { params })
    return data
  },

  getById: async (id: string): Promise<TournamentDetailResponse> => {
    const { data } = await api.get<TournamentDetailResponse>(`/tournaments/${id}`)
    return data
  },

  create: async (payload: CreateTournamentRequest): Promise<TournamentDetailResponse> => {
    const { data } = await api.post<TournamentDetailResponse>('/tournaments', payload)
    return data
  },

  update: async (id: string, payload: UpdateTournamentRequest): Promise<TournamentDetailResponse> => {
    const { data } = await api.put<TournamentDetailResponse>(`/tournaments/${id}`, payload)
    return data
  },

  cancel: async (id: string, payload: CancelTournamentRequest): Promise<void> => {
    await api.post(`/tournaments/${id}/cancel`, payload)
  },

  getTeams: async (id: string): Promise<TournamentTeamResponse[]> => {
    const { data } = await api.get<TournamentTeamResponse[]>(`/tournaments/${id}/teams`)
    return data
  },

  getReusableTeams: async (id: string, search?: string): Promise<CatalogTeamSummaryResponse[]> => {
    const { data } = await api.get<CatalogTeamSummaryResponse[]>(`/tournaments/${id}/reusable-teams`, {
      params: search?.trim() ? { search: search.trim() } : undefined,
    })
    return data
  },

  getCatalogTeamDetail: async (masterTeamId: string): Promise<CatalogTeamDetailResponse> => {
    const { data } = await api.get<CatalogTeamDetailResponse>(`/tournaments/catalog/teams/${masterTeamId}`)
    return data
  },

  lookupPlayerByDni: async (
    documentNumber: string,
    tournamentId?: string
  ): Promise<PlayerLookupResponse> => {
    const { data } = await api.get<PlayerLookupResponse>('/tournaments/catalog/players/lookup', {
      params: { documentNumber, tournamentId },
    })
    return data
  },

  createTeam: async (id: string, payload: CreateTournamentTeamRequest): Promise<TournamentTeamResponse> => {
    const { data } = await api.post<TournamentTeamResponse>(`/tournaments/${id}/teams`, payload)
    return data
  },

  updateTeam: async (
    id: string,
    teamId: string,
    payload: UpdateTournamentTeamRequest
  ): Promise<TournamentTeamResponse> => {
    const { data } = await api.put<TournamentTeamResponse>(`/tournaments/${id}/teams/${teamId}`, payload)
    return data
  },

  replaceTeam: async (
    id: string,
    teamId: string,
    payload: ReplaceTournamentTeamRequest
  ): Promise<TournamentTeamResponse> => {
    const { data } = await api.post<TournamentTeamResponse>(`/tournaments/${id}/teams/${teamId}/replace`, payload)
    return data
  },

  withdrawTeam: async (id: string, teamId: string): Promise<void> => {
    await api.post(`/tournaments/${id}/teams/${teamId}/withdraw`)
  },

  getFixture: async (id: string): Promise<TournamentFixtureResponse> => {
    const { data } = await api.get<TournamentFixtureResponse>(`/tournaments/${id}/fixture`)
    return data
  },

  generateFixture: async (id: string, payload: GenerateFixtureRequest): Promise<TournamentFixtureResponse> => {
    const { data } = await api.post<TournamentFixtureResponse>(`/tournaments/${id}/fixture/generate`, payload)
    return data
  },

  upsertManualMatch: async (id: string, payload: UpsertManualMatchRequest): Promise<ManualMatchWriteResponse> => {
    const { data } = await api.post<ManualMatchWriteResponse>(`/tournaments/${id}/fixture/manual-matches`, payload)
    return data
  },

  deleteManualMatch: async (id: string, matchId: string): Promise<void> => {
    await api.delete(`/tournaments/${id}/fixture/manual-matches/${matchId}`)
  },

  previewPlayoffSeeds: async (id: string, stageId: string): Promise<PlayoffPreviewSeedResponse[]> => {
    const { data } = await api.get<PlayoffPreviewSeedResponse[]>(`/tournaments/${id}/stages/${stageId}/playoffs-preview`)
    return data
  },

  generatePlayoffs: async (
    id: string,
    stageId: string,
    payload: GeneratePlayoffsRequest
  ): Promise<TournamentFixtureResponse> => {
    const { data } = await api.post<TournamentFixtureResponse>(
      `/tournaments/${id}/stages/${stageId}/generate-playoffs`,
      payload
    )
    return data
  },

  getCompatibleCourts: async (id: string): Promise<CompatibleCourtResponse[]> => {
    const { data } = await api.get<CompatibleCourtResponse[]>(`/tournaments/${id}/compatible-courts`)
    return data
  },

  scheduleMatch: async (
    id: string,
    matchId: string,
    payload: ScheduleTournamentMatchRequest
  ): Promise<TournamentMatchResponse> => {
    const { data } = await api.post<TournamentMatchResponse>(`/tournaments/${id}/matches/${matchId}/schedule`, payload)
    return data
  },

  batchScheduleRound: async (
    id: string,
    stageId: string,
    roundNumber: number,
    payload: BatchScheduleRoundRequest
  ): Promise<BatchScheduleResponse> => {
    const { data } = await api.post<BatchScheduleResponse>(
      `/tournaments/${id}/stages/${stageId}/rounds/${roundNumber}/schedule-batch`,
      payload
    )
    return data
  },

  unscheduleMatch: async (id: string, matchId: string): Promise<void> => {
    await api.post(`/tournaments/${id}/matches/${matchId}/unschedule`)
  },

  recordMatchResult: async (
    id: string,
    matchId: string,
    payload: RecordMatchResultRequest
  ): Promise<TournamentMatchResponse> => {
    const { data } = await api.post<TournamentMatchResponse>(`/tournaments/${id}/matches/${matchId}/result`, payload)
    return data
  },

  getStandings: async (id: string): Promise<TournamentStandingsResponse> => {
    const { data } = await api.get<TournamentStandingsResponse>(`/tournaments/${id}/standings`)
    return data
  },

  getStats: async (id: string): Promise<TournamentStatsResponse> => {
    const { data } = await api.get<TournamentStatsResponse>(`/tournaments/${id}/stats`)
    return data
  },

  updateSuspension: async (
    id: string,
    suspensionId: string,
    payload: UpdateSuspensionRequest
  ): Promise<TournamentSuspensionResponse> => {
    const { data } = await api.put<TournamentSuspensionResponse>(
      `/tournaments/${id}/suspensions/${suspensionId}`,
      payload
    )
    return data
  },

  getLedger: async (id: string): Promise<TournamentLedgerResponse> => {
    const { data } = await api.get<TournamentLedgerResponse>(`/tournaments/${id}/payments`)
    return data
  },

  recordPayment: async (
    id: string,
    teamId: string,
    payload: RecordTournamentPaymentRequest
  ): Promise<TournamentPaymentResponse> => {
    const { data } = await api.post<TournamentPaymentResponse>(`/tournaments/${id}/teams/${teamId}/payments`, payload)
    return data
  },
}
