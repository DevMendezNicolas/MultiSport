namespace MultiSport.Api.Features.Tournaments.Models.Dtos;

public sealed record CreateTournamentRequest(
    Guid SportId,
    string Name,
    string? Description,
    string Format,
    DateOnly StartDate,
    DateOnly? EndDate,
    int MatchDurationMinutes,
    bool IsHomeAndAway,
    bool HasThirdPlaceMatch,
    int? GroupCount,
    int? QualifiersPerGroup,
    int BestThirdPlacesCount,
    int? PlayoffQualifiersCount,
    bool PlayoffHomeAndAway,
    string PlayoffAdvantageMode,
    int MinPlayersPerTeam,
    int MaxPlayersPerTeam,
    int PointsWin,
    int PointsDraw,
    int PointsLoss,
    int? SetsToWin,
    int YellowCardsForSuspension,
    bool ResetYellowCardsOnPlayoffs,
    decimal RegistrationFeePerTeam,
    decimal MatchFeePerTeam,
    string FixtureMode
);

public sealed record UpdateTournamentRequest(
    string Name,
    string? Description,
    DateOnly StartDate,
    DateOnly? EndDate,
    int MatchDurationMinutes,
    int MinPlayersPerTeam,
    int MaxPlayersPerTeam,
    int PointsWin,
    int PointsDraw,
    int PointsLoss,
    int? SetsToWin,
    int YellowCardsForSuspension,
    bool ResetYellowCardsOnPlayoffs,
    decimal RegistrationFeePerTeam,
    decimal MatchFeePerTeam,
    string? Format = null,
    bool? IsHomeAndAway = null,
    bool? HasThirdPlaceMatch = null,
    int? GroupCount = null,
    int? QualifiersPerGroup = null,
    int? BestThirdPlacesCount = null,
    int? PlayoffQualifiersCount = null,
    bool? PlayoffHomeAndAway = null,
    string? PlayoffAdvantageMode = null,
    string? FixtureMode = null
);

public sealed record CancelTournamentRequest(string Reason);

public sealed record TournamentSummaryResponse
{
    public Guid Id { get; init; }
    public Guid ComplexId { get; init; }
    public Guid SportId { get; init; }
    public string SportName { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Format { get; init; } = string.Empty;
    public string ScoringMode { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateOnly StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public int MatchDurationMinutes { get; init; }
    public decimal RegistrationFeePerTeam { get; init; }
    public decimal MatchFeePerTeam { get; init; }
    public int TeamsCount { get; init; }
    public int MatchesTotal { get; init; }
    public int MatchesCompleted { get; init; }
    public DateTimeOffset CreatedAt { get; init; }

    public TournamentSummaryResponse() { }

    public TournamentSummaryResponse(
        Guid Id,
        Guid ComplexId,
        Guid SportId,
        string SportName,
        string Name,
        string Format,
        string ScoringMode,
        string Status,
        DateOnly StartDate,
        DateOnly? EndDate,
        int MatchDurationMinutes,
        decimal RegistrationFeePerTeam,
        decimal MatchFeePerTeam,
        int TeamsCount,
        int MatchesTotal,
        int MatchesCompleted,
        DateTimeOffset CreatedAt)
    {
        this.Id = Id;
        this.ComplexId = ComplexId;
        this.SportId = SportId;
        this.SportName = SportName;
        this.Name = Name;
        this.Format = Format;
        this.ScoringMode = ScoringMode;
        this.Status = Status;
        this.StartDate = StartDate;
        this.EndDate = EndDate;
        this.MatchDurationMinutes = MatchDurationMinutes;
        this.RegistrationFeePerTeam = RegistrationFeePerTeam;
        this.MatchFeePerTeam = MatchFeePerTeam;
        this.TeamsCount = TeamsCount;
        this.MatchesTotal = MatchesTotal;
        this.MatchesCompleted = MatchesCompleted;
        this.CreatedAt = CreatedAt;
    }
}

public sealed record TournamentStageResponse(
    Guid Id,
    string StageType,
    string Name,
    int StageOrder,
    string Status,
    bool IsHomeAndAway
);

public sealed record TournamentGroupResponse(
    Guid Id,
    Guid StageId,
    string Name,
    int GroupOrder
);

public sealed record TournamentDetailResponse(
    Guid Id,
    Guid ComplexId,
    Guid SportId,
    string SportName,
    string Name,
    string? Description,
    string Format,
    string ScoringMode,
    string Status,
    DateOnly StartDate,
    DateOnly? EndDate,
    int MatchDurationMinutes,
    bool IsHomeAndAway,
    bool HasThirdPlaceMatch,
    int? GroupCount,
    int? QualifiersPerGroup,
    int BestThirdPlacesCount,
    int? PlayoffQualifiersCount,
    bool PlayoffHomeAndAway,
    string PlayoffAdvantageMode,
    int MinPlayersPerTeam,
    int MaxPlayersPerTeam,
    int PointsWin,
    int PointsDraw,
    int PointsLoss,
    int? SetsToWin,
    int YellowCardsForSuspension,
    bool ResetYellowCardsOnPlayoffs,
    decimal RegistrationFeePerTeam,
    decimal MatchFeePerTeam,
    string FixtureMode,
    Guid? ChampionTeamId,
    string? ChampionTeamName,
    int TeamsCount,
    int MatchesTotal,
    int MatchesCompleted,
    bool HasCompletedMatches,
    IReadOnlyList<TournamentStageResponse> Stages,
    IReadOnlyList<TournamentGroupResponse> Groups,
    DateTimeOffset CreatedAt,
    IReadOnlyList<string>? AllowedEventTypes = null
);

public sealed record CreateTournamentPlayerRequest(
    string FullName,
    string DocumentNumber,
    string? Phone,
    int? JerseyNumber,
    bool IsCaptain,
    Guid? PlayerId = null
);

public sealed record CreateTournamentTeamRequest(
    string Name,
    string CaptainName,
    string CaptainPhone,
    string? CaptainEmail,
    Guid? GroupId,
    int? SeedNumber,
    decimal? RegistrationFeeOverride,
    string? Notes,
    IReadOnlyList<CreateTournamentPlayerRequest> Players,
    Guid? MasterTeamId = null
);

public sealed record UpdateTournamentTeamRequest(
    string Name,
    string CaptainName,
    string CaptainPhone,
    string? CaptainEmail,
    Guid? GroupId,
    int? SeedNumber,
    decimal? RegistrationFeeOverride,
    string? Notes,
    IReadOnlyList<UpsertTournamentPlayerRequest> Players
);

public sealed record UpsertTournamentPlayerRequest(
    Guid? Id,
    string FullName,
    string DocumentNumber,
    string? Phone,
    int? JerseyNumber,
    bool IsCaptain,
    bool IsActive = true,
    Guid? PlayerId = null
);

public sealed record ReplaceTournamentTeamRequest(
    string Name,
    string CaptainName,
    string CaptainPhone,
    string? CaptainEmail,
    decimal? RegistrationFeeOverride,
    string? Notes,
    IReadOnlyList<CreateTournamentPlayerRequest> Players,
    Guid? MasterTeamId = null
);

public sealed record TournamentPlayerResponse(
    Guid Id,
    Guid TeamId,
    string FullName,
    string DocumentNumber,
    string? Phone,
    int? JerseyNumber,
    bool IsCaptain,
    bool IsActive,
    bool IsSuspended,
    Guid PlayerId = default
);

public sealed record TournamentTeamResponse(
    Guid Id,
    Guid TournamentId,
    Guid? GroupId,
    string? GroupName,
    string Name,
    string CaptainName,
    string CaptainPhone,
    string? CaptainEmail,
    int? SeedNumber,
    decimal RegistrationFee,
    decimal RegistrationPaid,
    string RegistrationPaymentStatus,
    decimal MatchFeesTotal,
    decimal MatchFeesPaid,
    decimal TotalBalance,
    string Status,
    Guid? ReplacedByTeamId,
    string? Notes,
    IReadOnlyList<TournamentPlayerResponse> Players,
    Guid MasterTeamId = default
);

public sealed record CatalogTeamPlayerResponse(
    Guid PlayerId,
    string FullName,
    string DocumentNumber,
    string? Phone,
    int? DefaultJerseyNumber,
    bool IsCaptain
);

public sealed record CatalogTeamSummaryResponse
{
    public Guid Id { get; init; }
    public Guid SportId { get; init; }
    public string SportName { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string DefaultCaptainName { get; init; } = string.Empty;
    public string DefaultCaptainPhone { get; init; } = string.Empty;
    public string? DefaultCaptainEmail { get; init; }
    public string? Notes { get; init; }
    public int ActivePlayersCount { get; init; }
    public int TournamentsPlayedCount { get; init; }
    public bool AlreadyRegisteredInTournament { get; init; }

    public CatalogTeamSummaryResponse() { }
}

public sealed record CatalogTeamDetailResponse(
    Guid Id,
    Guid SportId,
    string SportName,
    string Name,
    string DefaultCaptainName,
    string DefaultCaptainPhone,
    string? DefaultCaptainEmail,
    string? Notes,
    bool IsActive,
    IReadOnlyList<CatalogTeamPlayerResponse> HabitualRoster,
    int TournamentsPlayedCount
);

public sealed record PlayerLookupResponse(
    bool Found,
    Guid? PlayerId,
    string? FullName,
    string? DocumentNumber,
    string? Phone,
    bool AlreadyInTournament,
    string? RegisteredTeamNameInTournament,
    IReadOnlyList<string> CurrentTeamNames
);

public sealed record ManualGroupAssignmentItem(Guid TeamId, Guid GroupId);

public sealed record GenerateFixtureRequest(
    string Mode,
    bool AssignGroupsRandomly = true,
    bool ReplaceExistingUnplayed = false,
    IReadOnlyList<ManualGroupAssignmentItem>? ManualGroupAssignments = null
);

public sealed record UpsertManualMatchRequest(
    Guid? MatchId,
    Guid StageId,
    Guid? GroupId,
    int RoundNumber,
    string? RoundLabel,
    Guid HomeTeamId,
    Guid AwayTeamId,
    int LegNumber = 1
);

public sealed record FixtureWarningItem(string Code, string Message);

public sealed record ManualMatchWriteResponse(
    TournamentMatchResponse Match,
    IReadOnlyList<FixtureWarningItem> Warnings
);

public sealed record ManualPlayoffSeedItem(int Seed, Guid TeamId);

public sealed record GeneratePlayoffsRequest(
    bool Publish = true,
    IReadOnlyList<ManualPlayoffSeedItem>? CustomSeeds = null
);

public sealed record MatchSetInput(
    int SetNumber,
    int HomeGames,
    int AwayGames,
    int? HomeTiebreakPoints,
    int? AwayTiebreakPoints
);

public sealed record MatchSetResponse(
    Guid Id,
    int SetNumber,
    int HomeGames,
    int AwayGames,
    int? HomeTiebreakPoints,
    int? AwayTiebreakPoints
);

public sealed record MatchEventInput(
    Guid TeamId,
    Guid PlayerId,
    string EventType,
    int Quantity,
    int? Minute,
    string? Notes
);

public sealed record MatchEventResponse(
    Guid Id,
    Guid TeamId,
    string TeamName,
    Guid PlayerId,
    string PlayerName,
    string EventType,
    int Quantity,
    int? Minute,
    string? Notes
);

public sealed record TournamentMatchResponse(
    Guid Id,
    Guid TournamentId,
    Guid StageId,
    Guid? GroupId,
    string? GroupName,
    Guid? BookingId,
    Guid? CourtId,
    string? CourtName,
    DateTimeOffset? StartTimeUtc,
    DateTimeOffset? EndTimeUtc,
    int RoundNumber,
    string? RoundLabel,
    int MatchOrder,
    int LegNumber,
    string? TieKey,
    Guid? HomeTeamId,
    string? HomeTeamName,
    Guid? AwayTeamId,
    string? AwayTeamName,
    string? HomePlaceholder,
    string? AwayPlaceholder,
    int? HomeSeed,
    int? AwaySeed,
    Guid? NextMatchId,
    string? NextMatchSlot,
    Guid? LoserNextMatchId,
    string? LoserNextMatchSlot,
    bool IsBye,
    string Status,
    int EffectiveDurationMinutes,
    decimal EffectiveMatchFeePerTeam,
    int? HomeScore,
    int? AwayScore,
    int? HomePenaltyScore,
    int? AwayPenaltyScore,
    Guid? WinnerTeamId,
    string? WalkoverWinnerSide,
    string? Notes,
    DateTimeOffset? CompletedAtUtc,
    IReadOnlyList<MatchSetResponse> Sets,
    IReadOnlyList<MatchEventResponse> Events
);

public sealed record TournamentFixtureResponse(
    Guid TournamentId,
    string Format,
    string ScoringMode,
    IReadOnlyList<TournamentStageResponse> Stages,
    IReadOnlyList<TournamentGroupResponse> Groups,
    IReadOnlyList<TournamentMatchResponse> Matches
);

public sealed record ScheduleTournamentMatchRequest(
    Guid CourtId,
    DateTimeOffset StartTimeUtc,
    int? DurationMinutesOverride = null,
    decimal? MatchFeePerTeamOverride = null
);

public sealed record BatchScheduleRoundRequest(
    IReadOnlyList<Guid> CourtIds,
    DateOnly Date,
    string WindowStartLocal,
    string WindowEndLocal
);

public sealed record BatchScheduledMatchItem(
    Guid MatchId,
    Guid BookingId,
    Guid CourtId,
    string CourtName,
    string MatchLabel,
    DateTimeOffset StartTimeUtc,
    DateTimeOffset EndTimeUtc
);

public sealed record BatchUnscheduledMatchItem(
    Guid MatchId,
    string MatchLabel,
    string Reason
);

public sealed record BatchScheduleResponse(
    int ScheduledCount,
    int UnscheduledCount,
    IReadOnlyList<BatchScheduledMatchItem> Scheduled,
    IReadOnlyList<BatchUnscheduledMatchItem> Unscheduled
);

public sealed record CompatibleCourtOperatingWindowResponse(
    int DayOfWeek,
    string StartTime,
    string EndTime
);

public sealed record CompatibleCourtResponse(
    Guid CourtId,
    string CourtName,
    string SurfaceType,
    bool IsCovered,
    int DefaultDurationMinutes,
    decimal BasePrice,
    IReadOnlyList<CompatibleCourtOperatingWindowResponse> OperatingWindows
);

public sealed record RecordMatchResultRequest(
    bool IsWalkover,
    string? WalkoverWinnerSide,
    int? HomeScore,
    int? AwayScore,
    int? HomePenaltyScore,
    int? AwayPenaltyScore,
    IReadOnlyList<MatchSetInput>? Sets,
    IReadOnlyList<MatchEventInput>? Events,
    bool ConfirmSuspendedPlayersOverride = false,
    string? Notes = null
);

public sealed record StandingRowResponse(
    Guid TeamId,
    string TeamName,
    string TeamStatus,
    int Position,
    int Played,
    int Won,
    int Drawn,
    int Lost,
    int GoalsFor,
    int GoalsAgainst,
    int GoalDifference,
    int SetsFor,
    int SetsAgainst,
    int SetsDifference,
    int Points,
    int YellowCards,
    int RedCards
);

public sealed record GroupStandingsResponse(
    Guid? GroupId,
    string GroupName,
    IReadOnlyList<StandingRowResponse> Rows
);

public sealed record TournamentStandingsResponse(
    Guid TournamentId,
    string ScoringMode,
    IReadOnlyList<GroupStandingsResponse> Tables
);

public sealed record TopScorerRowResponse(
    Guid PlayerId,
    string PlayerName,
    Guid TeamId,
    string TeamName,
    int TotalScoreEvents
);

public sealed record CardLeaderRowResponse(
    Guid PlayerId,
    string PlayerName,
    Guid TeamId,
    string TeamName,
    int YellowCards,
    int RedCards
);

public sealed record TournamentSuspensionResponse(
    Guid Id,
    Guid PlayerId,
    string PlayerName,
    Guid TeamId,
    string TeamName,
    Guid? SourceMatchId,
    string Reason,
    int MatchesTotal,
    int MatchesServed,
    int MatchesRemaining,
    string Status,
    bool IsManualOverride,
    string? Notes,
    DateTimeOffset CreatedAt
);

public sealed record TournamentStatsResponse(
    Guid TournamentId,
    string ScoringMode,
    IReadOnlyList<TopScorerRowResponse> TopScorers,
    IReadOnlyList<CardLeaderRowResponse> Cards,
    IReadOnlyList<TournamentSuspensionResponse> Suspensions
);

public sealed record UpdateSuspensionRequest(
    int MatchesTotal,
    string Status,
    string? Notes
);

public sealed record TeamMatchFeeStatusResponse(
    Guid MatchId,
    string RoundLabel,
    string OpponentName,
    decimal ExpectedFee,
    decimal PaidAmount,
    decimal Balance,
    string PaymentStatus
);

public sealed record TeamAccountSummaryResponse(
    Guid TeamId,
    string TeamName,
    string TeamStatus,
    decimal RegistrationFee,
    decimal RegistrationPaid,
    string RegistrationPaymentStatus,
    decimal MatchFeesExpected,
    decimal MatchFeesPaid,
    decimal TotalExpected,
    decimal TotalPaid,
    decimal TotalBalance,
    IReadOnlyList<TeamMatchFeeStatusResponse> MatchFees
);

public sealed record TournamentPaymentResponse(
    Guid Id,
    Guid TournamentId,
    Guid TeamId,
    string TeamName,
    Guid? MatchId,
    string ChargeConcept,
    string PaymentType,
    string PaymentMethod,
    decimal Amount,
    string? ReceiptUrl,
    string? Notes,
    DateTimeOffset CreatedAt
);

public sealed record TournamentLedgerResponse(
    Guid TournamentId,
    decimal TotalExpected,
    decimal TotalCollected,
    decimal TotalPending,
    IReadOnlyList<TeamAccountSummaryResponse> Teams,
    IReadOnlyList<TournamentPaymentResponse> Payments
);

public sealed record RecordTournamentPaymentRequest(
    Guid? MatchId,
    string ChargeConcept,
    string PaymentType,
    string PaymentMethod,
    decimal Amount,
    string? ReceiptUrl,
    string? Notes
);

public sealed record PlayoffPreviewSeedResponse(
    int Seed,
    Guid TeamId,
    string TeamName,
    string SourceLabel
);
