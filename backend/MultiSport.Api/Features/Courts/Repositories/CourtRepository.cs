using System.Data;
using Dapper;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Courts.Models.Dtos;
using MultiSport.Api.Features.Courts.Models.Entities;

namespace MultiSport.Api.Features.Courts.Repositories;

public sealed class CourtRepository : ICourtRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public CourtRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public async Task<bool> CourtNameExistsInComplexAsync(Guid complexId, string name, CancellationToken ct)
    {
        const string sql = @"
            SELECT EXISTS (
                SELECT 1 
                FROM courts 
                WHERE complex_id = @ComplexId 
                  AND LOWER(name) = LOWER(@Name) 
                  AND deleted_at IS NULL
            );";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, Name = name.Trim() },
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<Sport>> GetActiveSportsAsync(Guid complexId, CancellationToken ct)
    {
        const string sql = @"
            SELECT s.id, s.name, s.icon_url, s.max_players, s.is_active, s.created_at, s.updated_at, s.deleted_at
            FROM sports s
            JOIN complex_sports cs
                ON cs.sport_id = s.id
               AND cs.complex_id = @ComplexId
               AND cs.is_enabled = TRUE
               AND cs.deleted_at IS NULL
            WHERE s.deleted_at IS NULL
              AND s.is_active = TRUE
              AND (s.complex_id IS NULL OR s.complex_id = @ComplexId)
            ORDER BY s.name ASC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var sports = await connection.QueryAsync<Sport>(new CommandDefinition(
            sql,
            new { ComplexId = complexId },
            cancellationToken: ct));
        return sports.AsList();
    }

    public async Task<IReadOnlyList<Sport>> GetSportsByIdsAsync(IEnumerable<Guid> sportIds, CancellationToken ct)
    {
        var idsArray = sportIds.Distinct().ToArray();
        if (idsArray.Length == 0)
        {
            return Array.Empty<Sport>();
        }

        const string sql = @"
            SELECT id, name, icon_url, max_players, is_active, created_at, updated_at, deleted_at
            FROM sports
            WHERE id = ANY(@SportIds);";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var sports = await connection.QueryAsync<Sport>(new CommandDefinition(
            sql,
            new { SportIds = idsArray },
            cancellationToken: ct));
        return sports.AsList();
    }

    public async Task<IReadOnlyList<Guid>> GetExistingActiveSportIdsAsync(Guid complexId, IEnumerable<Guid> sportIds, CancellationToken ct)
    {
        const string sql = @"
            SELECT s.id
            FROM sports s
            JOIN complex_sports cs
                ON cs.sport_id = s.id
               AND cs.complex_id = @ComplexId
               AND cs.is_enabled = TRUE
               AND cs.deleted_at IS NULL
            WHERE s.id = ANY(@SportIds)
              AND s.deleted_at IS NULL
              AND s.is_active = TRUE
              AND (s.complex_id IS NULL OR s.complex_id = @ComplexId);";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var ids = await connection.QueryAsync<Guid>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, SportIds = sportIds.ToArray() },
            cancellationToken: ct));
        return ids.AsList();
    }

    public async Task<Court> CreateCourtWithSportsAndPricingRulesAsync(
        Court court,
        IEnumerable<CourtSport> courtSports,
        IEnumerable<CourtPricingRule> pricingRules,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        const string insertCourtSql = @"
            INSERT INTO courts (
                id, complex_id, name, surface_type, image_key, is_covered, has_lighting,
                is_active, created_at, created_by, updated_at, updated_by
            ) VALUES (
                @Id, @ComplexId, @Name, @SurfaceType, @ImageKey, @IsCovered, @HasLighting,
                @IsActive, @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy
            );";

        await connection.ExecuteAsync(new CommandDefinition(
            insertCourtSql,
            new
            {
                court.Id,
                court.ComplexId,
                court.Name,
                court.SurfaceType,
                court.ImageKey,
                court.IsCovered,
                court.HasLighting,
                court.IsActive,
                court.CreatedAt,
                court.CreatedBy,
                court.UpdatedAt,
                court.UpdatedBy
            },
            transaction: transaction,
            cancellationToken: ct));

        const string insertCourtSportSql = @"
            INSERT INTO courts_sports (
                id, court_id, sport_id, duration_minutes, base_price, created_at, updated_at
            ) VALUES (
                @Id, @CourtId, @SportId, @DurationMinutes, @BasePrice, @CreatedAt, @UpdatedAt
            );";

        foreach (var cs in courtSports)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                insertCourtSportSql,
                new
                {
                    cs.Id,
                    cs.CourtId,
                    cs.SportId,
                    cs.DurationMinutes,
                    cs.BasePrice,
                    cs.CreatedAt,
                    cs.UpdatedAt
                },
                transaction: transaction,
                cancellationToken: ct));
        }

        const string insertPricingRuleSql = @"
            INSERT INTO court_pricing_rules (
                id, court_sport_id, day_of_week, start_time, end_time, price, duration_minutes, created_at, updated_at
            ) VALUES (
                @Id, @CourtSportId, @DayOfWeek, @StartTime, @EndTime, @Price, @DurationMinutes, @CreatedAt, @UpdatedAt
            );";

        foreach (var rule in pricingRules)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                insertPricingRuleSql,
                new
                {
                    rule.Id,
                    rule.CourtSportId,
                    rule.DayOfWeek,
                    rule.StartTime,
                    rule.EndTime,
                    rule.Price,
                    rule.DurationMinutes,
                    rule.CreatedAt,
                    rule.UpdatedAt
                },
                transaction: transaction,
                cancellationToken: ct));
        }

        await transaction.CommitAsync(ct);

        return court;
    }

    public async Task<Court?> GetCourtByIdAsync(Guid courtId, Guid complexId, CancellationToken ct)
    {
        const string sql = @"
            SELECT id, complex_id, name, surface_type, image_key, is_covered, has_lighting,
                   is_active, created_at, created_by, updated_at, updated_by, deleted_at, deleted_by
            FROM courts
            WHERE id = @CourtId AND complex_id = @ComplexId AND deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<Court>(new CommandDefinition(
            sql,
            new { CourtId = courtId, ComplexId = complexId },
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<CourtSport>> GetCourtSportsByCourtIdAsync(Guid courtId, CancellationToken ct)
    {
        const string sql = @"
            SELECT id, court_id, sport_id, duration_minutes, base_price, created_at, updated_at
            FROM courts_sports
            WHERE court_id = @CourtId;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var courtSports = await connection.QueryAsync<CourtSport>(new CommandDefinition(
            sql,
            new { CourtId = courtId },
            cancellationToken: ct));
        return courtSports.AsList();
    }

    public async Task<IReadOnlyList<CourtPricingRule>> GetPricingRulesByCourtSportIdsAsync(IEnumerable<Guid> courtSportIds, CancellationToken ct)
    {
        var idsList = courtSportIds.ToArray();
        if (idsList.Length == 0)
        {
            return Array.Empty<CourtPricingRule>();
        }

        const string sql = @"
            SELECT id, court_sport_id, day_of_week, start_time, end_time, price, duration_minutes, created_at, updated_at
            FROM court_pricing_rules
            WHERE court_sport_id = ANY(@CourtSportIds)
            ORDER BY day_of_week ASC, start_time ASC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rules = await connection.QueryAsync<CourtPricingRule>(new CommandDefinition(
            sql,
            new { CourtSportIds = idsList },
            cancellationToken: ct));
        return rules.AsList();
    }

    public async Task<IReadOnlyList<Court>> GetCourtsByComplexIdAsync(Guid complexId, CancellationToken ct)
    {
        const string sql = @"
            SELECT id, complex_id, name, surface_type, image_key, is_covered, has_lighting,
                   is_active, created_at, created_by, updated_at, updated_by, deleted_at, deleted_by
            FROM courts
            WHERE complex_id = @ComplexId AND deleted_at IS NULL
            ORDER BY created_at DESC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var courts = await connection.QueryAsync<Court>(new CommandDefinition(
            sql,
            new { ComplexId = complexId },
            cancellationToken: ct));
        return courts.AsList();
    }

    public async Task<bool> CourtNameExistsInComplexExcludingCourtAsync(Guid complexId, string name, Guid courtId, CancellationToken ct)
    {
        const string sql = @"
            SELECT EXISTS (
                SELECT 1 
                FROM courts 
                WHERE complex_id = @ComplexId 
                  AND LOWER(name) = LOWER(@Name) 
                  AND id != @CourtId
                  AND deleted_at IS NULL
            );";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, Name = name.Trim(), CourtId = courtId },
            cancellationToken: ct));
    }

    public async Task<int> GetActiveFutureBookingsCountAsync(Guid courtId, CancellationToken ct)
    {
        const string sql = @"
            SELECT COUNT(1)
            FROM bookings
            WHERE court_id = @CourtId
              AND deleted_at IS NULL
              AND status NOT IN ('cancelled', 'expired', 'blocked')
              AND start_time_utc > CURRENT_TIMESTAMP;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { CourtId = courtId },
            cancellationToken: ct));
    }

    public async Task<int> GetActiveFutureBookingsCountForSportAsync(Guid courtId, Guid sportId, CancellationToken ct)
    {
        const string sql = @"
            SELECT COUNT(1)
            FROM bookings
            WHERE court_id = @CourtId
              AND sport_id = @SportId
              AND deleted_at IS NULL
              AND event_id IS NULL
              AND status IN ('pending', 'confirmed')
              AND end_time_utc > CURRENT_TIMESTAMP;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { CourtId = courtId, SportId = sportId },
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<CourtFutureBooking>> GetActiveFutureBookingsAsync(Guid courtId, CancellationToken ct)
    {
        const string sql = @"
            SELECT
                b.id AS Id,
                b.court_id AS CourtId,
                b.sport_id AS SportId,
                s.name AS SportName,
                b.customer_name AS CustomerName,
                b.start_time_utc AS StartTimeUtc,
                b.end_time_utc AS EndTimeUtc,
                b.status AS Status,
                b.is_recurring AS IsRecurring,
                b.recurring_group_id AS RecurringGroupId,
                b.tournament_match_id AS TournamentMatchId,
                tm.tournament_id AS TournamentId,
                t.name AS TournamentName
            FROM bookings b
            INNER JOIN sports s ON s.id = b.sport_id
            LEFT JOIN tournament_matches tm ON tm.id = b.tournament_match_id AND tm.deleted_at IS NULL
            LEFT JOIN tournaments t ON t.id = tm.tournament_id AND t.deleted_at IS NULL
            WHERE b.court_id = @CourtId
              AND b.deleted_at IS NULL
              AND b.event_id IS NULL
              AND b.status IN ('pending', 'confirmed')
              AND b.end_time_utc > CURRENT_TIMESTAMP
            ORDER BY b.start_time_utc ASC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var bookings = await connection.QueryAsync<CourtFutureBooking>(new CommandDefinition(
            sql,
            new { CourtId = courtId },
            cancellationToken: ct));
        return bookings.AsList();
    }

    public async Task<CourtAtomicUpdateResult> UpdateCourtAtomicallyAsync(
        Court court,
        IReadOnlyList<CourtSport> courtSports,
        IReadOnlyList<CourtPricingRule> pricingRules,
        Func<
            IReadOnlyList<CourtSport>,
            IReadOnlyList<CourtPricingRule>,
            IReadOnlyList<CourtFutureBooking>,
            IReadOnlyList<CourtLegacyRecurringRule>,
            IReadOnlyList<CourtUpdateConflictItem>> evaluateConflicts,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        const string lockCourtSql = @"
            SELECT id
            FROM courts
            WHERE id = @Id AND complex_id = @ComplexId AND deleted_at IS NULL
            FOR UPDATE;";

        var lockedId = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
            lockCourtSql,
            new { court.Id, court.ComplexId },
            transaction: transaction,
            cancellationToken: ct));

        if (!lockedId.HasValue)
        {
            await transaction.RollbackAsync(ct);
            return new CourtAtomicUpdateResult(false, true, null, Array.Empty<CourtUpdateConflictItem>());
        }

        const string selectExistingCourtSportsSql = @"
            SELECT id, court_id, sport_id, duration_minutes, base_price, created_at, updated_at
            FROM courts_sports
            WHERE court_id = @CourtId;";

        var existingCourtSports = (await connection.QueryAsync<CourtSport>(new CommandDefinition(
            selectExistingCourtSportsSql,
            new { CourtId = court.Id },
            transaction: transaction,
            cancellationToken: ct))).AsList();

        var existingCourtSportIds = existingCourtSports.Select(cs => cs.Id).ToArray();
        var existingPricingRules = new List<CourtPricingRule>();
        if (existingCourtSportIds.Length > 0)
        {
            const string selectExistingRulesSql = @"
                SELECT id, court_sport_id, day_of_week, start_time, end_time, price, duration_minutes, created_at, updated_at
                FROM court_pricing_rules
                WHERE court_sport_id = ANY(@CourtSportIds)
                ORDER BY day_of_week ASC, start_time ASC;";

            existingPricingRules = (await connection.QueryAsync<CourtPricingRule>(new CommandDefinition(
                selectExistingRulesSql,
                new { CourtSportIds = existingCourtSportIds },
                transaction: transaction,
                cancellationToken: ct))).AsList();
        }

        var newSportIds = courtSports.Select(cs => cs.SportId).ToHashSet();
        var removedSportIds = existingCourtSports
            .Where(cs => !newSportIds.Contains(cs.SportId))
            .Select(cs => cs.SportId)
            .Distinct()
            .ToArray();

        // Validar compromisos futuros/en curso únicamente bajo lock FOR UPDATE si se quitan deportes o se recorta algún horario
        var needsCommitmentValidation = removedSportIds.Length > 0
            || DidAvailabilityShrink(existingCourtSports, existingPricingRules, courtSports, pricingRules);

        if (needsCommitmentValidation)
        {
            const string protectedBookingsSql = @"
                SELECT
                    b.id AS Id,
                    b.court_id AS CourtId,
                    b.sport_id AS SportId,
                    s.name AS SportName,
                    b.customer_name AS CustomerName,
                    b.start_time_utc AS StartTimeUtc,
                    b.end_time_utc AS EndTimeUtc,
                    b.status AS Status,
                    b.is_recurring AS IsRecurring,
                    b.recurring_group_id AS RecurringGroupId,
                    b.tournament_match_id AS TournamentMatchId,
                    tm.tournament_id AS TournamentId,
                    t.name AS TournamentName
                FROM bookings b
                INNER JOIN sports s ON s.id = b.sport_id
                LEFT JOIN tournament_matches tm ON tm.id = b.tournament_match_id AND tm.deleted_at IS NULL
                LEFT JOIN tournaments t ON t.id = tm.tournament_id AND t.deleted_at IS NULL
                WHERE b.court_id = @CourtId
                  AND b.complex_id = @ComplexId
                  AND b.deleted_at IS NULL
                  AND b.event_id IS NULL
                  AND b.status IN ('pending', 'confirmed')
                  AND b.end_time_utc > CURRENT_TIMESTAMP
                ORDER BY b.start_time_utc ASC;";

            var protectedBookings = (await connection.QueryAsync<CourtFutureBooking>(new CommandDefinition(
                protectedBookingsSql,
                new { CourtId = court.Id, court.ComplexId },
                transaction: transaction,
                cancellationToken: ct))).AsList();

            const string legacyRecurringRulesSql = @"
                SELECT
                    r.id AS Id,
                    r.court_id AS CourtId,
                    r.sport_id AS SportId,
                    s.name AS SportName,
                    r.customer_name AS CustomerName,
                    r.day_of_week AS DayOfWeek,
                    r.start_time AS StartTime,
                    r.end_time AS EndTime
                FROM recurring_booking_rules r
                INNER JOIN sports s ON s.id = r.sport_id
                WHERE r.court_id = @CourtId
                  AND r.complex_id = @ComplexId
                  AND r.deleted_at IS NULL
                  AND r.is_active = TRUE
                  AND COALESCE(r.generation_mode, 'legacy_infinite') = 'legacy_infinite'
                ORDER BY r.day_of_week ASC, r.start_time ASC;";

            var legacyRecurringRules = (await connection.QueryAsync<CourtLegacyRecurringRule>(new CommandDefinition(
                legacyRecurringRulesSql,
                new { CourtId = court.Id, court.ComplexId },
                transaction: transaction,
                cancellationToken: ct))).AsList();

            var conflicts = evaluateConflicts(existingCourtSports, existingPricingRules, protectedBookings, legacyRecurringRules);
            if (conflicts.Count > 0)
            {
                await transaction.RollbackAsync(ct);
                return new CourtAtomicUpdateResult(false, false, null, conflicts);
            }
        }

        // Reasignar de forma segura el deporte placeholder en reservas técnicas de Eventos o bloqueos operativos futuros
        // si la disciplina quitada era su placeholder, antes de actualizar courts_sports
        if (removedSportIds.Length > 0 && courtSports.Count > 0)
        {
            const string reassignPlaceholderSql = @"
                UPDATE bookings
                SET sport_id = @FallbackSportId,
                    updated_at = @UpdatedAt,
                    updated_by = @UpdatedBy
                WHERE court_id = @CourtId
                  AND complex_id = @ComplexId
                  AND deleted_at IS NULL
                  AND sport_id = ANY(@RemovedSportIds)
                  AND end_time_utc > CURRENT_TIMESTAMP
                  AND (event_id IS NOT NULL OR status = 'blocked');";

            await connection.ExecuteAsync(new CommandDefinition(
                reassignPlaceholderSql,
                new
                {
                    FallbackSportId = courtSports[0].SportId,
                    court.UpdatedAt,
                    court.UpdatedBy,
                    CourtId = court.Id,
                    court.ComplexId,
                    RemovedSportIds = removedSportIds
                },
                transaction: transaction,
                cancellationToken: ct));
        }

        const string updateCourtSql = @"
            UPDATE courts
            SET name = @Name,
                surface_type = @SurfaceType,
                image_key = @ImageKey,
                is_covered = @IsCovered,
                has_lighting = @HasLighting,
                updated_at = @UpdatedAt,
                updated_by = @UpdatedBy
            WHERE id = @Id AND complex_id = @ComplexId AND deleted_at IS NULL;";

        await connection.ExecuteAsync(new CommandDefinition(
            updateCourtSql,
            new
            {
                court.Id,
                court.ComplexId,
                court.Name,
                court.SurfaceType,
                court.ImageKey,
                court.IsCovered,
                court.HasLighting,
                court.UpdatedAt,
                court.UpdatedBy
            },
            transaction: transaction,
            cancellationToken: ct));

        // 1. Eliminar courts_sports que ya no están asociados
        const string deleteCourtSportSql = "DELETE FROM courts_sports WHERE id = @Id;";
        var toDelete = existingCourtSports.Where(cs => !newSportIds.Contains(cs.SportId)).ToList();
        foreach (var cs in toDelete)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                deleteCourtSportSql,
                new { cs.Id },
                transaction: transaction,
                cancellationToken: ct));
        }

        // 2. Eliminar pricing_rules existentes de la cancha para reemplazarlas
        const string deletePricingRulesSql = @"
            DELETE FROM court_pricing_rules 
            WHERE court_sport_id IN (SELECT id FROM courts_sports WHERE court_id = @CourtId);";

        await connection.ExecuteAsync(new CommandDefinition(
            deletePricingRulesSql,
            new { CourtId = court.Id },
            transaction: transaction,
            cancellationToken: ct));

        // 3. Sincronizar courts_sports y mapear IDs reales para inserción consistente de reglas
        const string insertCourtSportSql = @"
            INSERT INTO courts_sports (
                id, court_id, sport_id, duration_minutes, base_price, created_at, updated_at
            ) VALUES (
                @Id, @CourtId, @SportId, @DurationMinutes, @BasePrice, @CreatedAt, @UpdatedAt
            );";

        const string updateCourtSportSql = @"
            UPDATE courts_sports
            SET duration_minutes = @DurationMinutes,
                base_price = @BasePrice,
                updated_at = @UpdatedAt
            WHERE id = @Id;";

        var persistedCourtSportIdMap = new Dictionary<Guid, Guid>();
        foreach (var cs in courtSports)
        {
            var existing = existingCourtSports.FirstOrDefault(e => e.SportId == cs.SportId);
            if (existing is not null)
            {
                persistedCourtSportIdMap[cs.Id] = existing.Id;
                await connection.ExecuteAsync(new CommandDefinition(
                    updateCourtSportSql,
                    new
                    {
                        existing.Id,
                        cs.DurationMinutes,
                        cs.BasePrice,
                        cs.UpdatedAt
                    },
                    transaction: transaction,
                    cancellationToken: ct));
            }
            else
            {
                persistedCourtSportIdMap[cs.Id] = cs.Id;
                await connection.ExecuteAsync(new CommandDefinition(
                    insertCourtSportSql,
                    new
                    {
                        cs.Id,
                        cs.CourtId,
                        cs.SportId,
                        cs.DurationMinutes,
                        cs.BasePrice,
                        cs.CreatedAt,
                        cs.UpdatedAt
                    },
                    transaction: transaction,
                    cancellationToken: ct));
            }
        }

        // 4. Insertar las nuevas pricing rules
        const string insertPricingRuleSql = @"
            INSERT INTO court_pricing_rules (
                id, court_sport_id, day_of_week, start_time, end_time, price, duration_minutes, created_at, updated_at
            ) VALUES (
                @Id, @CourtSportId, @DayOfWeek, @StartTime, @EndTime, @Price, @DurationMinutes, @CreatedAt, @UpdatedAt
            );";

        foreach (var rule in pricingRules)
        {
            var effectiveCourtSportId = persistedCourtSportIdMap.TryGetValue(rule.CourtSportId, out var mappedId)
                ? mappedId
                : rule.CourtSportId;

            await connection.ExecuteAsync(new CommandDefinition(
                insertPricingRuleSql,
                new
                {
                    rule.Id,
                    CourtSportId = effectiveCourtSportId,
                    rule.DayOfWeek,
                    rule.StartTime,
                    rule.EndTime,
                    rule.Price,
                    rule.DurationMinutes,
                    rule.CreatedAt,
                    rule.UpdatedAt
                },
                transaction: transaction,
                cancellationToken: ct));
        }

        await transaction.CommitAsync(ct);
        return new CourtAtomicUpdateResult(true, false, court, Array.Empty<CourtUpdateConflictItem>());
    }

    private static bool DidAvailabilityShrink(
        IReadOnlyList<CourtSport> existingCourtSports,
        IReadOnlyList<CourtPricingRule> existingPricingRules,
        IReadOnlyList<CourtSport> newCourtSports,
        IReadOnlyList<CourtPricingRule> newPricingRules)
    {
        var newCourtSportBySportId = newCourtSports.ToDictionary(cs => cs.SportId, cs => cs.Id);

        foreach (var existingCs in existingCourtSports)
        {
            if (!newCourtSportBySportId.TryGetValue(existingCs.SportId, out var newCourtSportId))
            {
                return true;
            }

            var oldRulesForSport = existingPricingRules.Where(r => r.CourtSportId == existingCs.Id);
            foreach (var oldRule in oldRulesForSport)
            {
                var oldStart = oldRule.StartTime.ToTimeSpan();
                var oldEnd = ComplexTimeHelper.NormalizeEndTimeSpan(oldRule.EndTime);

                var newIntervalsForDay = newPricingRules
                    .Where(r => r.CourtSportId == newCourtSportId && r.DayOfWeek == oldRule.DayOfWeek)
                    .Select(r => (Start: r.StartTime.ToTimeSpan(), End: ComplexTimeHelper.NormalizeEndTimeSpan(r.EndTime)));

                if (!ComplexTimeHelper.IsSliceCoveredByContinuousIntervals(oldStart, oldEnd, newIntervalsForDay))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public async Task<bool> SoftDeleteCourtAsync(Guid courtId, Guid complexId, Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        const string sql = @"
            UPDATE courts
            SET is_active = FALSE,
                deleted_at = @Now,
                deleted_by = @UserId,
                updated_at = @Now,
                updated_by = @UserId
            WHERE id = @CourtId AND complex_id = @ComplexId AND deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new { CourtId = courtId, ComplexId = complexId, UserId = userId, Now = now },
            cancellationToken: ct));

        return rows > 0;
    }
}
