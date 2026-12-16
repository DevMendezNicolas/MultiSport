export type TournamentFormat = 'league' | 'knockout' | 'league_playoffs' | 'groups_playoffs'
export type TournamentScoringMode = 'goals_points' | 'sets_games'
export type TournamentStatus = 'draft' | 'in_progress' | 'completed' | 'cancelled'
export type TournamentStageType = 'league' | 'groups' | 'knockout'
export type TournamentStageStatus = 'pending' | 'in_progress' | 'completed'
export type TournamentTeamStatus = 'active' | 'withdrawn' | 'replaced'
export type TournamentMatchStatus = 'unscheduled' | 'scheduled' | 'completed' | 'walkover' | 'cancelled'
export type PlayoffAdvantageMode = 'penalties' | 'higher_seed_advantage'
export type FixtureMode = 'random' | 'manual'
export type MatchEventType = 'goal' | 'own_goal' | 'point' | 'yellow_card' | 'red_card'
export type ChargeConcept = 'registration' | 'match_fee'
export type TournamentPaymentType = 'payment' | 'refund' | 'adjustment'
export type TournamentPaymentMethod = 'cash' | 'transfer' | 'card' | 'mercadopago'
export type SuspensionStatus = 'active' | 'served' | 'lifted'
export type PaymentStatus = 'pending' | 'partial' | 'paid'

export interface CreateTournamentRequest {
  sportId: string
  name: string
  description: string | null
  format: TournamentFormat
  startDate: string
  endDate: string | null
  matchDurationMinutes: number
  isHomeAndAway: boolean
  hasThirdPlaceMatch: boolean
  groupCount: number | null
  qualifiersPerGroup: number | null
  bestThirdPlacesCount: number
  playoffQualifiersCount: number | null
  playoffHomeAndAway: boolean
  playoffAdvantageMode: PlayoffAdvantageMode
  minPlayersPerTeam: number
  maxPlayersPerTeam: number
  pointsWin: number
  pointsDraw: number
  pointsLoss: number
  setsToWin: number | null
  yellowCardsForSuspension: number
  resetYellowCardsOnPlayoffs: boolean
  registrationFeePerTeam: number
  matchFeePerTeam: number
  fixtureMode: FixtureMode
}

export interface UpdateTournamentRequest {
  name: string
  description: string | null
  startDate: string
  endDate: string | null
  matchDurationMinutes: number
  minPlayersPerTeam: number
  maxPlayersPerTeam: number
  pointsWin: number
  pointsDraw: number
  pointsLoss: number
  setsToWin: number | null
  yellowCardsForSuspension: number
  resetYellowCardsOnPlayoffs: boolean
  registrationFeePerTeam: number
  matchFeePerTeam: number
  format?: TournamentFormat | null
  isHomeAndAway?: boolean | null
  hasThirdPlaceMatch?: boolean | null
  groupCount?: number | null
  qualifiersPerGroup?: number | null
  bestThirdPlacesCount?: number | null
  playoffQualifiersCount?: number | null
  playoffHomeAndAway?: boolean | null
  playoffAdvantageMode?: PlayoffAdvantageMode | null
  fixtureMode?: FixtureMode | null
}

export interface CancelTournamentRequest {
  reason: string
}

export interface TournamentSummaryResponse {
  id: string
  complexId: string
  sportId: string
  sportName: string
  name: string
  format: TournamentFormat
  scoringMode: TournamentScoringMode
  status: TournamentStatus
  startDate: string
  endDate: string | null
  matchDurationMinutes: number
  registrationFeePerTeam: number
  matchFeePerTeam: number
  teamsCount: number
  matchesTotal: number
  matchesCompleted: number
  createdAt: string
}

export interface TournamentStageResponse {
  id: string
  stageType: TournamentStageType
  name: string
  stageOrder: number
  status: TournamentStageStatus
  isHomeAndAway: boolean
}

export interface TournamentGroupResponse {
  id: string
  stageId: string
  name: string
  groupOrder: number
}

export interface TournamentDetailResponse {
  id: string
  complexId: string
  sportId: string
  sportName: string
  name: string
  description: string | null
  format: TournamentFormat
  scoringMode: TournamentScoringMode
  status: TournamentStatus
  startDate: string
  endDate: string | null
  matchDurationMinutes: number
  isHomeAndAway: boolean
  hasThirdPlaceMatch: boolean
  groupCount: number | null
  qualifiersPerGroup: number | null
  bestThirdPlacesCount: number
  playoffQualifiersCount: number | null
  playoffHomeAndAway: boolean
  playoffAdvantageMode: PlayoffAdvantageMode
  minPlayersPerTeam: number
  maxPlayersPerTeam: number
  pointsWin: number
  pointsDraw: number
  pointsLoss: number
  setsToWin: number | null
  yellowCardsForSuspension: number
  resetYellowCardsOnPlayoffs: boolean
  registrationFeePerTeam: number
  matchFeePerTeam: number
  fixtureMode: FixtureMode
  championTeamId: string | null
  championTeamName: string | null
  teamsCount: number
  matchesTotal: number
  matchesCompleted: number
  hasCompletedMatches: boolean
  stages: TournamentStageResponse[]
  groups: TournamentGroupResponse[]
  createdAt: string
  allowedEventTypes?: MatchEventType[]
}

export interface CreateTournamentPlayerRequest {
  fullName: string
  documentNumber: string
  phone: string | null
  jerseyNumber: number | null
  isCaptain: boolean
  playerId?: string | null
}

export interface UpsertTournamentPlayerRequest extends CreateTournamentPlayerRequest {
  id: string | null
  isActive: boolean
}

export interface CreateTournamentTeamRequest {
  name: string
  captainName: string
  captainPhone: string
  captainEmail: string | null
  groupId: string | null
  seedNumber: number | null
  registrationFeeOverride: number | null
  notes: string | null
  players: CreateTournamentPlayerRequest[]
  masterTeamId?: string | null
}

export interface UpdateTournamentTeamRequest {
  name: string
  captainName: string
  captainPhone: string
  captainEmail: string | null
  groupId: string | null
  seedNumber: number | null
  registrationFeeOverride: number | null
  notes: string | null
  players: UpsertTournamentPlayerRequest[]
}

export interface ReplaceTournamentTeamRequest {
  name: string
  captainName: string
  captainPhone: string
  captainEmail: string | null
  registrationFeeOverride: number | null
  notes: string | null
  players: CreateTournamentPlayerRequest[]
  masterTeamId?: string | null
}

export interface TournamentPlayerResponse {
  id: string
  teamId: string
  playerId?: string
  fullName: string
  documentNumber: string
  phone: string | null
  jerseyNumber: number | null
  isCaptain: boolean
  isActive: boolean
  isSuspended: boolean
}

export interface TournamentTeamResponse {
  id: string
  tournamentId: string
  masterTeamId?: string
  groupId: string | null
  groupName: string | null
  name: string
  captainName: string
  captainPhone: string
  captainEmail: string | null
  seedNumber: number | null
  registrationFee: number
  registrationPaid: number
  registrationPaymentStatus: PaymentStatus
  matchFeesTotal: number
  matchFeesPaid: number
  totalBalance: number
  status: TournamentTeamStatus
  replacedByTeamId: string | null
  notes: string | null
  players: TournamentPlayerResponse[]
}

export interface CatalogTeamPlayerResponse {
  playerId: string
  fullName: string
  documentNumber: string
  phone: string | null
  defaultJerseyNumber: number | null
  isCaptain: boolean
}

export interface CatalogTeamSummaryResponse {
  id: string
  sportId: string
  sportName: string
  name: string
  defaultCaptainName: string
  defaultCaptainPhone: string
  defaultCaptainEmail: string | null
  notes: string | null
  activePlayersCount: number
  tournamentsPlayedCount: number
  alreadyRegisteredInTournament: boolean
}

export interface CatalogTeamDetailResponse {
  id: string
  sportId: string
  sportName: string
  name: string
  defaultCaptainName: string
  defaultCaptainPhone: string
  defaultCaptainEmail: string | null
  notes: string | null
  isActive: boolean
  habitualRoster: CatalogTeamPlayerResponse[]
  tournamentsPlayedCount: number
}

export interface PlayerLookupResponse {
  found: boolean
  playerId: string | null
  fullName: string | null
  documentNumber: string | null
  phone: string | null
  alreadyInTournament: boolean
  registeredTeamNameInTournament: string | null
  currentTeamNames: string[]
}

export interface ManualGroupAssignmentItem {
  teamId: string
  groupId: string
}

export interface GenerateFixtureRequest {
  mode: 'random' | 'manual_empty'
  assignGroupsRandomly?: boolean
  replaceExistingUnplayed?: boolean
  manualGroupAssignments?: ManualGroupAssignmentItem[] | null
}

export interface UpsertManualMatchRequest {
  matchId: string | null
  stageId: string
  groupId: string | null
  roundNumber: number
  roundLabel: string | null
  homeTeamId: string
  awayTeamId: string
  legNumber: number
}

export interface FixtureWarningItem {
  code: string
  message: string
}

export interface ManualMatchWriteResponse {
  match: TournamentMatchResponse
  warnings: FixtureWarningItem[]
}

export interface PlayoffPreviewSeedResponse {
  seed: number
  teamId: string
  teamName: string
  sourceLabel: string
}

export interface GeneratePlayoffsRequest {
  publish: boolean
  customSeeds?: Array<{ seed: number; teamId: string }> | null
}

export interface MatchSetInput {
  setNumber: number
  homeGames: number
  awayGames: number
  homeTiebreakPoints: number | null
  awayTiebreakPoints: number | null
}

export interface MatchSetResponse extends MatchSetInput {
  id: string
}

export interface MatchEventInput {
  teamId: string
  playerId: string
  eventType: MatchEventType
  quantity: number
  minute: number | null
  notes: string | null
}

export interface MatchEventResponse extends MatchEventInput {
  id: string
  teamName: string
  playerName: string
}

export interface TournamentMatchResponse {
  id: string
  tournamentId: string
  stageId: string
  groupId: string | null
  groupName: string | null
  bookingId: string | null
  courtId: string | null
  courtName: string | null
  startTimeUtc: string | null
  endTimeUtc: string | null
  roundNumber: number
  roundLabel: string | null
  matchOrder: number
  legNumber: number
  tieKey: string | null
  homeTeamId: string | null
  homeTeamName: string | null
  awayTeamId: string | null
  awayTeamName: string | null
  homePlaceholder: string | null
  awayPlaceholder: string | null
  homeSeed: number | null
  awaySeed: number | null
  nextMatchId: string | null
  nextMatchSlot: string | null
  loserNextMatchId: string | null
  loserNextMatchSlot: string | null
  isBye: boolean
  status: TournamentMatchStatus
  effectiveDurationMinutes: number
  effectiveMatchFeePerTeam: number
  homeScore: number | null
  awayScore: number | null
  homePenaltyScore: number | null
  awayPenaltyScore: number | null
  winnerTeamId: string | null
  walkoverWinnerSide: string | null
  notes: string | null
  completedAtUtc: string | null
  sets: MatchSetResponse[]
  events: MatchEventResponse[]
}

export interface TournamentFixtureResponse {
  tournamentId: string
  format: TournamentFormat
  scoringMode: TournamentScoringMode
  stages: TournamentStageResponse[]
  groups: TournamentGroupResponse[]
  matches: TournamentMatchResponse[]
}

export interface ScheduleTournamentMatchRequest {
  courtId: string
  startTimeUtc: string
  durationMinutesOverride: number | null
  matchFeePerTeamOverride: number | null
}

export interface BatchScheduleRoundRequest {
  courtIds: string[]
  date: string
  windowStartLocal: string
  windowEndLocal: string
}

export interface BatchScheduledMatchItem {
  matchId: string
  bookingId: string
  courtId: string
  courtName: string
  matchLabel: string
  startTimeUtc: string
  endTimeUtc: string
}

export interface BatchUnscheduledMatchItem {
  matchId: string
  matchLabel: string
  reason: string
}

export interface BatchScheduleResponse {
  scheduledCount: number
  unscheduledCount: number
  scheduled: BatchScheduledMatchItem[]
  unscheduled: BatchUnscheduledMatchItem[]
}

export interface CompatibleCourtOperatingWindowResponse {
  dayOfWeek: number
  startTime: string
  endTime: string
}

export interface CompatibleCourtResponse {
  courtId: string
  courtName: string
  surfaceType: string
  isCovered: boolean
  defaultDurationMinutes: number
  basePrice: number
  operatingWindows: CompatibleCourtOperatingWindowResponse[]
}

export interface RecordMatchResultRequest {
  isWalkover: boolean
  walkoverWinnerSide: 'home' | 'away' | null
  homeScore: number | null
  awayScore: number | null
  homePenaltyScore: number | null
  awayPenaltyScore: number | null
  sets: MatchSetInput[] | null
  events: MatchEventInput[] | null
  confirmSuspendedPlayersOverride: boolean
  notes: string | null
}

export interface StandingRow {
  teamId: string
  teamName: string
  teamStatus: TournamentTeamStatus
  position: number
  played: number
  won: number
  drawn: number
  lost: number
  goalsFor: number
  goalsAgainst: number
  goalDifference: number
  setsFor: number
  setsAgainst: number
  setsDifference: number
  points: number
  yellowCards: number
  redCards: number
}

export interface GroupStandingsResponse {
  groupId: string | null
  groupName: string
  rows: StandingRow[]
}

export interface TournamentStandingsResponse {
  tournamentId: string
  scoringMode: TournamentScoringMode
  tables: GroupStandingsResponse[]
}

export interface TopScorerRowResponse {
  playerId: string
  playerName: string
  teamId: string
  teamName: string
  totalScoreEvents: number
}

export interface CardLeaderRowResponse {
  playerId: string
  playerName: string
  teamId: string
  teamName: string
  yellowCards: number
  redCards: number
}

export interface TournamentSuspensionResponse {
  id: string
  playerId: string
  playerName: string
  teamId: string
  teamName: string
  sourceMatchId: string | null
  reason: 'red_card' | 'yellow_accumulation' | 'manual'
  matchesTotal: number
  matchesServed: number
  matchesRemaining: number
  status: SuspensionStatus
  isManualOverride: boolean
  notes: string | null
  createdAt: string
}

export interface TournamentStatsResponse {
  tournamentId: string
  scoringMode: TournamentScoringMode
  topScorers: TopScorerRowResponse[]
  cards: CardLeaderRowResponse[]
  suspensions: TournamentSuspensionResponse[]
}

export interface UpdateSuspensionRequest {
  matchesTotal: number
  status: SuspensionStatus
  notes: string | null
}

export interface TeamMatchFeeStatusResponse {
  matchId: string
  roundLabel: string
  opponentName: string
  expectedFee: number
  paidAmount: number
  balance: number
  paymentStatus: PaymentStatus
}

export interface TeamAccountSummaryResponse {
  teamId: string
  teamName: string
  teamStatus: TournamentTeamStatus
  registrationFee: number
  registrationPaid: number
  registrationPaymentStatus: PaymentStatus
  matchFeesExpected: number
  matchFeesPaid: number
  totalExpected: number
  totalPaid: number
  totalBalance: number
  matchFees: TeamMatchFeeStatusResponse[]
}

export interface TournamentPaymentResponse {
  id: string
  tournamentId: string
  teamId: string
  teamName: string
  matchId: string | null
  chargeConcept: ChargeConcept
  paymentType: TournamentPaymentType
  paymentMethod: TournamentPaymentMethod
  amount: number
  receiptUrl: string | null
  notes: string | null
  createdAt: string
}

export interface TournamentLedgerResponse {
  tournamentId: string
  totalExpected: number
  totalCollected: number
  totalPending: number
  teams: TeamAccountSummaryResponse[]
  payments: TournamentPaymentResponse[]
}

export interface RecordTournamentPaymentRequest {
  matchId: string | null
  chargeConcept: ChargeConcept
  paymentType: TournamentPaymentType
  paymentMethod: TournamentPaymentMethod
  amount: number
  receiptUrl: string | null
  notes: string | null
}
