using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MultiSport.Api.Features.Sports.Models.Dtos;
using MultiSport.Api.Features.Sports.Models.Entities;
using MultiSport.Api.Features.Sports.Repositories;
using Npgsql;

namespace MultiSport.Api.Features.Sports.Services;

public sealed class SportService : ISportService
{
    private readonly ISportRepository _repository;
    private readonly ILogger<SportService> _logger;

    public SportService(ISportRepository repository, ILogger<SportService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<Ok<ComplexSportsCatalogResponse>> GetCatalogAsync(Guid complexId, CancellationToken ct)
    {
        var rows = await _repository.GetCatalogByComplexAsync(complexId, ct);

        var enabled = rows
            .Where(r => r.IsEnabled)
            .Select(ToResponse)
            .ToList();

        var disabledBase = rows
            .Where(r => !r.IsCustom && !r.IsEnabled)
            .Select(ToResponse)
            .ToList();

        return TypedResults.Ok(new ComplexSportsCatalogResponse(enabled, disabledBase));
    }

    public async Task<Results<Created<ComplexSportItemResponse>, Conflict<ProblemDetails>>> CreateCustomSportAsync(
        Guid complexId,
        Guid userId,
        CreateCustomSportRequest request,
        CancellationToken ct)
    {
        var normalizedName = request.Name.Trim();
        var normalizedIcon = string.IsNullOrWhiteSpace(request.IconUrl) ? null : request.IconUrl.Trim();

        var conflict = await _repository.FindConflictingSportInComplexAsync(complexId, normalizedName, null, ct);
        if (conflict is not null)
        {
            return BuildNameConflict(conflict);
        }

        var now = DateTimeOffset.UtcNow;
        Guid createdId;
        try
        {
            createdId = await _repository.CreateCustomSportAsync(
                complexId,
                normalizedName,
                request.MaxPlayers,
                normalizedIcon,
                userId,
                now,
                ct);
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            _logger.LogWarning("Conflicto concurrente al crear deporte propio {SportName} en complejo {ComplexId}", normalizedName, complexId);
            return TypedResults.Conflict(new ProblemDetails
            {
                Title = "Deporte duplicado",
                Detail = $"Ya existe un deporte llamado '{normalizedName}' en tu complejo.",
                Status = StatusCodes.Status409Conflict
            });
        }

        _logger.LogInformation("Deporte propio creado. ComplexId: {ComplexId}, SportId: {SportId}, Name: {SportName}",
            complexId, createdId, normalizedName);

        var response = new ComplexSportItemResponse(
            Id: createdId,
            Name: normalizedName,
            IconUrl: normalizedIcon,
            MaxPlayers: request.MaxPlayers,
            IsCustom: true,
            IsEnabled: true,
            ActiveCourtsCount: 0,
            ActiveTournamentsCount: 0,
            FutureBookingsCount: 0,
            ActiveRecurringRulesCount: 0);

        return TypedResults.Created($"/api/v1/sports/{createdId}", response);
    }

    public async Task<Results<Ok<ComplexSportItemResponse>, NotFound, Conflict<ProblemDetails>>> UpdateCustomSportAsync(
        Guid complexId,
        Guid sportId,
        UpdateCustomSportRequest request,
        CancellationToken ct)
    {
        var existing = await _repository.GetCustomSportForComplexAsync(complexId, sportId, ct);
        if (existing is null)
        {
            return TypedResults.NotFound();
        }

        var normalizedName = request.Name.Trim();
        var normalizedIcon = string.IsNullOrWhiteSpace(request.IconUrl) ? null : request.IconUrl.Trim();

        var conflict = await _repository.FindConflictingSportInComplexAsync(complexId, normalizedName, sportId, ct);
        if (conflict is not null)
        {
            return BuildNameConflict(conflict);
        }

        var now = DateTimeOffset.UtcNow;
        try
        {
            var updated = await _repository.UpdateCustomSportAsync(
                complexId,
                sportId,
                normalizedName,
                request.MaxPlayers,
                normalizedIcon,
                now,
                ct);

            if (!updated)
            {
                return TypedResults.NotFound();
            }
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            _logger.LogWarning("Conflicto concurrente al actualizar deporte propio {SportId} a {SportName} en complejo {ComplexId}",
                sportId, normalizedName, complexId);
            return TypedResults.Conflict(new ProblemDetails
            {
                Title = "Deporte duplicado",
                Detail = $"Ya existe un deporte llamado '{normalizedName}' en tu complejo.",
                Status = StatusCodes.Status409Conflict
            });
        }

        var usage = await _repository.GetActiveUsageCountsAsync(complexId, sportId, ct);

        _logger.LogInformation("Deporte propio actualizado. ComplexId: {ComplexId}, SportId: {SportId}, Name: {SportName}",
            complexId, sportId, normalizedName);

        return TypedResults.Ok(new ComplexSportItemResponse(
            Id: sportId,
            Name: normalizedName,
            IconUrl: normalizedIcon,
            MaxPlayers: request.MaxPlayers,
            IsCustom: true,
            IsEnabled: true,
            ActiveCourtsCount: usage.ActiveCourtsCount,
            ActiveTournamentsCount: usage.ActiveTournamentsCount,
            FutureBookingsCount: usage.FutureBookingsCount,
            ActiveRecurringRulesCount: usage.ActiveRecurringRulesCount));
    }

    public async Task<Results<NoContent, NotFound, Conflict<ProblemDetails>>> DeleteCustomSportAsync(
        Guid complexId,
        Guid sportId,
        Guid userId,
        CancellationToken ct)
    {
        var existing = await _repository.GetCustomSportForComplexAsync(complexId, sportId, ct);
        if (existing is null)
        {
            return TypedResults.NotFound();
        }

        var usage = await _repository.GetActiveUsageCountsAsync(complexId, sportId, ct);
        if (usage.HasActiveUsage)
        {
            _logger.LogWarning("Bloqueo al eliminar deporte propio {SportName} ({SportId}) por uso activo en complejo {ComplexId}",
                existing.Name, sportId, complexId);
            return BuildActiveUsageConflict(existing.Name, usage, isDelete: true);
        }

        var now = DateTimeOffset.UtcNow;
        var deleted = await _repository.SoftDeleteCustomSportAsync(complexId, sportId, userId, now, ct);
        if (!deleted)
        {
            return TypedResults.NotFound();
        }

        _logger.LogInformation("Deporte propio eliminado lógicamente. ComplexId: {ComplexId}, SportId: {SportId}, Name: {SportName}",
            complexId, sportId, existing.Name);

        return TypedResults.NoContent();
    }

    public async Task<Results<Ok<ComplexSportItemResponse>, NotFound>> EnableBaseSportAsync(
        Guid complexId,
        Guid sportId,
        Guid userId,
        CancellationToken ct)
    {
        var baseSport = await _repository.GetBaseSportForComplexAsync(complexId, sportId, ct);
        if (baseSport is null)
        {
            return TypedResults.NotFound();
        }

        await _repository.SetBaseSportEnabledAsync(complexId, sportId, true, userId, DateTimeOffset.UtcNow, ct);
        var usage = await _repository.GetActiveUsageCountsAsync(complexId, sportId, ct);

        _logger.LogInformation("Deporte base habilitado en complejo. ComplexId: {ComplexId}, SportId: {SportId}, Name: {SportName}",
            complexId, sportId, baseSport.Name);

        return TypedResults.Ok(new ComplexSportItemResponse(
            Id: baseSport.Id,
            Name: baseSport.Name,
            IconUrl: baseSport.IconUrl,
            MaxPlayers: baseSport.MaxPlayers,
            IsCustom: false,
            IsEnabled: true,
            ActiveCourtsCount: usage.ActiveCourtsCount,
            ActiveTournamentsCount: usage.ActiveTournamentsCount,
            FutureBookingsCount: usage.FutureBookingsCount,
            ActiveRecurringRulesCount: usage.ActiveRecurringRulesCount));
    }

    public async Task<Results<Ok<ComplexSportItemResponse>, NotFound, Conflict<ProblemDetails>>> DisableBaseSportAsync(
        Guid complexId,
        Guid sportId,
        Guid userId,
        CancellationToken ct)
    {
        var baseSport = await _repository.GetBaseSportForComplexAsync(complexId, sportId, ct);
        if (baseSport is null)
        {
            return TypedResults.NotFound();
        }

        var usage = await _repository.GetActiveUsageCountsAsync(complexId, sportId, ct);
        if (usage.HasActiveUsage)
        {
            _logger.LogWarning("Bloqueo al quitar deporte base {SportName} ({SportId}) por uso activo en complejo {ComplexId}",
                baseSport.Name, sportId, complexId);
            return BuildActiveUsageConflict(baseSport.Name, usage, isDelete: false);
        }

        await _repository.SetBaseSportEnabledAsync(complexId, sportId, false, userId, DateTimeOffset.UtcNow, ct);

        _logger.LogInformation("Deporte base deshabilitado en complejo. ComplexId: {ComplexId}, SportId: {SportId}, Name: {SportName}",
            complexId, sportId, baseSport.Name);

        return TypedResults.Ok(new ComplexSportItemResponse(
            Id: baseSport.Id,
            Name: baseSport.Name,
            IconUrl: baseSport.IconUrl,
            MaxPlayers: baseSport.MaxPlayers,
            IsCustom: false,
            IsEnabled: false,
            ActiveCourtsCount: 0,
            ActiveTournamentsCount: 0,
            FutureBookingsCount: 0,
            ActiveRecurringRulesCount: 0));
    }

    private static ComplexSportItemResponse ToResponse(SportCatalogRow row) =>
        new(
            Id: row.Id,
            Name: row.Name,
            IconUrl: row.IconUrl,
            MaxPlayers: row.MaxPlayers,
            IsCustom: row.IsCustom,
            IsEnabled: row.IsEnabled,
            ActiveCourtsCount: row.ActiveCourtsCount,
            ActiveTournamentsCount: row.ActiveTournamentsCount,
            FutureBookingsCount: row.FutureBookingsCount,
            ActiveRecurringRulesCount: row.ActiveRecurringRulesCount
        );

    private static Conflict<ProblemDetails> BuildNameConflict(SportConflictRow conflict)
    {
        var detail = !conflict.IsCustom && !conflict.IsEnabled
            ? $"Ya existe el deporte base '{conflict.Name}' en el catálogo del sistema. Podés habilitarlo directamente desde la sección de catálogo base disponible."
            : !conflict.IsCustom
                ? $"El deporte base '{conflict.Name}' ya se encuentra habilitado en tu complejo."
                : $"Ya existe un deporte propio llamado '{conflict.Name}' en tu complejo.";

        return TypedResults.Conflict(new ProblemDetails
        {
            Title = "Nombre de deporte duplicado",
            Detail = detail,
            Status = StatusCodes.Status409Conflict
        });
    }

    private static Conflict<ProblemDetails> BuildActiveUsageConflict(
        string sportName,
        SportActiveUsageCounts usage,
        bool isDelete)
    {
        var reasons = new List<string>();
        if (usage.ActiveCourtsCount > 0)
        {
            reasons.Add($"{usage.ActiveCourtsCount} cancha(s) vigente(s)");
        }
        if (usage.ActiveTournamentsCount > 0)
        {
            reasons.Add($"{usage.ActiveTournamentsCount} torneo(s) activo(s) o en inscripción");
        }
        if (usage.ActiveRecurringRulesCount > 0)
        {
            reasons.Add($"{usage.ActiveRecurringRulesCount} regla(s) de turno fijo activa(s)");
        }
        if (usage.FutureBookingsCount > 0)
        {
            reasons.Add($"{usage.FutureBookingsCount} reserva(s) futura(s) vigente(s)");
        }

        var actionVerb = isDelete ? "eliminar" : "quitar";
        var detail = $"No se puede {actionVerb} el deporte '{sportName}' porque está en uso activo en: {string.Join(", ", reasons)}. Retiralo primero de esos registros.";

        return TypedResults.Conflict(new ProblemDetails
        {
            Title = "Deporte en uso activo",
            Detail = detail,
            Status = StatusCodes.Status409Conflict
        });
    }
}
