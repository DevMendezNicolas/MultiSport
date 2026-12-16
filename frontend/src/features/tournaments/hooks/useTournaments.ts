import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { tournamentsApi } from '../api/tournamentsApi'
import type {
  BatchScheduleRoundRequest,
  CancelTournamentRequest,
  CreateTournamentRequest,
  CreateTournamentTeamRequest,
  GenerateFixtureRequest,
  GeneratePlayoffsRequest,
  RecordMatchResultRequest,
  RecordTournamentPaymentRequest,
  ReplaceTournamentTeamRequest,
  ScheduleTournamentMatchRequest,
  UpdateSuspensionRequest,
  UpdateTournamentRequest,
  UpdateTournamentTeamRequest,
  UpsertManualMatchRequest,
} from '../types'

export const tournamentKeys = {
  all: ['tournaments'] as const,
  list: (filters?: { status?: string; sportId?: string }) => ['tournaments', 'list', filters ?? {}] as const,
  detail: (id: string) => ['tournaments', id] as const,
  teams: (id: string) => ['tournaments', id, 'teams'] as const,
  reusableTeams: (id: string, search: string) => ['tournaments', id, 'reusable-teams', search] as const,
  catalogTeamDetail: (masterTeamId: string) => ['tournaments', 'catalog-team', masterTeamId] as const,
  fixture: (id: string) => ['tournaments', id, 'fixture'] as const,
  standings: (id: string) => ['tournaments', id, 'standings'] as const,
  stats: (id: string) => ['tournaments', id, 'stats'] as const,
  ledger: (id: string) => ['tournaments', id, 'ledger'] as const,
  compatibleCourts: (id: string) => ['tournaments', id, 'compatible-courts'] as const,
  playoffPreview: (id: string, stageId: string) => ['tournaments', id, 'playoffs-preview', stageId] as const,
}

export const useTournaments = (filters?: { status?: string; sportId?: string }) =>
  useQuery({
    queryKey: tournamentKeys.list(filters),
    queryFn: () => tournamentsApi.getAll(filters),
  })

export const useTournamentDetail = (id: string | undefined) =>
  useQuery({
    queryKey: tournamentKeys.detail(id ?? ''),
    queryFn: () => tournamentsApi.getById(id!),
    enabled: Boolean(id),
  })

export const useTournamentTeams = (id: string | undefined) =>
  useQuery({
    queryKey: tournamentKeys.teams(id ?? ''),
    queryFn: () => tournamentsApi.getTeams(id!),
    enabled: Boolean(id),
  })

export const useReusableTournamentTeams = (
  tournamentId: string | undefined,
  search: string,
  enabled: boolean
) =>
  useQuery({
    queryKey: tournamentKeys.reusableTeams(tournamentId ?? '', search.trim().toLowerCase()),
    queryFn: () => tournamentsApi.getReusableTeams(tournamentId!, search),
    enabled: Boolean(tournamentId) && enabled,
  })

export const useCatalogTeamDetail = (masterTeamId: string | null, enabled: boolean) =>
  useQuery({
    queryKey: tournamentKeys.catalogTeamDetail(masterTeamId ?? ''),
    queryFn: () => tournamentsApi.getCatalogTeamDetail(masterTeamId!),
    enabled: Boolean(masterTeamId) && enabled,
  })

export const useTournamentFixture = (id: string | undefined) =>
  useQuery({
    queryKey: tournamentKeys.fixture(id ?? ''),
    queryFn: () => tournamentsApi.getFixture(id!),
    enabled: Boolean(id),
  })

export const useTournamentStandings = (id: string | undefined) =>
  useQuery({
    queryKey: tournamentKeys.standings(id ?? ''),
    queryFn: () => tournamentsApi.getStandings(id!),
    enabled: Boolean(id),
  })

export const useTournamentStats = (id: string | undefined) =>
  useQuery({
    queryKey: tournamentKeys.stats(id ?? ''),
    queryFn: () => tournamentsApi.getStats(id!),
    enabled: Boolean(id),
  })

export const useTournamentLedger = (id: string | undefined) =>
  useQuery({
    queryKey: tournamentKeys.ledger(id ?? ''),
    queryFn: () => tournamentsApi.getLedger(id!),
    enabled: Boolean(id),
  })

export const useTournamentCompatibleCourts = (id: string | undefined, enabled = true) =>
  useQuery({
    queryKey: tournamentKeys.compatibleCourts(id ?? ''),
    queryFn: () => tournamentsApi.getCompatibleCourts(id!),
    enabled: Boolean(id) && enabled,
  })

export const usePlayoffSeedsPreview = (id: string | undefined, stageId: string | undefined, enabled: boolean) =>
  useQuery({
    queryKey: tournamentKeys.playoffPreview(id ?? '', stageId ?? ''),
    queryFn: () => tournamentsApi.previewPlayoffSeeds(id!, stageId!),
    enabled: Boolean(id) && Boolean(stageId) && enabled,
  })

export const useCreateTournament = () => {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (payload: CreateTournamentRequest) => tournamentsApi.create(payload),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: tournamentKeys.all })
    },
  })
}

export const useUpdateTournament = (tournamentId: string) => {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (payload: UpdateTournamentRequest) => tournamentsApi.update(tournamentId, payload),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: tournamentKeys.all })
      qc.invalidateQueries({ queryKey: tournamentKeys.detail(tournamentId) })
      qc.invalidateQueries({ queryKey: ['bookings'] })
    },
  })
}

export const useCancelTournament = (tournamentId: string) => {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (payload: CancelTournamentRequest) => tournamentsApi.cancel(tournamentId, payload),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: tournamentKeys.all })
      qc.invalidateQueries({ queryKey: tournamentKeys.detail(tournamentId) })
      qc.invalidateQueries({ queryKey: ['bookings'] })
    },
  })
}

export const useCreateTournamentTeam = (tournamentId: string) => {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (payload: CreateTournamentTeamRequest) => tournamentsApi.createTeam(tournamentId, payload),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: tournamentKeys.detail(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.teams(tournamentId) })
      qc.invalidateQueries({ queryKey: ['tournaments', tournamentId, 'reusable-teams'] })
      qc.invalidateQueries({ queryKey: tournamentKeys.standings(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.ledger(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.all })
    },
  })
}

export const useUpdateTournamentTeam = (tournamentId: string) => {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({ teamId, payload }: { teamId: string; payload: UpdateTournamentTeamRequest }) =>
      tournamentsApi.updateTeam(tournamentId, teamId, payload),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: tournamentKeys.teams(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.fixture(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.standings(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.ledger(tournamentId) })
      qc.invalidateQueries({ queryKey: ['bookings'] })
    },
  })
}

export const useReplaceTournamentTeam = (tournamentId: string) => {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({ teamId, payload }: { teamId: string; payload: ReplaceTournamentTeamRequest }) =>
      tournamentsApi.replaceTeam(tournamentId, teamId, payload),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: tournamentKeys.detail(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.teams(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.fixture(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.standings(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.ledger(tournamentId) })
      qc.invalidateQueries({ queryKey: ['bookings'] })
    },
  })
}

export const useWithdrawTournamentTeam = (tournamentId: string) => {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (teamId: string) => tournamentsApi.withdrawTeam(tournamentId, teamId),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: tournamentKeys.detail(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.teams(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.fixture(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.standings(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.ledger(tournamentId) })
      qc.invalidateQueries({ queryKey: ['bookings'] })
    },
  })
}

export const useGenerateFixture = (tournamentId: string) => {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (payload: GenerateFixtureRequest) => tournamentsApi.generateFixture(tournamentId, payload),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: tournamentKeys.detail(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.teams(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.fixture(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.standings(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.all })
      qc.invalidateQueries({ queryKey: ['bookings'] })
    },
  })
}

export const useUpsertManualMatch = (tournamentId: string) => {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (payload: UpsertManualMatchRequest) => tournamentsApi.upsertManualMatch(tournamentId, payload),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: tournamentKeys.detail(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.fixture(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.all })
      qc.invalidateQueries({ queryKey: ['bookings'] })
    },
  })
}

export const useDeleteManualMatch = (tournamentId: string) => {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (matchId: string) => tournamentsApi.deleteManualMatch(tournamentId, matchId),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: tournamentKeys.detail(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.fixture(tournamentId) })
      qc.invalidateQueries({ queryKey: ['bookings'] })
    },
  })
}

export const useGeneratePlayoffs = (tournamentId: string) => {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({ stageId, payload }: { stageId: string; payload: GeneratePlayoffsRequest }) =>
      tournamentsApi.generatePlayoffs(tournamentId, stageId, payload),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: tournamentKeys.detail(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.fixture(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.standings(tournamentId) })
    },
  })
}

export const useScheduleTournamentMatch = (tournamentId: string) => {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({ matchId, payload }: { matchId: string; payload: ScheduleTournamentMatchRequest }) =>
      tournamentsApi.scheduleMatch(tournamentId, matchId, payload),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: tournamentKeys.fixture(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.teams(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.ledger(tournamentId) })
      qc.invalidateQueries({ queryKey: ['bookings'] })
    },
  })
}

export const useBatchScheduleRound = (tournamentId: string) => {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({
      stageId,
      roundNumber,
      payload,
    }: {
      stageId: string
      roundNumber: number
      payload: BatchScheduleRoundRequest
    }) => tournamentsApi.batchScheduleRound(tournamentId, stageId, roundNumber, payload),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: tournamentKeys.fixture(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.teams(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.ledger(tournamentId) })
      qc.invalidateQueries({ queryKey: ['bookings'] })
    },
  })
}

export const useUnscheduleTournamentMatch = (tournamentId: string) => {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (matchId: string) => tournamentsApi.unscheduleMatch(tournamentId, matchId),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: tournamentKeys.fixture(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.teams(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.ledger(tournamentId) })
      qc.invalidateQueries({ queryKey: ['bookings'] })
    },
  })
}

export const useRecordMatchResult = (tournamentId: string) => {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({ matchId, payload }: { matchId: string; payload: RecordMatchResultRequest }) =>
      tournamentsApi.recordMatchResult(tournamentId, matchId, payload),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: tournamentKeys.detail(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.fixture(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.standings(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.stats(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.teams(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.all })
      qc.invalidateQueries({ queryKey: ['bookings'] })
    },
  })
}

export const useUpdateSuspension = (tournamentId: string) => {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({ suspensionId, payload }: { suspensionId: string; payload: UpdateSuspensionRequest }) =>
      tournamentsApi.updateSuspension(tournamentId, suspensionId, payload),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: tournamentKeys.stats(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.teams(tournamentId) })
    },
  })
}

export const useRecordTournamentPayment = (tournamentId: string) => {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({ teamId, payload }: { teamId: string; payload: RecordTournamentPaymentRequest }) =>
      tournamentsApi.recordPayment(tournamentId, teamId, payload),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: tournamentKeys.ledger(tournamentId) })
      qc.invalidateQueries({ queryKey: tournamentKeys.teams(tournamentId) })
      qc.invalidateQueries({ queryKey: ['bookings'] })
    },
  })
}
