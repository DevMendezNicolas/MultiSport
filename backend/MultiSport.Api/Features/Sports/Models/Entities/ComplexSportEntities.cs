namespace MultiSport.Api.Features.Sports.Models.Entities;

public sealed class ComplexSport
{
    public Guid Id { get; init; }
    public Guid ComplexId { get; init; }
    public Guid SportId { get; init; }
    public bool IsEnabled { get; init; } = true;
    public DateTimeOffset CreatedAt { get; init; }
    public Guid? CreatedBy { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
    public Guid? UpdatedBy { get; init; }
    public DateTimeOffset? DeletedAt { get; init; }
    public Guid? DeletedBy { get; init; }
}

public sealed class SportCatalogRow
{
    public Guid Id { get; init; }
    public Guid? ComplexId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? IconUrl { get; init; }
    public int MaxPlayers { get; init; }
    public bool IsCustom { get; init; }
    public bool IsEnabled { get; init; }
    public int ActiveCourtsCount { get; init; }
    public int ActiveTournamentsCount { get; init; }
    public int FutureBookingsCount { get; init; }
    public int ActiveRecurringRulesCount { get; init; }
}

public sealed class SportActiveUsageCounts
{
    public int ActiveCourtsCount { get; init; }
    public int ActiveTournamentsCount { get; init; }
    public int FutureBookingsCount { get; init; }
    public int ActiveRecurringRulesCount { get; init; }

    public bool HasActiveUsage =>
        ActiveCourtsCount > 0 ||
        ActiveTournamentsCount > 0 ||
        FutureBookingsCount > 0 ||
        ActiveRecurringRulesCount > 0;
}

public sealed class SportConflictRow
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public bool IsCustom { get; init; }
    public bool IsEnabled { get; init; }
}
