using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Courts.Models.Dtos;
using MultiSport.Api.Features.Courts.Models.Entities;
using MultiSport.Api.Features.Courts.Repositories;

namespace MultiSport.Api.Features.Courts.Services;

public sealed class CourtService : ICourtService
{
    private readonly ICourtRepository _courtRepository;
    private readonly ILogger<CourtService> _logger;

    public CourtService(
        ICourtRepository courtRepository,
        ILogger<CourtService> logger)
    {
        _courtRepository = courtRepository ?? throw new ArgumentNullException(nameof(courtRepository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<Results<Created<CourtResponse>, ValidationProblem, Conflict<ProblemDetails>, UnauthorizedHttpResult>> CreateCourtAsync(
        Guid complexId,
        Guid userId,
        CreateCourtRequest request,
        CancellationToken ct)
    {
        if (complexId == Guid.Empty)
        {
            _logger.LogWarning("Intento no autorizado de creacion de cancha sin identificador de complejo.");
            return TypedResults.Unauthorized();
        }

        var normalizedName = request.Name.Trim();

        if (await _courtRepository.CourtNameExistsInComplexAsync(complexId, normalizedName, ct))
        {
            _logger.LogWarning("Conflicto al crear cancha: nombre '{CourtName}' ya registrado en el complejo {ComplexId}", normalizedName, complexId);
            return TypedResults.Conflict(new ProblemDetails
            {
                Title = "Nombre de cancha duplicado",
                Detail = $"Ya existe una cancha activa con el nombre '{normalizedName}' en tu complejo.",
                Status = StatusCodes.Status409Conflict
            });
        }

        var existingSportIds = await _courtRepository.GetExistingActiveSportIdsAsync(complexId, request.SportIds, ct);
        if (existingSportIds.Count != request.SportIds.Distinct().Count())
        {
            _logger.LogWarning("Validacion fallida: se intentaron vincular deportes inexistentes o inactivos.");
            var errorDict = new Dictionary<string, string[]>
            {
                ["sportIds"] = ["Uno o más deportes seleccionados no se encuentran disponibles o activos."]
            };
            return TypedResults.ValidationProblem(errorDict);
        }

        var courtId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var court = new Court
        {
            Id = courtId,
            ComplexId = complexId,
            Name = normalizedName,
            SurfaceType = request.SurfaceType.Trim(),
            ImageKey = CourtImageCatalog.NormalizeOrDefault(request.ImageKey),
            IsCovered = request.IsCovered,
            HasLighting = request.HasLighting,
            IsActive = true,
            CreatedAt = now,
            CreatedBy = userId,
            UpdatedAt = now,
            UpdatedBy = userId
        };

        var isCustomSportModality = request.CustomSportPrices is { Count: > 0 };
        var customConfigsMap = isCustomSportModality
            ? request.CustomSportPrices!.ToDictionary(c => c.SportId)
            : new Dictionary<Guid, CourtSportConfigDto>();

        var courtSports = request.SportIds.Select(sportId =>
        {
            customConfigsMap.TryGetValue(sportId, out var custom);
            var basePrice = isCustomSportModality
                ? (custom?.BasePrice ?? request.BasePrice)
                : request.BasePrice;
            var durationMinutes = isCustomSportModality
                ? (custom?.DurationMinutes ?? request.DurationMinutes)
                : request.DurationMinutes;

            return new CourtSport
            {
                Id = Guid.NewGuid(),
                CourtId = courtId,
                SportId = sportId,
                DurationMinutes = durationMinutes,
                BasePrice = basePrice,
                CreatedAt = now,
                UpdatedAt = now
            };
        }).ToList();

        var pricingRules = GeneratePricingRules(courtSports, request.PricingTiers, isCustomSportModality, now);

        if (HasOverlappingRules(pricingRules, out var conflictDetail))
        {
            _logger.LogWarning("Validacion fallida: superposicion de reglas de horarios. {Detail}", conflictDetail);
            return TypedResults.Conflict(new ProblemDetails
            {
                Title = "Superposición horaria de reglas",
                Detail = conflictDetail,
                Status = StatusCodes.Status409Conflict
            });
        }

        await _courtRepository.CreateCourtWithSportsAndPricingRulesAsync(court, courtSports, pricingRules, ct);

        _logger.LogInformation("Cancha '{CourtName}' ({CourtId}) creada exitosamente para el complejo {ComplexId} con {SportsCount} deportes y {RulesCount} reglas de precio.",
            court.Name, court.Id, complexId, courtSports.Count, pricingRules.Count);

        var allActiveSports = await _courtRepository.GetActiveSportsAsync(complexId, ct);
        var sportsMap = allActiveSports.ToDictionary(s => s.Id);

        var sportsResponseList = BuildCourtSportsResponse(courtSports, pricingRules, sportsMap);
        var firstSport = courtSports.FirstOrDefault();

        var courtResponse = new CourtResponse(
            Id: court.Id,
            ComplexId: court.ComplexId,
            Name: court.Name,
            SurfaceType: court.SurfaceType,
            IsCovered: court.IsCovered,
            HasLighting: court.HasLighting,
            BasePrice: firstSport?.BasePrice ?? request.BasePrice,
            DurationMinutes: firstSport?.DurationMinutes ?? request.DurationMinutes,
            IsActive: court.IsActive,
            Sports: sportsResponseList,
            CreatedAt: court.CreatedAt,
            ImageKey: court.ImageKey
        );

        return TypedResults.Created($"/api/v1/courts/{court.Id}", courtResponse);
    }

    public async Task<Results<Ok<CourtResponse>, NotFound, UnauthorizedHttpResult>> GetCourtByIdAsync(
        Guid courtId,
        Guid complexId,
        CancellationToken ct)
    {
        if (complexId == Guid.Empty)
        {
            return TypedResults.Unauthorized();
        }

        var court = await _courtRepository.GetCourtByIdAsync(courtId, complexId, ct);
        if (court is null)
        {
            return TypedResults.NotFound();
        }

        var courtSports = await _courtRepository.GetCourtSportsByCourtIdAsync(court.Id, ct);
        var allSports = await _courtRepository.GetSportsByIdsAsync(courtSports.Select(cs => cs.SportId), ct);
        var sportsMap = allSports.ToDictionary(s => s.Id);
        var courtSportIds = courtSports.Select(cs => cs.Id).ToList();
        var pricingRules = await _courtRepository.GetPricingRulesByCourtSportIdsAsync(courtSportIds, ct);

        var firstSport = courtSports.FirstOrDefault();
        var sportsResponseList = BuildCourtSportsResponse(courtSports, pricingRules, sportsMap);

        var response = new CourtResponse(
            Id: court.Id,
            ComplexId: court.ComplexId,
            Name: court.Name,
            SurfaceType: court.SurfaceType,
            IsCovered: court.IsCovered,
            HasLighting: court.HasLighting,
            BasePrice: firstSport?.BasePrice ?? 0,
            DurationMinutes: firstSport?.DurationMinutes ?? 60,
            IsActive: court.IsActive,
            Sports: sportsResponseList,
            CreatedAt: court.CreatedAt,
            ImageKey: court.ImageKey
        );

        return TypedResults.Ok(response);
    }

    public async Task<Results<Ok<CourtResponse>, NotFound, ValidationProblem, Conflict<ProblemDetails>, UnauthorizedHttpResult>> UpdateCourtAsync(
        Guid courtId,
        Guid complexId,
        Guid userId,
        UpdateCourtRequest request,
        CancellationToken ct)
    {
        if (complexId == Guid.Empty)
        {
            return TypedResults.Unauthorized();
        }

        var existingCourt = await _courtRepository.GetCourtByIdAsync(courtId, complexId, ct);
        if (existingCourt is null)
        {
            return TypedResults.NotFound();
        }

        var normalizedName = request.Name.Trim();

        if (await _courtRepository.CourtNameExistsInComplexExcludingCourtAsync(complexId, normalizedName, courtId, ct))
        {
            _logger.LogWarning("Conflicto al actualizar cancha: nombre '{CourtName}' ya en uso en el complejo {ComplexId}", normalizedName, complexId);
            var dupProblem = new ProblemDetails
            {
                Title = "Nombre de cancha duplicado",
                Detail = $"Ya existe otra cancha activa con el nombre '{normalizedName}' en tu complejo.",
                Status = StatusCodes.Status409Conflict
            };
            dupProblem.Extensions["conflictCode"] = CourtUpdateConflictCodes.DuplicateCourtName;
            return TypedResults.Conflict(dupProblem);
        }

        var existingSportIds = await _courtRepository.GetExistingActiveSportIdsAsync(complexId, request.SportIds, ct);
        if (existingSportIds.Count != request.SportIds.Distinct().Count())
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["sportIds"] = ["Uno o más deportes seleccionados no se encuentran disponibles o activos."]
            });
        }

        var currentCourtSports = await _courtRepository.GetCourtSportsByCourtIdAsync(courtId, ct);
        var sportIdsToLoad = currentCourtSports.Select(cs => cs.SportId).Concat(request.SportIds).Distinct();
        var allActiveSports = await _courtRepository.GetSportsByIdsAsync(sportIdsToLoad, ct);
        var sportsMap = allActiveSports.ToDictionary(s => s.Id);

        var now = DateTimeOffset.UtcNow;

        var updatedCourt = new Court
        {
            Id = courtId,
            ComplexId = complexId,
            Name = normalizedName,
            SurfaceType = request.SurfaceType.Trim(),
            ImageKey = string.IsNullOrWhiteSpace(request.ImageKey)
                ? existingCourt.ImageKey
                : CourtImageCatalog.NormalizeOrDefault(request.ImageKey),
            IsCovered = request.IsCovered,
            HasLighting = request.HasLighting,
            IsActive = existingCourt.IsActive,
            CreatedAt = existingCourt.CreatedAt,
            CreatedBy = existingCourt.CreatedBy,
            UpdatedAt = now,
            UpdatedBy = userId
        };

        var isCustomSportModality = request.CustomSportPrices is { Count: > 0 };
        var customConfigsMap = isCustomSportModality
            ? request.CustomSportPrices!.ToDictionary(c => c.SportId)
            : new Dictionary<Guid, CourtSportConfigDto>();

        var updatedCourtSports = request.SportIds.Select(sportId =>
        {
            var existingCs = currentCourtSports.FirstOrDefault(cs => cs.SportId == sportId);
            customConfigsMap.TryGetValue(sportId, out var custom);
            var basePrice = isCustomSportModality
                ? (custom?.BasePrice ?? request.BasePrice)
                : request.BasePrice;
            var durationMinutes = isCustomSportModality
                ? (custom?.DurationMinutes ?? request.DurationMinutes)
                : request.DurationMinutes;

            return new CourtSport
            {
                Id = existingCs?.Id ?? Guid.NewGuid(),
                CourtId = courtId,
                SportId = sportId,
                DurationMinutes = durationMinutes,
                BasePrice = basePrice,
                CreatedAt = existingCs?.CreatedAt ?? now,
                UpdatedAt = now
            };
        }).ToList();

        var newPricingRules = GeneratePricingRules(updatedCourtSports, request.PricingTiers, isCustomSportModality, now);

        if (HasOverlappingRules(newPricingRules, out var conflictDetail))
        {
            var overlapProblem = new ProblemDetails
            {
                Title = "Superposición horaria de reglas",
                Detail = conflictDetail,
                Status = StatusCodes.Status409Conflict
            };
            overlapProblem.Extensions["conflictCode"] = CourtUpdateConflictCodes.RuleOverlap;
            return TypedResults.Conflict(overlapProblem);
        }

        var atomicResult = await _courtRepository.UpdateCourtAtomicallyAsync(
            updatedCourt,
            updatedCourtSports,
            newPricingRules,
            (existingSportsUnderLock, _, protectedBookings, legacyRules) =>
                CollectUpdateConflicts(
                    existingSportsUnderLock,
                    updatedCourtSports,
                    newPricingRules,
                    protectedBookings,
                    legacyRules),
            ct);

        if (atomicResult.NotFound)
        {
            return TypedResults.NotFound();
        }

        if (!atomicResult.Succeeded)
        {
            var conflicts = atomicResult.Conflicts;
            var hasRemovedSportConflicts = conflicts.Any(c => c.ConflictType == "removed_sport");
            var hasScheduleConflicts = conflicts.Any(c => c.ConflictType == "schedule_reduction");

            var conflictCode = hasRemovedSportConflicts && hasScheduleConflicts
                ? CourtUpdateConflictCodes.MixedCourtEditConflicts
                : hasRemovedSportConflicts
                    ? CourtUpdateConflictCodes.RemovedSportHasCommitments
                    : CourtUpdateConflictCodes.ScheduleReductionConflicts;

            var title = conflictCode switch
            {
                CourtUpdateConflictCodes.RemovedSportHasCommitments => "Disciplinas con compromisos activos",
                CourtUpdateConflictCodes.ScheduleReductionConflicts => "Compromisos fuera del nuevo horario",
                _ => "Cambios bloqueados por compromisos activos"
            };

            var detail = BuildConflictSummaryMessage(conflicts, hasRemovedSportConflicts, hasScheduleConflicts);

            _logger.LogWarning(
                "Actualización de cancha {CourtId} bloqueada por {ConflictCount} conflicto(s) ({ConflictCode})",
                courtId,
                conflicts.Count,
                conflictCode);

            var conflictProblem = new ProblemDetails
            {
                Title = title,
                Detail = detail,
                Status = StatusCodes.Status409Conflict
            };
            conflictProblem.Extensions["conflictCode"] = conflictCode;
            conflictProblem.Extensions["conflicts"] = conflicts;
            return TypedResults.Conflict(conflictProblem);
        }

        _logger.LogInformation("Cancha '{CourtName}' ({CourtId}) modificada exitosamente en el complejo {ComplexId}.",
            updatedCourt.Name, courtId, complexId);

        var sportsResponseList = BuildCourtSportsResponse(updatedCourtSports, newPricingRules, sportsMap);
        var firstSport = updatedCourtSports.FirstOrDefault();

        var courtResponse = new CourtResponse(
            Id: updatedCourt.Id,
            ComplexId: updatedCourt.ComplexId,
            Name: updatedCourt.Name,
            SurfaceType: updatedCourt.SurfaceType,
            IsCovered: updatedCourt.IsCovered,
            HasLighting: updatedCourt.HasLighting,
            BasePrice: firstSport?.BasePrice ?? request.BasePrice,
            DurationMinutes: firstSport?.DurationMinutes ?? request.DurationMinutes,
            IsActive: updatedCourt.IsActive,
            Sports: sportsResponseList,
            CreatedAt: updatedCourt.CreatedAt,
            ImageKey: updatedCourt.ImageKey
        );

        return TypedResults.Ok(courtResponse);
    }

    public async Task<Results<NoContent, NotFound, Conflict<ProblemDetails>, UnauthorizedHttpResult>> DeleteCourtAsync(
        Guid courtId,
        Guid complexId,
        Guid userId,
        CancellationToken ct)
    {
        if (complexId == Guid.Empty)
        {
            return TypedResults.Unauthorized();
        }

        var existingCourt = await _courtRepository.GetCourtByIdAsync(courtId, complexId, ct);
        if (existingCourt is null)
        {
            return TypedResults.NotFound();
        }

        var futureBookingsCount = await _courtRepository.GetActiveFutureBookingsCountAsync(courtId, ct);
        if (futureBookingsCount > 0)
        {
            _logger.LogWarning("Intento de eliminar cancha {CourtId} con {Count} reservas futuras activas", courtId, futureBookingsCount);
            return TypedResults.Conflict(new ProblemDetails
            {
                Title = "Cancha con turnos futuros activos",
                Detail = $"No es posible dar de baja la cancha '{existingCourt.Name}' porque posee {futureBookingsCount} turno(s) futuro(s) agendado(s). Debe cancelar o reubicar las reservas antes de proceder a la baja.",
                Status = StatusCodes.Status409Conflict
            });
        }

        var now = DateTimeOffset.UtcNow;
        await _courtRepository.SoftDeleteCourtAsync(courtId, complexId, userId, now, ct);

        _logger.LogInformation("Cancha '{CourtName}' ({CourtId}) eliminada lógicamente (soft delete) en el complejo {ComplexId}.",
            existingCourt.Name, courtId, complexId);

        return TypedResults.NoContent();
    }

    public async Task<IReadOnlyList<SportResponse>> GetAvailableSportsAsync(Guid complexId, CancellationToken ct)
    {
        var sports = await _courtRepository.GetActiveSportsAsync(complexId, ct);
        return sports.Select(s => new SportResponse(
            Id: s.Id,
            Name: s.Name,
            IconUrl: s.IconUrl,
            MaxPlayers: s.MaxPlayers
        )).ToList();
    }

    public async Task<IReadOnlyList<CourtResponse>> GetCourtsAsync(Guid complexId, CancellationToken ct)
    {
        var courts = await _courtRepository.GetCourtsByComplexIdAsync(complexId, ct);
        if (courts.Count == 0)
        {
            return Array.Empty<CourtResponse>();
        }

        var courtSportsByCourtId = new Dictionary<Guid, IReadOnlyList<CourtSport>>();
        var allReferencedSportIds = new HashSet<Guid>();
        foreach (var court in courts)
        {
            var csList = await _courtRepository.GetCourtSportsByCourtIdAsync(court.Id, ct);
            courtSportsByCourtId[court.Id] = csList;
            foreach (var cs in csList)
            {
                allReferencedSportIds.Add(cs.SportId);
            }
        }

        var allSports = await _courtRepository.GetSportsByIdsAsync(allReferencedSportIds, ct);
        var sportsMap = allSports.ToDictionary(s => s.Id);

        var responses = new List<CourtResponse>();

        foreach (var court in courts)
        {
            var courtSports = courtSportsByCourtId[court.Id];
            var courtSportIds = courtSports.Select(cs => cs.Id).ToList();
            var pricingRules = await _courtRepository.GetPricingRulesByCourtSportIdsAsync(courtSportIds, ct);

            var firstSport = courtSports.FirstOrDefault();
            var sportsResponseList = BuildCourtSportsResponse(courtSports, pricingRules, sportsMap);

            responses.Add(new CourtResponse(
                Id: court.Id,
                ComplexId: court.ComplexId,
                Name: court.Name,
                SurfaceType: court.SurfaceType,
                IsCovered: court.IsCovered,
                HasLighting: court.HasLighting,
                BasePrice: firstSport?.BasePrice ?? 0,
                DurationMinutes: firstSport?.DurationMinutes ?? 60,
                IsActive: court.IsActive,
                Sports: sportsResponseList,
                CreatedAt: court.CreatedAt,
                ImageKey: court.ImageKey
            ));
        }

        return responses;
    }

    private static List<CourtSportResponse> BuildCourtSportsResponse(
        IReadOnlyList<CourtSport> courtSports,
        IReadOnlyList<CourtPricingRule> pricingRules,
        IReadOnlyDictionary<Guid, Sport> sportsMap)
    {
        return courtSports.Select(cs =>
        {
            var sportMeta = sportsMap.TryGetValue(cs.SportId, out var s) ? s : null;
            var sportRules = pricingRules
                .Where(r => r.CourtSportId == cs.Id)
                .OrderBy(r => r.DayOfWeek)
                .ThenBy(r => r.StartTime)
                .Select(r => new CourtPricingRuleResponse(
                    Id: r.Id,
                    CourtSportId: r.CourtSportId,
                    DayOfWeek: r.DayOfWeek,
                    StartTime: r.StartTime,
                    EndTime: r.EndTime,
                    Price: r.Price,
                    DurationMinutes: r.DurationMinutes
                )).ToList();

            return new CourtSportResponse(
                CourtSportId: cs.Id,
                SportId: cs.SportId,
                SportName: sportMeta?.Name ?? "Deporte",
                IconUrl: sportMeta?.IconUrl,
                BasePrice: cs.BasePrice,
                DurationMinutes: cs.DurationMinutes,
                PricingRules: sportRules
            );
        }).ToList();
    }

    private static List<CourtPricingRule> GeneratePricingRules(
        IEnumerable<CourtSport> courtSports,
        IReadOnlyList<CourtPricingTierDto> pricingTiers,
        bool isCustomSportModality,
        DateTimeOffset now)
    {
        var rules = new List<CourtPricingRule>();
        var courtSportsList = courtSports.ToList();

        var generalTiers = pricingTiers.Where(t => !t.SportId.HasValue).ToList();
        var specificTiers = pricingTiers.Where(t => t.SportId.HasValue).ToList();

        foreach (var courtSport in courtSportsList)
        {
            var effectiveTiers = isCustomSportModality
                ? specificTiers.Where(t => t.SportId == courtSport.SportId).ToList()
                : generalTiers;

            foreach (var tier in effectiveTiers)
            {
                // Respetar siempre el precio explícito configurado en la franja horaria (general o por deporte)
                var effectivePrice = tier.Price > 0 ? tier.Price : courtSport.BasePrice;
                var effectiveDuration = tier.DurationMinutes ?? courtSport.DurationMinutes;

                var start = tier.StartTime;
                var end = tier.EndTime;
                var startMins = start.Hour * 60 + start.Minute;
                var endMins = end == TimeOnly.MinValue ? 1440 : (end.Hour * 60 + end.Minute);

                if (endMins > startMins)
                {
                    rules.Add(new CourtPricingRule
                    {
                        Id = Guid.NewGuid(),
                        CourtSportId = courtSport.Id,
                        DayOfWeek = tier.DayOfWeek,
                        StartTime = start,
                        EndTime = end,
                        Price = effectivePrice,
                        DurationMinutes = effectiveDuration,
                        CreatedAt = now,
                        UpdatedAt = now
                    });
                }
                else
                {
                    // Cruza medianoche: dividir en dos reglas contiguas
                    rules.Add(new CourtPricingRule
                    {
                        Id = Guid.NewGuid(),
                        CourtSportId = courtSport.Id,
                        DayOfWeek = tier.DayOfWeek,
                        StartTime = start,
                        EndTime = new TimeOnly(0, 0),
                        Price = effectivePrice,
                        DurationMinutes = effectiveDuration,
                        CreatedAt = now,
                        UpdatedAt = now
                    });

                    var nextDayOfWeek = (tier.DayOfWeek + 1) % 7;
                    rules.Add(new CourtPricingRule
                    {
                        Id = Guid.NewGuid(),
                        CourtSportId = courtSport.Id,
                        DayOfWeek = nextDayOfWeek,
                        StartTime = new TimeOnly(0, 0),
                        EndTime = end,
                        Price = effectivePrice,
                        DurationMinutes = effectiveDuration,
                        CreatedAt = now,
                        UpdatedAt = now
                    });
                }
            }
        }

        return rules;
    }

    private static bool HasOverlappingRules(IEnumerable<CourtPricingRule> rules, out string conflictDescription)
    {
        conflictDescription = string.Empty;
        var grouped = rules.GroupBy(r => (r.CourtSportId, r.DayOfWeek));

        foreach (var group in grouped)
        {
            var list = group.OrderBy(r => r.StartTime).ToList();
            for (var i = 0; i < list.Count; i++)
            {
                var r1 = list[i];
                var r1Start = r1.StartTime.Hour * 60 + r1.StartTime.Minute;
                var r1End = r1.EndTime == TimeOnly.MinValue ? 1440 : (r1.EndTime.Hour * 60 + r1.EndTime.Minute);

                for (var j = i + 1; j < list.Count; j++)
                {
                    var r2 = list[j];
                    var r2Start = r2.StartTime.Hour * 60 + r2.StartTime.Minute;
                    var r2End = r2.EndTime == TimeOnly.MinValue ? 1440 : (r2.EndTime.Hour * 60 + r2.EndTime.Minute);

                    if (Math.Max(r1Start, r2Start) < Math.Min(r1End, r2End))
                    {
                        var dayName = ComplexTimeHelper.GetDayOfWeekName(group.Key.DayOfWeek);
                        conflictDescription = $"Existe una superposición horaria en las reglas configuradas para el día {dayName}.";
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static IReadOnlyList<CourtUpdateConflictItem> CollectUpdateConflicts(
        IReadOnlyList<CourtSport> existingCourtSports,
        IReadOnlyList<CourtSport> newCourtSports,
        IReadOnlyList<CourtPricingRule> newPricingRules,
        IReadOnlyList<CourtFutureBooking> protectedBookings,
        IReadOnlyList<CourtLegacyRecurringRule> legacyRules)
    {
        var conflicts = new List<CourtUpdateConflictItem>();
        var newCourtSportBySportId = newCourtSports.ToDictionary(cs => cs.SportId, cs => cs.Id);
        var removedSportIds = existingCourtSports
            .Where(cs => !newCourtSportBySportId.ContainsKey(cs.SportId))
            .Select(cs => cs.SportId)
            .ToHashSet();

        foreach (var booking in protectedBookings)
        {
            var sourceType = booking.TournamentMatchId.HasValue
                ? "tournament_match"
                : booking.IsRecurring
                    ? "recurring_booking"
                    : "booking";

            var localStart = ComplexTimeHelper.ToComplexLocal(booking.StartTimeUtc);
            var localEnd = ComplexTimeHelper.ToComplexLocal(booking.EndTimeUtc);
            var dayOfWeek = (int)localStart.DayOfWeek;
            var dayName = ComplexTimeHelper.GetDayOfWeekName(dayOfWeek);
            var localDate = localStart.ToString("yyyy-MM-dd");
            var startTimeStr = localStart.ToString("HH:mm");
            var endTimeStr = localEnd.ToString("HH:mm");
            var referenceLabel = booking.TournamentMatchId.HasValue
                ? (!string.IsNullOrWhiteSpace(booking.TournamentName)
                    ? $"{booking.TournamentName} ({booking.CustomerName})"
                    : booking.CustomerName)
                : booking.CustomerName;

            if (removedSportIds.Contains(booking.SportId) || !newCourtSportBySportId.TryGetValue(booking.SportId, out var courtSportId))
            {
                conflicts.Add(new CourtUpdateConflictItem(
                    ConflictType: "removed_sport",
                    SourceType: sourceType,
                    BookingId: booking.Id,
                    RuleId: null,
                    SportId: booking.SportId,
                    SportName: booking.SportName,
                    DayOfWeek: dayOfWeek,
                    DayName: dayName,
                    LocalDate: localDate,
                    StartTime: startTimeStr,
                    EndTime: endTimeStr,
                    ReferenceLabel: referenceLabel,
                    TournamentId: booking.TournamentId,
                    TournamentName: booking.TournamentName));
                continue;
            }

            if (!IsBookingCoveredByRules(booking.StartTimeUtc, booking.EndTimeUtc, courtSportId, newPricingRules))
            {
                conflicts.Add(new CourtUpdateConflictItem(
                    ConflictType: "schedule_reduction",
                    SourceType: sourceType,
                    BookingId: booking.Id,
                    RuleId: null,
                    SportId: booking.SportId,
                    SportName: booking.SportName,
                    DayOfWeek: dayOfWeek,
                    DayName: dayName,
                    LocalDate: localDate,
                    StartTime: startTimeStr,
                    EndTime: endTimeStr,
                    ReferenceLabel: referenceLabel,
                    TournamentId: booking.TournamentId,
                    TournamentName: booking.TournamentName));
            }
        }

        foreach (var rule in legacyRules)
        {
            var dayName = ComplexTimeHelper.GetDayOfWeekName(rule.DayOfWeek);
            var startTimeStr = rule.StartTime.ToString("HH:mm");
            var endTimeStr = rule.EndTime.ToString("HH:mm");

            if (removedSportIds.Contains(rule.SportId) || !newCourtSportBySportId.TryGetValue(rule.SportId, out var courtSportId))
            {
                conflicts.Add(new CourtUpdateConflictItem(
                    ConflictType: "removed_sport",
                    SourceType: "legacy_recurring_rule",
                    BookingId: null,
                    RuleId: rule.Id,
                    SportId: rule.SportId,
                    SportName: rule.SportName,
                    DayOfWeek: rule.DayOfWeek,
                    DayName: dayName,
                    LocalDate: null,
                    StartTime: startTimeStr,
                    EndTime: endTimeStr,
                    ReferenceLabel: rule.CustomerName));
                continue;
            }

            if (!IsLegacyRuleCoveredByRules(rule, courtSportId, newPricingRules))
            {
                conflicts.Add(new CourtUpdateConflictItem(
                    ConflictType: "schedule_reduction",
                    SourceType: "legacy_recurring_rule",
                    BookingId: null,
                    RuleId: rule.Id,
                    SportId: rule.SportId,
                    SportName: rule.SportName,
                    DayOfWeek: rule.DayOfWeek,
                    DayName: dayName,
                    LocalDate: null,
                    StartTime: startTimeStr,
                    EndTime: endTimeStr,
                    ReferenceLabel: rule.CustomerName));
            }
        }

        return conflicts;
    }

    private static bool IsBookingCoveredByRules(
        DateTimeOffset startTimeUtc,
        DateTimeOffset endTimeUtc,
        Guid courtSportId,
        IReadOnlyList<CourtPricingRule> pricingRules)
    {
        var slices = ComplexTimeHelper.SplitIntoComplexLocalDaySlices(startTimeUtc, endTimeUtc);
        if (slices.Count == 0)
        {
            return false;
        }

        foreach (var slice in slices)
        {
            var availableIntervals = pricingRules
                .Where(r => r.CourtSportId == courtSportId && r.DayOfWeek == slice.DayOfWeek)
                .Select(r => (Start: r.StartTime.ToTimeSpan(), End: ComplexTimeHelper.NormalizeEndTimeSpan(r.EndTime)));

            if (!ComplexTimeHelper.IsSliceCoveredByContinuousIntervals(slice.SliceStart, slice.SliceEnd, availableIntervals))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsLegacyRuleCoveredByRules(
        CourtLegacyRecurringRule rule,
        Guid courtSportId,
        IReadOnlyList<CourtPricingRule> pricingRules)
    {
        var startSpan = rule.StartTime.ToTimeSpan();
        var endSpan = ComplexTimeHelper.NormalizeEndTimeSpan(rule.EndTime);

        if (endSpan > startSpan)
        {
            var availableIntervals = pricingRules
                .Where(r => r.CourtSportId == courtSportId && r.DayOfWeek == rule.DayOfWeek)
                .Select(r => (Start: r.StartTime.ToTimeSpan(), End: ComplexTimeHelper.NormalizeEndTimeSpan(r.EndTime)));

            return ComplexTimeHelper.IsSliceCoveredByContinuousIntervals(startSpan, endSpan, availableIntervals);
        }

        // Regla fija legada que cruza medianoche: validar tramo del día inicial [start, 24:00] y tramo del día siguiente [00:00, end]
        var sameDayIntervals = pricingRules
            .Where(r => r.CourtSportId == courtSportId && r.DayOfWeek == rule.DayOfWeek)
            .Select(r => (Start: r.StartTime.ToTimeSpan(), End: ComplexTimeHelper.NormalizeEndTimeSpan(r.EndTime)));

        var nextDayOfWeek = (rule.DayOfWeek + 1) % 7;
        var nextDayIntervals = pricingRules
            .Where(r => r.CourtSportId == courtSportId && r.DayOfWeek == nextDayOfWeek)
            .Select(r => (Start: r.StartTime.ToTimeSpan(), End: ComplexTimeHelper.NormalizeEndTimeSpan(r.EndTime)));

        return ComplexTimeHelper.IsSliceCoveredByContinuousIntervals(startSpan, ComplexTimeHelper.EndOfDayTimeSpan, sameDayIntervals)
            && ComplexTimeHelper.IsSliceCoveredByContinuousIntervals(TimeSpan.Zero, rule.EndTime.ToTimeSpan(), nextDayIntervals);
    }

    private static string BuildConflictSummaryMessage(
        IReadOnlyList<CourtUpdateConflictItem> conflicts,
        bool hasRemovedSportConflicts,
        bool hasScheduleConflicts)
    {
        var regularCount = conflicts.Count(c => c.SourceType is "booking" or "recurring_booking");
        var tournamentCount = conflicts.Count(c => c.SourceType == "tournament_match");
        var legacyRuleCount = conflicts.Count(c => c.SourceType == "legacy_recurring_rule");

        var parts = new List<string>();
        if (regularCount > 0)
        {
            parts.Add($"{regularCount} turno(s) agendado(s)");
        }
        if (tournamentCount > 0)
        {
            parts.Add($"{tournamentCount} partido(s) de torneo programado(s)");
        }
        if (legacyRuleCount > 0)
        {
            parts.Add($"{legacyRuleCount} regla(s) de turno fijo activa(s)");
        }

        var breakdown = string.Join(", ", parts);

        if (hasRemovedSportConflicts && hasScheduleConflicts)
        {
            return $"No se guardaron cambios porque los deportes retirados y el recorte horario afectan {breakdown}. Reubicá o cancelá esos compromisos antes de aplicar la modificación.";
        }

        if (hasRemovedSportConflicts)
        {
            var sportNames = string.Join(", ", conflicts.Where(c => c.ConflictType == "removed_sport").Select(c => c.SportName).Distinct());
            return $"No es posible quitar {sportNames} porque existen {breakdown} asociados en esta cancha. Reubicá o cancelá dichos compromisos antes de retirar la disciplina.";
        }

        return $"No es posible recortar la disponibilidad porque {breakdown} quedarían fuera del nuevo horario configurado. Reubicá o cancelá los compromisos afectados para continuar.";
    }
}
