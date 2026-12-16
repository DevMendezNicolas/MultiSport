namespace MultiSport.Api.Features.Courts.Models.Dtos;

public static class CourtUpdateConflictCodes
{
    public const string DuplicateCourtName = "duplicate_court_name";
    public const string RuleOverlap = "rule_overlap";
    public const string RemovedSportHasCommitments = "removed_sport_has_commitments";
    public const string ScheduleReductionConflicts = "schedule_reduction_conflicts";
    public const string MixedCourtEditConflicts = "mixed_court_edit_conflicts";
}

public sealed record CourtUpdateConflictItem(
    string ConflictType,
    string SourceType,
    Guid? BookingId,
    Guid? RuleId,
    Guid SportId,
    string SportName,
    int DayOfWeek,
    string DayName,
    string? LocalDate,
    string StartTime,
    string EndTime,
    string ReferenceLabel,
    Guid? TournamentId = null,
    string? TournamentName = null
);
