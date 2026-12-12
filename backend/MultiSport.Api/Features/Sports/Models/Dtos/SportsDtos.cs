namespace MultiSport.Api.Features.Sports.Models.Dtos;

public sealed record ComplexSportItemResponse(
    Guid Id,
    string Name,
    string? IconUrl,
    int MaxPlayers,
    bool IsCustom,
    bool IsEnabled,
    int ActiveCourtsCount,
    int ActiveTournamentsCount,
    int FutureBookingsCount,
    int ActiveRecurringRulesCount
);

public sealed record ComplexSportsCatalogResponse(
    IReadOnlyList<ComplexSportItemResponse> EnabledSports,
    IReadOnlyList<ComplexSportItemResponse> DisabledBaseSports
);

public sealed record CreateCustomSportRequest(
    string Name,
    int MaxPlayers,
    string? IconUrl = null
);

public sealed record UpdateCustomSportRequest(
    string Name,
    int MaxPlayers,
    string? IconUrl = null
);
