namespace MultiSport.Api.Features.Courts.Models.Entities;

public sealed class CourtFutureBooking
{
    public Guid Id { get; init; }
    public Guid CourtId { get; init; }
    public Guid SportId { get; init; }
    public string SportName { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public DateTimeOffset StartTimeUtc { get; init; }
    public DateTimeOffset EndTimeUtc { get; init; }
    public string Status { get; init; } = string.Empty;
    public bool IsRecurring { get; init; }
    public Guid? RecurringGroupId { get; init; }
    public Guid? TournamentMatchId { get; init; }
    public Guid? TournamentId { get; init; }
    public string? TournamentName { get; init; }
}

public sealed class CourtLegacyRecurringRule
{
    public Guid Id { get; init; }
    public Guid CourtId { get; init; }
    public Guid SportId { get; init; }
    public string SportName { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public int DayOfWeek { get; init; }
    public TimeOnly StartTime { get; init; }
    public TimeOnly EndTime { get; init; }
}
