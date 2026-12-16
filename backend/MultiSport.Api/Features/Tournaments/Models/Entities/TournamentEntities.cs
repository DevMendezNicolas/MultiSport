namespace MultiSport.Api.Features.Tournaments.Models.Entities;

public static class TournamentConstants
{
    public static readonly string[] ValidFormats =
        ["league", "knockout", "league_playoffs", "groups_playoffs"];

    public static readonly string[] ValidScoringModes =
        ["goals_points", "sets_games"];

    public static readonly string[] ValidStatuses =
        ["draft", "in_progress", "completed", "cancelled"];

    public static readonly string[] ValidPlayoffAdvantageModes =
        ["penalties", "higher_seed_advantage"];

    public static readonly string[] ValidFixtureModes =
        ["random", "manual"];

    public static readonly string[] ValidEventTypes =
        ["goal", "own_goal", "point", "yellow_card", "red_card"];

    public static readonly string[] ValidChargeConcepts =
        ["registration", "match_fee"];

    public static readonly string[] ValidPaymentTypes =
        ["payment", "refund", "adjustment"];

    public static readonly string[] ValidPaymentMethods =
        ["cash", "transfer", "card", "mercadopago"];

    public static readonly string[] ValidSuspensionStatuses =
        ["active", "served", "lifted"];

    private static readonly string[] FootballAndHandballEventTypes =
        ["goal", "own_goal", "yellow_card", "red_card"];

    private static readonly string[] PointOnlyEventTypes =
        ["point"];

    private static readonly HashSet<string> SetsSports = new(StringComparer.OrdinalIgnoreCase)
    {
        "Padel",
        "Pádel",
        "Tenis",
        "Tennis",
        "Voley",
        "Vóley",
        "Volley"
    };

    public static string InferScoringMode(string sportName) =>
        SetsSports.Contains(sportName.Trim()) ? "sets_games" : "goals_points";

    public static IReadOnlyList<string> GetAllowedEventTypesForSport(string? sportName)
    {
        var normalized = NormalizeSportName(sportName);
        if (string.IsNullOrEmpty(normalized))
        {
            return Array.Empty<string>();
        }

        if (normalized.Contains("futbol", StringComparison.Ordinal) ||
            normalized.Contains("futsal", StringComparison.Ordinal) ||
            normalized.Contains("football", StringComparison.Ordinal) ||
            normalized.Contains("handball", StringComparison.Ordinal) ||
            normalized.Contains("balonmano", StringComparison.Ordinal) ||
            normalized.Contains("hockey", StringComparison.Ordinal))
        {
            return FootballAndHandballEventTypes;
        }

        if (normalized.Contains("voley", StringComparison.Ordinal) ||
            normalized.Contains("volley", StringComparison.Ordinal) ||
            normalized.Contains("voleibol", StringComparison.Ordinal) ||
            normalized.Contains("basket", StringComparison.Ordinal) ||
            normalized.Contains("basquet", StringComparison.Ordinal) ||
            normalized.Contains("baloncesto", StringComparison.Ordinal) ||
            normalized.Contains("padel", StringComparison.Ordinal) ||
            normalized.Contains("tenis", StringComparison.Ordinal) ||
            normalized.Contains("tennis", StringComparison.Ordinal))
        {
            return PointOnlyEventTypes;
        }

        // Para deportes sin reglas estadísticas definidas explícitamente no se reutilizan las de fútbol.
        return Array.Empty<string>();
    }

    public static bool IsEventTypeAllowedForSport(string? sportName, string? eventType)
    {
        if (string.IsNullOrWhiteSpace(eventType))
        {
            return false;
        }

        var allowed = GetAllowedEventTypesForSport(sportName);
        return allowed.Contains(eventType.Trim(), StringComparer.OrdinalIgnoreCase);
    }

    public static string NormalizeDni(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        return new string(raw.Trim().Where(c => c != '.' && c != '-' && !char.IsWhiteSpace(c)).ToArray())
            .ToUpperInvariant();
    }

    public static bool IsValidStrictDni(string? raw)
    {
        var normalized = NormalizeDni(raw);
        return normalized.Length == 8 && normalized.All(char.IsAsciiDigit);
    }

    private static string NormalizeSportName(string? sportName)
    {
        if (string.IsNullOrWhiteSpace(sportName))
        {
            return string.Empty;
        }

        return sportName
            .Trim()
            .ToLowerInvariant()
            .Replace('á', 'a')
            .Replace('é', 'e')
            .Replace('í', 'i')
            .Replace('ó', 'o')
            .Replace('ú', 'u')
            .Replace('ü', 'u');
    }
}

public class Tournament
{
    public Guid Id { get; set; }
    public Guid ComplexId { get; set; }
    public Guid SportId { get; set; }
    public string SportName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Format { get; set; } = "league";
    public string ScoringMode { get; set; } = "goals_points";
    public string Status { get; set; } = "draft";
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public int MatchDurationMinutes { get; set; } = 60;
    public bool IsHomeAndAway { get; set; }
    public bool HasThirdPlaceMatch { get; set; }
    public int? GroupCount { get; set; }
    public int? QualifiersPerGroup { get; set; }
    public int BestThirdPlacesCount { get; set; }
    public int? PlayoffQualifiersCount { get; set; }
    public bool PlayoffHomeAndAway { get; set; }
    public string PlayoffAdvantageMode { get; set; } = "penalties";
    public int MinPlayersPerTeam { get; set; } = 1;
    public int MaxPlayersPerTeam { get; set; } = 15;
    public int PointsWin { get; set; } = 3;
    public int PointsDraw { get; set; } = 1;
    public int PointsLoss { get; set; }
    public int? SetsToWin { get; set; }
    public int YellowCardsForSuspension { get; set; } = 3;
    public bool ResetYellowCardsOnPlayoffs { get; set; }
    public decimal RegistrationFeePerTeam { get; set; }
    public decimal MatchFeePerTeam { get; set; }
    public string FixtureMode { get; set; } = "random";
    public Guid? ChampionTeamId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
}

public class TournamentStage
{
    public Guid Id { get; set; }
    public Guid TournamentId { get; set; }
    public string StageType { get; set; } = "league";
    public string Name { get; set; } = string.Empty;
    public int StageOrder { get; set; }
    public string Status { get; set; } = "pending";
    public bool IsHomeAndAway { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
}

public class TournamentGroup
{
    public Guid Id { get; set; }
    public Guid TournamentId { get; set; }
    public Guid StageId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int GroupOrder { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
}

public class MasterTeam
{
    public Guid Id { get; set; }
    public Guid ComplexId { get; set; }
    public Guid SportId { get; set; }
    public string SportName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string DefaultCaptainName { get; set; } = string.Empty;
    public string DefaultCaptainPhone { get; set; } = string.Empty;
    public string? DefaultCaptainEmail { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
}

public class MasterPlayer
{
    public Guid Id { get; set; }
    public Guid ComplexId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string DocumentNumber { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
}

public class TeamPlayerMembership
{
    public Guid Id { get; set; }
    public Guid TeamId { get; set; }
    public Guid PlayerId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string DocumentNumber { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public int? DefaultJerseyNumber { get; set; }
    public bool IsCaptain { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset JoinedAt { get; set; }
    public DateTimeOffset? LeftAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
}

public class TournamentTeam
{
    public Guid Id { get; set; }
    public Guid TournamentId { get; set; }
    public Guid MasterTeamId { get; set; }
    public Guid? GroupId { get; set; }
    public string? GroupName { get; set; }
    public string Name { get; set; } = string.Empty;
    public string CaptainName { get; set; } = string.Empty;
    public string CaptainPhone { get; set; } = string.Empty;
    public string? CaptainEmail { get; set; }
    public int? SeedNumber { get; set; }
    public decimal? RegistrationFeeOverride { get; set; }
    public string Status { get; set; } = "active";
    public Guid? ReplacedByTeamId { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
}

public class TournamentPlayer
{
    public Guid Id { get; set; }
    public Guid TournamentId { get; set; }
    public Guid TeamId { get; set; }
    public Guid PlayerId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string DocumentNumber { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public int? JerseyNumber { get; set; }
    public bool IsCaptain { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
}

public class TournamentMatch
{
    public Guid Id { get; set; }
    public Guid TournamentId { get; set; }
    public Guid StageId { get; set; }
    public Guid? GroupId { get; set; }
    public string? GroupName { get; set; }
    public Guid? BookingId { get; set; }
    public Guid? CourtId { get; set; }
    public string? CourtName { get; set; }
    public DateTimeOffset? StartTimeUtc { get; set; }
    public DateTimeOffset? EndTimeUtc { get; set; }
    public int RoundNumber { get; set; }
    public string? RoundLabel { get; set; }
    public int MatchOrder { get; set; } = 1;
    public int LegNumber { get; set; } = 1;
    public string? TieKey { get; set; }
    public Guid? HomeTeamId { get; set; }
    public string? HomeTeamName { get; set; }
    public Guid? AwayTeamId { get; set; }
    public string? AwayTeamName { get; set; }
    public string? HomePlaceholder { get; set; }
    public string? AwayPlaceholder { get; set; }
    public int? HomeSeed { get; set; }
    public int? AwaySeed { get; set; }
    public Guid? NextMatchId { get; set; }
    public string? NextMatchSlot { get; set; }
    public Guid? LoserNextMatchId { get; set; }
    public string? LoserNextMatchSlot { get; set; }
    public bool IsBye { get; set; }
    public string Status { get; set; } = "unscheduled";
    public int? DurationMinutes { get; set; }
    public decimal? MatchFeePerTeamOverride { get; set; }
    public int? HomeScore { get; set; }
    public int? AwayScore { get; set; }
    public int? HomePenaltyScore { get; set; }
    public int? AwayPenaltyScore { get; set; }
    public Guid? WinnerTeamId { get; set; }
    public string? WalkoverWinnerSide { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
}

public class TournamentMatchSet
{
    public Guid Id { get; set; }
    public Guid MatchId { get; set; }
    public int SetNumber { get; set; }
    public int HomeGames { get; set; }
    public int AwayGames { get; set; }
    public int? HomeTiebreakPoints { get; set; }
    public int? AwayTiebreakPoints { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class TournamentMatchEvent
{
    public Guid Id { get; set; }
    public Guid TournamentId { get; set; }
    public Guid MatchId { get; set; }
    public Guid TeamId { get; set; }
    public string TeamName { get; set; } = string.Empty;
    public Guid PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public string EventType { get; set; } = "goal";
    public int Quantity { get; set; } = 1;
    public int? Minute { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
}

public class TournamentSuspension
{
    public Guid Id { get; set; }
    public Guid TournamentId { get; set; }
    public Guid? StageId { get; set; }
    public Guid TeamId { get; set; }
    public string TeamName { get; set; } = string.Empty;
    public Guid PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public Guid? SourceMatchId { get; set; }
    public string Reason { get; set; } = "red_card";
    public int MatchesTotal { get; set; } = 1;
    public int MatchesServed { get; set; }
    public string Status { get; set; } = "active";
    public bool IsManualOverride { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
}

public class TournamentPayment
{
    public Guid Id { get; set; }
    public Guid TournamentId { get; set; }
    public Guid TeamId { get; set; }
    public string TeamName { get; set; } = string.Empty;
    public Guid? MatchId { get; set; }
    public string ChargeConcept { get; set; } = "registration";
    public string PaymentType { get; set; } = "payment";
    public string PaymentMethod { get; set; } = "cash";
    public decimal Amount { get; set; }
    public string? ReceiptUrl { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
}

public sealed record SportInfoRow(Guid Id, string Name, int MaxPlayers);

public sealed record CourtOperatingWindowRow
{
    public Guid CourtId { get; init; }
    public Guid SportId { get; init; }
    public int DayOfWeek { get; init; }
    public TimeOnly StartTime { get; init; }
    public TimeOnly EndTime { get; init; }
    public int DurationMinutes { get; init; }

    public CourtOperatingWindowRow() { }

    public CourtOperatingWindowRow(
        Guid CourtId,
        Guid SportId,
        int DayOfWeek,
        TimeOnly StartTime,
        TimeOnly EndTime,
        int DurationMinutes)
    {
        this.CourtId = CourtId;
        this.SportId = SportId;
        this.DayOfWeek = DayOfWeek;
        this.StartTime = StartTime;
        this.EndTime = EndTime;
        this.DurationMinutes = DurationMinutes;
    }
}

public sealed record ActiveRecurringRuleRow
{
    public Guid Id { get; init; }
    public Guid CourtId { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public int DayOfWeek { get; init; }
    public TimeOnly StartTime { get; init; }
    public TimeOnly EndTime { get; init; }

    public ActiveRecurringRuleRow() { }

    public ActiveRecurringRuleRow(
        Guid Id,
        Guid CourtId,
        string CustomerName,
        int DayOfWeek,
        TimeOnly StartTime,
        TimeOnly EndTime)
    {
        this.Id = Id;
        this.CourtId = CourtId;
        this.CustomerName = CustomerName;
        this.DayOfWeek = DayOfWeek;
        this.StartTime = StartTime;
        this.EndTime = EndTime;
    }
}

public sealed record OccupiedBookingSlotRow
{
    public Guid Id { get; init; }
    public Guid CourtId { get; init; }
    public DateTimeOffset StartTimeUtc { get; init; }
    public DateTimeOffset EndTimeUtc { get; init; }
    public Guid? TournamentMatchId { get; init; }

    public OccupiedBookingSlotRow() { }

    public OccupiedBookingSlotRow(
        Guid Id,
        Guid CourtId,
        DateTimeOffset StartTimeUtc,
        DateTimeOffset EndTimeUtc,
        Guid? TournamentMatchId)
    {
        this.Id = Id;
        this.CourtId = CourtId;
        this.StartTimeUtc = StartTimeUtc;
        this.EndTimeUtc = EndTimeUtc;
        this.TournamentMatchId = TournamentMatchId;
    }
}

public sealed record CompatibleCourtRow(
    Guid CourtId,
    string CourtName,
    string SurfaceType,
    bool IsCovered,
    int DefaultDurationMinutes,
    decimal BasePrice
);

public enum MatchScheduleWriteStatus
{
    Success,
    CourtNotFound,
    SportNotAvailableOnCourt,
    OutsideOperatingHours,
    RecurringRuleConflict,
    OverlapConflict
}

public sealed record MatchScheduleWriteResult(
    MatchScheduleWriteStatus Status,
    string? ErrorMessage = null,
    Guid? BookingId = null
);
