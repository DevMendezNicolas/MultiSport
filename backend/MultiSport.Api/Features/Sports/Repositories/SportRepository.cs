using Dapper;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Sports.Models.Entities;

namespace MultiSport.Api.Features.Sports.Repositories;

public sealed class SportRepository : ISportRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public SportRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public async Task<IReadOnlyList<SportCatalogRow>> GetCatalogByComplexAsync(Guid complexId, CancellationToken ct)
    {
        const string sql = @"
            SELECT
                s.id,
                s.complex_id,
                s.name,
                s.icon_url,
                s.max_players,
                (s.complex_id IS NOT NULL) AS is_custom,
                CASE
                    WHEN s.complex_id IS NOT NULL THEN COALESCE(cs.is_enabled, TRUE)
                    ELSE COALESCE(cs.is_enabled, FALSE)
                END AS is_enabled,
                COALESCE(c_cnt.active_courts_count, 0)::int AS active_courts_count,
                COALESCE(t_cnt.active_tournaments_count, 0)::int AS active_tournaments_count,
                COALESCE(b_cnt.future_bookings_count, 0)::int AS future_bookings_count,
                COALESCE(r_cnt.active_recurring_rules_count, 0)::int AS active_recurring_rules_count
            FROM sports s
            LEFT JOIN complex_sports cs
                ON cs.sport_id = s.id
               AND cs.complex_id = @ComplexId
               AND cs.deleted_at IS NULL
            LEFT JOIN (
                SELECT crs.sport_id, COUNT(DISTINCT c.id) AS active_courts_count
                FROM courts_sports crs
                JOIN courts c ON c.id = crs.court_id
                WHERE c.complex_id = @ComplexId
                  AND c.deleted_at IS NULL
                GROUP BY crs.sport_id
            ) c_cnt ON c_cnt.sport_id = s.id
            LEFT JOIN (
                SELECT t.sport_id, COUNT(*) AS active_tournaments_count
                FROM tournaments t
                WHERE t.complex_id = @ComplexId
                  AND t.deleted_at IS NULL
                  AND t.status IN ('draft', 'in_progress')
                GROUP BY t.sport_id
            ) t_cnt ON t_cnt.sport_id = s.id
            LEFT JOIN (
                SELECT b.sport_id, COUNT(*) AS future_bookings_count
                FROM bookings b
                WHERE b.complex_id = @ComplexId
                  AND b.deleted_at IS NULL
                  AND b.start_time_utc > NOW()
                  AND b.status NOT IN ('cancelled', 'expired')
                GROUP BY b.sport_id
            ) b_cnt ON b_cnt.sport_id = s.id
            LEFT JOIN (
                SELECT r.sport_id, COUNT(*) AS active_recurring_rules_count
                FROM recurring_booking_rules r
                WHERE r.complex_id = @ComplexId
                  AND r.deleted_at IS NULL
                  AND r.is_active = TRUE
                  AND r.generation_mode = 'legacy_infinite'
                GROUP BY r.sport_id
            ) r_cnt ON r_cnt.sport_id = s.id
            WHERE s.deleted_at IS NULL
              AND s.is_active = TRUE
              AND (s.complex_id IS NULL OR s.complex_id = @ComplexId)
            ORDER BY s.name ASC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<SportCatalogRow>(new CommandDefinition(
            sql,
            new { ComplexId = complexId },
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<SportCatalogRow?> GetBaseSportForComplexAsync(Guid complexId, Guid sportId, CancellationToken ct)
    {
        const string sql = @"
            SELECT
                s.id,
                s.complex_id,
                s.name,
                s.icon_url,
                s.max_players,
                FALSE AS is_custom,
                COALESCE(cs.is_enabled, FALSE) AS is_enabled,
                0::int AS active_courts_count,
                0::int AS active_tournaments_count,
                0::int AS future_bookings_count,
                0::int AS active_recurring_rules_count
            FROM sports s
            LEFT JOIN complex_sports cs
                ON cs.sport_id = s.id
               AND cs.complex_id = @ComplexId
               AND cs.deleted_at IS NULL
            WHERE s.id = @SportId
              AND s.complex_id IS NULL
              AND s.is_active = TRUE
              AND s.deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<SportCatalogRow>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, SportId = sportId },
            cancellationToken: ct));
    }

    public async Task<SportCatalogRow?> GetCustomSportForComplexAsync(Guid complexId, Guid sportId, CancellationToken ct)
    {
        const string sql = @"
            SELECT
                s.id,
                s.complex_id,
                s.name,
                s.icon_url,
                s.max_players,
                TRUE AS is_custom,
                COALESCE(cs.is_enabled, TRUE) AS is_enabled,
                0::int AS active_courts_count,
                0::int AS active_tournaments_count,
                0::int AS future_bookings_count,
                0::int AS active_recurring_rules_count
            FROM sports s
            LEFT JOIN complex_sports cs
                ON cs.sport_id = s.id
               AND cs.complex_id = @ComplexId
               AND cs.deleted_at IS NULL
            WHERE s.id = @SportId
              AND s.complex_id = @ComplexId
              AND s.is_active = TRUE
              AND s.deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<SportCatalogRow>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, SportId = sportId },
            cancellationToken: ct));
    }

    public async Task<SportConflictRow?> FindConflictingSportInComplexAsync(
        Guid complexId,
        string normalizedName,
        Guid? excludeSportId,
        CancellationToken ct)
    {
        const string sql = @"
            SELECT
                s.id,
                s.name,
                (s.complex_id IS NOT NULL) AS is_custom,
                CASE
                    WHEN s.complex_id IS NOT NULL THEN COALESCE(cs.is_enabled, TRUE)
                    ELSE COALESCE(cs.is_enabled, FALSE)
                END AS is_enabled
            FROM sports s
            LEFT JOIN complex_sports cs
                ON cs.sport_id = s.id
               AND cs.complex_id = @ComplexId
               AND cs.deleted_at IS NULL
            WHERE s.deleted_at IS NULL
              AND s.is_active = TRUE
              AND (s.complex_id IS NULL OR s.complex_id = @ComplexId)
              AND LOWER(BTRIM(public.immutable_unaccent(s.name))) = LOWER(BTRIM(public.immutable_unaccent(@Name)))
              AND (@ExcludeSportId::uuid IS NULL OR s.id <> @ExcludeSportId)
            LIMIT 1;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<SportConflictRow>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, Name = normalizedName, ExcludeSportId = excludeSportId },
            cancellationToken: ct));
    }

    public async Task<SportActiveUsageCounts> GetActiveUsageCountsAsync(Guid complexId, Guid sportId, CancellationToken ct)
    {
        const string sql = @"
            SELECT
                (
                    SELECT COUNT(DISTINCT c.id)::int
                    FROM courts_sports crs
                    JOIN courts c ON c.id = crs.court_id
                    WHERE c.complex_id = @ComplexId
                      AND c.deleted_at IS NULL
                      AND crs.sport_id = @SportId
                ) AS active_courts_count,
                (
                    SELECT COUNT(*)::int
                    FROM tournaments t
                    WHERE t.complex_id = @ComplexId
                      AND t.sport_id = @SportId
                      AND t.deleted_at IS NULL
                      AND t.status IN ('draft', 'in_progress')
                ) AS active_tournaments_count,
                (
                    SELECT COUNT(*)::int
                    FROM bookings b
                    WHERE b.complex_id = @ComplexId
                      AND b.sport_id = @SportId
                      AND b.deleted_at IS NULL
                      AND b.start_time_utc > NOW()
                      AND b.status NOT IN ('cancelled', 'expired')
                ) AS future_bookings_count,
                (
                    SELECT COUNT(*)::int
                    FROM recurring_booking_rules r
                    WHERE r.complex_id = @ComplexId
                      AND r.sport_id = @SportId
                      AND r.deleted_at IS NULL
                      AND r.is_active = TRUE
                      AND r.generation_mode = 'legacy_infinite'
                ) AS active_recurring_rules_count;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleAsync<SportActiveUsageCounts>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, SportId = sportId },
            cancellationToken: ct));
    }

    public async Task SetBaseSportEnabledAsync(
        Guid complexId,
        Guid sportId,
        bool isEnabled,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        const string sql = @"
            INSERT INTO complex_sports (
                id, complex_id, sport_id, is_enabled, created_at, created_by, updated_at, updated_by
            ) VALUES (
                @Id, @ComplexId, @SportId, @IsEnabled, @Now, @UserId, @Now, @UserId
            )
            ON CONFLICT (complex_id, sport_id) WHERE deleted_at IS NULL
            DO UPDATE SET
                is_enabled = EXCLUDED.is_enabled,
                updated_at = EXCLUDED.updated_at,
                updated_by = EXCLUDED.updated_by;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                Id = Guid.NewGuid(),
                ComplexId = complexId,
                SportId = sportId,
                IsEnabled = isEnabled,
                Now = now,
                UserId = userId
            },
            cancellationToken: ct));
    }

    public async Task<Guid> CreateCustomSportAsync(
        Guid complexId,
        string name,
        int maxPlayers,
        string? iconUrl,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        try
        {
            var sportId = Guid.NewGuid();

            const string insertSportSql = @"
                INSERT INTO sports (
                    id, complex_id, name, icon_url, max_players, is_active, created_at, updated_at
                ) VALUES (
                    @Id, @ComplexId, @Name, @IconUrl, @MaxPlayers, TRUE, @Now, @Now
                );";

            await connection.ExecuteAsync(new CommandDefinition(
                insertSportSql,
                new
                {
                    Id = sportId,
                    ComplexId = complexId,
                    Name = name,
                    IconUrl = iconUrl,
                    MaxPlayers = maxPlayers,
                    Now = now
                },
                tx,
                cancellationToken: ct));

            const string insertComplexSportSql = @"
                INSERT INTO complex_sports (
                    id, complex_id, sport_id, is_enabled, created_at, created_by, updated_at, updated_by
                ) VALUES (
                    @Id, @ComplexId, @SportId, TRUE, @Now, @UserId, @Now, @UserId
                );";

            await connection.ExecuteAsync(new CommandDefinition(
                insertComplexSportSql,
                new
                {
                    Id = Guid.NewGuid(),
                    ComplexId = complexId,
                    SportId = sportId,
                    Now = now,
                    UserId = userId
                },
                tx,
                cancellationToken: ct));

            await tx.CommitAsync(ct);
            return sportId;
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<bool> UpdateCustomSportAsync(
        Guid complexId,
        Guid sportId,
        string name,
        int maxPlayers,
        string? iconUrl,
        DateTimeOffset now,
        CancellationToken ct)
    {
        const string sql = @"
            UPDATE sports
            SET name = @Name,
                max_players = @MaxPlayers,
                icon_url = @IconUrl,
                updated_at = @Now
            WHERE id = @SportId
              AND complex_id = @ComplexId
              AND deleted_at IS NULL
              AND is_active = TRUE;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var affected = await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                SportId = sportId,
                ComplexId = complexId,
                Name = name,
                MaxPlayers = maxPlayers,
                IconUrl = iconUrl,
                Now = now
            },
            cancellationToken: ct));

        return affected > 0;
    }

    public async Task<bool> SoftDeleteCustomSportAsync(
        Guid complexId,
        Guid sportId,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        try
        {
            const string softDeleteSportSql = @"
                UPDATE sports
                SET is_active = FALSE,
                    deleted_at = @Now,
                    updated_at = @Now
                WHERE id = @SportId
                  AND complex_id = @ComplexId
                  AND deleted_at IS NULL;";

            var affected = await connection.ExecuteAsync(new CommandDefinition(
                softDeleteSportSql,
                new { SportId = sportId, ComplexId = complexId, Now = now },
                tx,
                cancellationToken: ct));

            if (affected == 0)
            {
                await tx.RollbackAsync(ct);
                return false;
            }

            const string softDeleteComplexSportSql = @"
                UPDATE complex_sports
                SET is_enabled = FALSE,
                    deleted_at = @Now,
                    deleted_by = @UserId,
                    updated_at = @Now,
                    updated_by = @UserId
                WHERE complex_id = @ComplexId
                  AND sport_id = @SportId
                  AND deleted_at IS NULL;";

            await connection.ExecuteAsync(new CommandDefinition(
                softDeleteComplexSportSql,
                new { ComplexId = complexId, SportId = sportId, UserId = userId, Now = now },
                tx,
                cancellationToken: ct));

            await tx.CommitAsync(ct);
            return true;
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }
}
