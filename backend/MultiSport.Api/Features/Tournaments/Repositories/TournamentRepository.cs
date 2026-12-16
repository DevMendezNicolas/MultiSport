using System.Data.Common;
using Dapper;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Tournaments.Models.Dtos;
using MultiSport.Api.Features.Tournaments.Models.Entities;

namespace MultiSport.Api.Features.Tournaments.Repositories;

public sealed class TournamentRepository : ITournamentRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public TournamentRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public async Task<SportInfoRow?> GetActiveSportAsync(Guid sportId, Guid complexId, CancellationToken ct)
    {
        const string sql = @"
            SELECT s.id, s.name, s.max_players
            FROM sports s
            JOIN complex_sports cs
                ON cs.sport_id = s.id
               AND cs.complex_id = @ComplexId
               AND cs.is_enabled = TRUE
               AND cs.deleted_at IS NULL
            WHERE s.id = @SportId
              AND s.is_active = TRUE
              AND s.deleted_at IS NULL
              AND (s.complex_id IS NULL OR s.complex_id = @ComplexId);";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<SportInfoRow>(new CommandDefinition(
            sql,
            new { SportId = sportId, ComplexId = complexId },
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<TournamentSummaryResponse>> GetTournamentsByComplexAsync(
        Guid complexId,
        string? status,
        Guid? sportId,
        CancellationToken ct)
    {
        const string sql = @"
            SELECT
                t.id,
                t.complex_id,
                t.sport_id,
                s.name AS sport_name,
                t.name,
                t.format,
                t.scoring_mode,
                t.status,
                t.start_date,
                t.end_date,
                t.match_duration_minutes,
                t.registration_fee_per_team,
                t.match_fee_per_team,
                COALESCE(tm_cnt.teams_count, 0)::int AS teams_count,
                COALESCE(mt_cnt.matches_total, 0)::int AS matches_total,
                COALESCE(mt_cnt.matches_completed, 0)::int AS matches_completed,
                t.created_at
            FROM tournaments t
            JOIN sports s ON s.id = t.sport_id
            LEFT JOIN (
                SELECT tournament_id, COUNT(*) AS teams_count
                FROM tournament_teams
                WHERE deleted_at IS NULL AND status = 'active'
                GROUP BY tournament_id
            ) tm_cnt ON tm_cnt.tournament_id = t.id
            LEFT JOIN (
                SELECT
                    tournament_id,
                    COUNT(*) FILTER (WHERE is_bye = FALSE AND status <> 'cancelled') AS matches_total,
                    COUNT(*) FILTER (WHERE is_bye = FALSE AND status IN ('completed', 'walkover')) AS matches_completed
                FROM tournament_matches
                WHERE deleted_at IS NULL
                GROUP BY tournament_id
            ) mt_cnt ON mt_cnt.tournament_id = t.id
            WHERE t.complex_id = @ComplexId
              AND t.deleted_at IS NULL
              AND (@Status::varchar IS NULL OR t.status = @Status)
              AND (@SportId::uuid IS NULL OR t.sport_id = @SportId)
            ORDER BY
                CASE t.status WHEN 'in_progress' THEN 0 WHEN 'draft' THEN 1 WHEN 'completed' THEN 2 ELSE 3 END,
                t.start_date DESC,
                t.created_at DESC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<TournamentSummaryResponse>(new CommandDefinition(
            sql,
            new
            {
                ComplexId = complexId,
                Status = string.IsNullOrWhiteSpace(status) ? null : status.Trim(),
                SportId = sportId
            },
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<Tournament?> GetTournamentByIdAsync(Guid tournamentId, Guid complexId, CancellationToken ct)
    {
        const string sql = @"
            SELECT
                t.*,
                s.name AS sport_name
            FROM tournaments t
            JOIN sports s ON s.id = t.sport_id
            WHERE t.id = @TournamentId
              AND t.complex_id = @ComplexId
              AND t.deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<Tournament>(new CommandDefinition(
            sql,
            new { TournamentId = tournamentId, ComplexId = complexId },
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<TournamentStage>> GetStagesAsync(Guid tournamentId, CancellationToken ct)
    {
        const string sql = @"
            SELECT *
            FROM tournament_stages
            WHERE tournament_id = @TournamentId AND deleted_at IS NULL
            ORDER BY stage_order ASC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<TournamentStage>(new CommandDefinition(
            sql,
            new { TournamentId = tournamentId },
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<IReadOnlyList<TournamentGroup>> GetGroupsAsync(Guid tournamentId, CancellationToken ct)
    {
        const string sql = @"
            SELECT *
            FROM tournament_groups
            WHERE tournament_id = @TournamentId AND deleted_at IS NULL
            ORDER BY group_order ASC, name ASC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<TournamentGroup>(new CommandDefinition(
            sql,
            new { TournamentId = tournamentId },
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<IReadOnlyList<TournamentTeam>> GetTeamsAsync(Guid tournamentId, CancellationToken ct)
    {
        const string sql = @"
            SELECT
                tt.*,
                tg.name AS group_name
            FROM tournament_teams tt
            LEFT JOIN tournament_groups tg ON tg.id = tt.group_id AND tg.deleted_at IS NULL
            WHERE tt.tournament_id = @TournamentId AND tt.deleted_at IS NULL
            ORDER BY
                CASE tt.status WHEN 'active' THEN 0 WHEN 'withdrawn' THEN 1 ELSE 2 END,
                COALESCE(tt.seed_number, 9999) ASC,
                tt.name ASC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<TournamentTeam>(new CommandDefinition(
            sql,
            new { TournamentId = tournamentId },
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<TournamentTeam?> GetTeamByIdAsync(Guid tournamentId, Guid teamId, CancellationToken ct)
    {
        const string sql = @"
            SELECT
                tt.*,
                tg.name AS group_name
            FROM tournament_teams tt
            LEFT JOIN tournament_groups tg ON tg.id = tt.group_id AND tg.deleted_at IS NULL
            WHERE tt.tournament_id = @TournamentId
              AND tt.id = @TeamId
              AND tt.deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<TournamentTeam>(new CommandDefinition(
            sql,
            new { TournamentId = tournamentId, TeamId = teamId },
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<TournamentPlayer>> GetPlayersAsync(Guid tournamentId, CancellationToken ct)
    {
        const string sql = @"
            SELECT *
            FROM tournament_players
            WHERE tournament_id = @TournamentId AND deleted_at IS NULL
            ORDER BY is_captain DESC, COALESCE(jersey_number, 9999) ASC, full_name ASC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<TournamentPlayer>(new CommandDefinition(
            sql,
            new { TournamentId = tournamentId },
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<IReadOnlyList<TournamentMatch>> GetMatchesAsync(Guid tournamentId, CancellationToken ct)
    {
        const string sql = @"
            SELECT
                tm.*,
                tg.name AS group_name,
                b.court_id,
                c.name AS court_name,
                b.start_time_utc,
                b.end_time_utc,
                ht.name AS home_team_name,
                at_team.name AS away_team_name
            FROM tournament_matches tm
            LEFT JOIN tournament_groups tg ON tg.id = tm.group_id AND tg.deleted_at IS NULL
            LEFT JOIN bookings b ON b.id = tm.booking_id AND b.deleted_at IS NULL AND b.status NOT IN ('cancelled', 'expired')
            LEFT JOIN courts c ON c.id = b.court_id AND c.deleted_at IS NULL
            LEFT JOIN tournament_teams ht ON ht.id = tm.home_team_id
            LEFT JOIN tournament_teams at_team ON at_team.id = tm.away_team_id
            WHERE tm.tournament_id = @TournamentId AND tm.deleted_at IS NULL
            ORDER BY tm.stage_id, tm.round_number ASC, tm.match_order ASC, tm.leg_number ASC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<TournamentMatch>(new CommandDefinition(
            sql,
            new { TournamentId = tournamentId },
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<TournamentMatch?> GetMatchByIdAsync(Guid tournamentId, Guid matchId, CancellationToken ct)
    {
        const string sql = @"
            SELECT
                tm.*,
                tg.name AS group_name,
                b.court_id,
                c.name AS court_name,
                b.start_time_utc,
                b.end_time_utc,
                ht.name AS home_team_name,
                at_team.name AS away_team_name
            FROM tournament_matches tm
            LEFT JOIN tournament_groups tg ON tg.id = tm.group_id AND tg.deleted_at IS NULL
            LEFT JOIN bookings b ON b.id = tm.booking_id AND b.deleted_at IS NULL AND b.status NOT IN ('cancelled', 'expired')
            LEFT JOIN courts c ON c.id = b.court_id AND c.deleted_at IS NULL
            LEFT JOIN tournament_teams ht ON ht.id = tm.home_team_id
            LEFT JOIN tournament_teams at_team ON at_team.id = tm.away_team_id
            WHERE tm.tournament_id = @TournamentId
              AND tm.id = @MatchId
              AND tm.deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<TournamentMatch>(new CommandDefinition(
            sql,
            new { TournamentId = tournamentId, MatchId = matchId },
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<TournamentMatchSet>> GetMatchSetsByTournamentAsync(Guid tournamentId, CancellationToken ct)
    {
        const string sql = @"
            SELECT tms.*
            FROM tournament_match_sets tms
            JOIN tournament_matches tm ON tm.id = tms.match_id
            WHERE tm.tournament_id = @TournamentId AND tm.deleted_at IS NULL
            ORDER BY tms.match_id, tms.set_number ASC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<TournamentMatchSet>(new CommandDefinition(
            sql,
            new { TournamentId = tournamentId },
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<IReadOnlyList<TournamentMatchEvent>> GetMatchEventsByTournamentAsync(Guid tournamentId, CancellationToken ct)
    {
        const string sql = @"
            SELECT
                tme.*,
                tt.name AS team_name,
                tp.full_name AS player_name
            FROM tournament_match_events tme
            JOIN tournament_teams tt ON tt.id = tme.team_id
            JOIN tournament_players tp ON tp.id = tme.player_id
            WHERE tme.tournament_id = @TournamentId AND tme.deleted_at IS NULL
            ORDER BY COALESCE(tme.minute, 9999) ASC, tme.created_at ASC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<TournamentMatchEvent>(new CommandDefinition(
            sql,
            new { TournamentId = tournamentId },
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<IReadOnlyList<TournamentSuspension>> GetSuspensionsByTournamentAsync(Guid tournamentId, CancellationToken ct)
    {
        const string sql = @"
            SELECT
                ts.*,
                tt.name AS team_name,
                tp.full_name AS player_name
            FROM tournament_suspensions ts
            JOIN tournament_teams tt ON tt.id = ts.team_id
            JOIN tournament_players tp ON tp.id = ts.player_id
            WHERE ts.tournament_id = @TournamentId AND ts.deleted_at IS NULL
            ORDER BY
                CASE ts.status WHEN 'active' THEN 0 WHEN 'served' THEN 1 ELSE 2 END,
                ts.created_at DESC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<TournamentSuspension>(new CommandDefinition(
            sql,
            new { TournamentId = tournamentId },
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<TournamentSuspension?> GetSuspensionByIdAsync(Guid tournamentId, Guid suspensionId, CancellationToken ct)
    {
        const string sql = @"
            SELECT
                ts.*,
                tt.name AS team_name,
                tp.full_name AS player_name
            FROM tournament_suspensions ts
            JOIN tournament_teams tt ON tt.id = ts.team_id
            JOIN tournament_players tp ON tp.id = ts.player_id
            WHERE ts.tournament_id = @TournamentId
              AND ts.id = @SuspensionId
              AND ts.deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<TournamentSuspension>(new CommandDefinition(
            sql,
            new { TournamentId = tournamentId, SuspensionId = suspensionId },
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<TournamentPayment>> GetPaymentsByTournamentAsync(Guid tournamentId, CancellationToken ct)
    {
        const string sql = @"
            SELECT
                tp.*,
                tt.name AS team_name
            FROM tournament_payments tp
            JOIN tournament_teams tt ON tt.id = tp.team_id
            WHERE tp.tournament_id = @TournamentId
            ORDER BY tp.created_at DESC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<TournamentPayment>(new CommandDefinition(
            sql,
            new { TournamentId = tournamentId },
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<IReadOnlyList<CompatibleCourtRow>> GetCompatibleCourtsAsync(Guid complexId, Guid sportId, CancellationToken ct)
    {
        const string sql = @"
            SELECT
                c.id AS court_id,
                c.name AS court_name,
                c.surface_type,
                c.is_covered,
                cs.duration_minutes AS default_duration_minutes,
                cs.base_price
            FROM courts c
            JOIN courts_sports cs ON cs.court_id = c.id
            WHERE c.complex_id = @ComplexId
              AND cs.sport_id = @SportId
              AND c.is_active = TRUE
              AND c.deleted_at IS NULL
            ORDER BY c.name ASC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<CompatibleCourtRow>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, SportId = sportId },
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<IReadOnlyList<CourtOperatingWindowRow>> GetCourtOperatingWindowsAsync(
        IReadOnlyList<Guid> courtIds,
        Guid sportId,
        CancellationToken ct)
    {
        if (courtIds.Count == 0)
        {
            return Array.Empty<CourtOperatingWindowRow>();
        }

        const string sql = @"
            SELECT
                cs.court_id,
                cs.sport_id,
                cpr.day_of_week,
                cpr.start_time,
                cpr.end_time,
                cpr.duration_minutes
            FROM court_pricing_rules cpr
            JOIN courts_sports cs ON cs.id = cpr.court_sport_id
            WHERE cs.court_id = ANY(@CourtIds)
              AND cs.sport_id = @SportId
            ORDER BY cs.court_id, cpr.day_of_week ASC, cpr.start_time ASC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<CourtOperatingWindowRow>(new CommandDefinition(
            sql,
            new { CourtIds = courtIds.ToArray(), SportId = sportId },
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<IReadOnlyList<ActiveRecurringRuleRow>> GetActiveRecurringRulesForCourtsAsync(
        Guid complexId,
        IReadOnlyList<Guid> courtIds,
        CancellationToken ct)
    {
        if (courtIds.Count == 0)
        {
            return Array.Empty<ActiveRecurringRuleRow>();
        }

        const string sql = @"
            SELECT id, court_id, customer_name, day_of_week, start_time, end_time
            FROM recurring_booking_rules
            WHERE complex_id = @ComplexId
              AND court_id = ANY(@CourtIds)
              AND is_active = TRUE
              AND generation_mode = 'legacy_infinite'
              AND deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<ActiveRecurringRuleRow>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, CourtIds = courtIds.ToArray() },
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<IReadOnlyList<OccupiedBookingSlotRow>> GetOccupiedSlotsAsync(
        Guid complexId,
        IReadOnlyList<Guid> courtIds,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        CancellationToken ct)
    {
        if (courtIds.Count == 0)
        {
            return Array.Empty<OccupiedBookingSlotRow>();
        }

        const string sql = @"
            SELECT id, court_id, start_time_utc, end_time_utc, tournament_match_id
            FROM bookings
            WHERE complex_id = @ComplexId
              AND court_id = ANY(@CourtIds)
              AND start_time_utc < @EndUtc
              AND end_time_utc > @StartUtc
              AND deleted_at IS NULL
              AND status NOT IN ('cancelled', 'expired')
            ORDER BY start_time_utc ASC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<OccupiedBookingSlotRow>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, CourtIds = courtIds.ToArray(), StartUtc = startUtc, EndUtc = endUtc },
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<IReadOnlyList<CatalogTeamSummaryResponse>> SearchCatalogTeamsAsync(
        Guid complexId,
        Guid sportId,
        string? search,
        Guid tournamentId,
        CancellationToken ct)
    {
        const string sql = @"
            SELECT
                tm.id,
                tm.sport_id,
                s.name AS sport_name,
                tm.name,
                tm.default_captain_name,
                tm.default_captain_phone,
                tm.default_captain_email,
                tm.notes,
                (
                    SELECT COUNT(1)::int
                    FROM team_players tp
                    WHERE tp.team_id = tm.id
                      AND tp.is_active = TRUE
                      AND tp.deleted_at IS NULL
                ) AS active_players_count,
                (
                    SELECT COUNT(DISTINCT tt.tournament_id)::int
                    FROM tournament_teams tt
                    WHERE tt.master_team_id = tm.id
                      AND tt.deleted_at IS NULL
                ) AS tournaments_played_count,
                EXISTS (
                    SELECT 1
                    FROM tournament_teams tt
                    WHERE tt.tournament_id = @TournamentId
                      AND tt.master_team_id = tm.id
                      AND tt.deleted_at IS NULL
                      AND tt.status <> 'replaced'
                ) AS already_registered_in_tournament
            FROM teams tm
            JOIN sports s ON s.id = tm.sport_id
            WHERE tm.complex_id = @ComplexId
              AND tm.sport_id = @SportId
              AND tm.is_active = TRUE
              AND tm.deleted_at IS NULL
              AND (
                    @Search IS NULL
                    OR LOWER(tm.name) LIKE LOWER(@SearchPattern)
                    OR LOWER(tm.default_captain_name) LIKE LOWER(@SearchPattern)
                  )
            ORDER BY already_registered_in_tournament ASC, tm.name ASC
            LIMIT 50;";

        var trimmedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var searchPattern = trimmedSearch is null ? null : $"%{trimmedSearch}%";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<CatalogTeamSummaryResponse>(new CommandDefinition(
            sql,
            new
            {
                ComplexId = complexId,
                SportId = sportId,
                TournamentId = tournamentId,
                Search = trimmedSearch,
                SearchPattern = searchPattern
            },
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<MasterTeam?> GetMasterTeamByIdAsync(Guid masterTeamId, Guid complexId, CancellationToken ct)
    {
        const string sql = @"
            SELECT tm.*, s.name AS sport_name
            FROM teams tm
            JOIN sports s ON s.id = tm.sport_id
            WHERE tm.id = @Id
              AND tm.complex_id = @ComplexId
              AND tm.deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<MasterTeam>(new CommandDefinition(
            sql,
            new { Id = masterTeamId, ComplexId = complexId },
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<TeamPlayerMembership>> GetHabitualRosterByMasterTeamIdAsync(
        Guid masterTeamId,
        Guid complexId,
        CancellationToken ct)
    {
        const string sql = @"
            SELECT
                tp.id,
                tp.team_id,
                tp.player_id,
                p.full_name,
                p.document_number,
                p.phone,
                tp.default_jersey_number,
                tp.is_captain,
                tp.is_active,
                tp.joined_at,
                tp.left_at,
                tp.created_at,
                tp.created_by,
                tp.updated_at,
                tp.updated_by
            FROM team_players tp
            JOIN teams tm ON tm.id = tp.team_id
            JOIN players p ON p.id = tp.player_id
            WHERE tp.team_id = @MasterTeamId
              AND tm.complex_id = @ComplexId
              AND tm.deleted_at IS NULL
              AND tp.is_active = TRUE
              AND tp.deleted_at IS NULL
              AND p.is_active = TRUE
              AND p.deleted_at IS NULL
            ORDER BY tp.is_captain DESC, COALESCE(tp.default_jersey_number, 9999) ASC, p.full_name ASC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<TeamPlayerMembership>(new CommandDefinition(
            sql,
            new { MasterTeamId = masterTeamId, ComplexId = complexId },
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<int> GetTournamentsPlayedCountByMasterTeamIdAsync(Guid masterTeamId, CancellationToken ct)
    {
        const string sql = @"
            SELECT COUNT(DISTINCT tournament_id)::int
            FROM tournament_teams
            WHERE master_team_id = @MasterTeamId
              AND deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { MasterTeamId = masterTeamId },
            cancellationToken: ct));
    }

    public async Task<PlayerLookupResponse> LookupPlayerByDniAsync(
        Guid complexId,
        string normalizedDni,
        Guid? tournamentId,
        CancellationToken ct)
    {
        const string findPlayerSql = @"
            SELECT id, complex_id, full_name, document_number, phone, email, is_active, created_at, created_by, updated_at, updated_by
            FROM players
            WHERE complex_id = @ComplexId
              AND UPPER(document_number) = UPPER(@Dni)
              AND deleted_at IS NULL
            LIMIT 1;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var player = await connection.QuerySingleOrDefaultAsync<MasterPlayer>(new CommandDefinition(
            findPlayerSql,
            new { ComplexId = complexId, Dni = normalizedDni },
            cancellationToken: ct));

        if (player is null)
        {
            return new PlayerLookupResponse(
                Found: false,
                PlayerId: null,
                FullName: null,
                DocumentNumber: normalizedDni,
                Phone: null,
                AlreadyInTournament: false,
                RegisteredTeamNameInTournament: null,
                CurrentTeamNames: Array.Empty<string>());
        }

        string? registeredTeamName = null;
        if (tournamentId.HasValue)
        {
            const string inTournamentSql = @"
                SELECT tt.name
                FROM tournament_players tp
                JOIN tournament_teams tt ON tt.id = tp.team_id
                WHERE tp.tournament_id = @TournamentId
                  AND (tp.player_id = @PlayerId OR UPPER(tp.document_number) = UPPER(@Dni))
                  AND tp.deleted_at IS NULL
                  AND tp.is_active = TRUE
                  AND tt.deleted_at IS NULL
                LIMIT 1;";

            registeredTeamName = await connection.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
                inTournamentSql,
                new { TournamentId = tournamentId.Value, PlayerId = player.Id, Dni = normalizedDni },
                cancellationToken: ct));
        }

        const string currentTeamsSql = @"
            SELECT tm.name
            FROM team_players tp
            JOIN teams tm ON tm.id = tp.team_id
            WHERE tp.player_id = @PlayerId
              AND tm.complex_id = @ComplexId
              AND tp.is_active = TRUE
              AND tp.deleted_at IS NULL
              AND tm.is_active = TRUE
              AND tm.deleted_at IS NULL
            ORDER BY tm.name ASC;";

        var teamNames = (await connection.QueryAsync<string>(new CommandDefinition(
            currentTeamsSql,
            new { PlayerId = player.Id, ComplexId = complexId },
            cancellationToken: ct))).AsList();

        return new PlayerLookupResponse(
            Found: true,
            PlayerId: player.Id,
            FullName: player.FullName,
            DocumentNumber: player.DocumentNumber,
            Phone: player.Phone,
            AlreadyInTournament: registeredTeamName is not null,
            RegisteredTeamNameInTournament: registeredTeamName,
            CurrentTeamNames: teamNames);
    }

    public async Task<IReadOnlyList<MasterPlayer>> GetMasterPlayersByIdsAsync(
        Guid complexId,
        IReadOnlyList<Guid> playerIds,
        CancellationToken ct)
    {
        if (playerIds.Count == 0)
        {
            return Array.Empty<MasterPlayer>();
        }

        const string sql = @"
            SELECT id, complex_id, full_name, document_number, phone, email, is_active, created_at, created_by, updated_at, updated_by
            FROM players
            WHERE complex_id = @ComplexId
              AND id = ANY(@Ids)
              AND deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<MasterPlayer>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, Ids = playerIds.ToArray() },
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task CreateTournamentAsync(
        Tournament tournament,
        IReadOnlyList<TournamentStage> stages,
        IReadOnlyList<TournamentGroup> groups,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        try
        {
            const string insertTournamentSql = @"
                INSERT INTO tournaments (
                    id, complex_id, sport_id, name, description, format, scoring_mode, status,
                    start_date, end_date, match_duration_minutes, is_home_and_away, has_third_place_match,
                    group_count, qualifiers_per_group, best_third_places_count, playoff_qualifiers_count,
                    playoff_home_and_away, playoff_advantage_mode, min_players_per_team, max_players_per_team,
                    points_win, points_draw, points_loss, sets_to_win, yellow_cards_for_suspension,
                    reset_yellow_cards_on_playoffs, registration_fee_per_team, match_fee_per_team,
                    fixture_mode, created_at, created_by, updated_at, updated_by
                ) VALUES (
                    @Id, @ComplexId, @SportId, @Name, @Description, @Format, @ScoringMode, @Status,
                    @StartDate, @EndDate, @MatchDurationMinutes, @IsHomeAndAway, @HasThirdPlaceMatch,
                    @GroupCount, @QualifiersPerGroup, @BestThirdPlacesCount, @PlayoffQualifiersCount,
                    @PlayoffHomeAndAway, @PlayoffAdvantageMode, @MinPlayersPerTeam, @MaxPlayersPerTeam,
                    @PointsWin, @PointsDraw, @PointsLoss, @SetsToWin, @YellowCardsForSuspension,
                    @ResetYellowCardsOnPlayoffs, @RegistrationFeePerTeam, @MatchFeePerTeam,
                    @FixtureMode, @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy
                );";

            await connection.ExecuteAsync(new CommandDefinition(insertTournamentSql, tournament, tx, cancellationToken: ct));
            await InsertStagesAndGroupsInternalAsync(connection, tx, stages, groups, ct);
            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task UpdateTournamentAsync(
        Tournament tournament,
        IReadOnlyList<TournamentStage>? rebuiltStages,
        IReadOnlyList<TournamentGroup>? rebuiltGroups,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        try
        {
            const string updateSql = @"
                UPDATE tournaments
                SET name = @Name,
                    description = @Description,
                    format = @Format,
                    start_date = @StartDate,
                    end_date = @EndDate,
                    match_duration_minutes = @MatchDurationMinutes,
                    is_home_and_away = @IsHomeAndAway,
                    has_third_place_match = @HasThirdPlaceMatch,
                    group_count = @GroupCount,
                    qualifiers_per_group = @QualifiersPerGroup,
                    best_third_places_count = @BestThirdPlacesCount,
                    playoff_qualifiers_count = @PlayoffQualifiersCount,
                    playoff_home_and_away = @PlayoffHomeAndAway,
                    playoff_advantage_mode = @PlayoffAdvantageMode,
                    min_players_per_team = @MinPlayersPerTeam,
                    max_players_per_team = @MaxPlayersPerTeam,
                    points_win = @PointsWin,
                    points_draw = @PointsDraw,
                    points_loss = @PointsLoss,
                    sets_to_win = @SetsToWin,
                    yellow_cards_for_suspension = @YellowCardsForSuspension,
                    reset_yellow_cards_on_playoffs = @ResetYellowCardsOnPlayoffs,
                    registration_fee_per_team = @RegistrationFeePerTeam,
                    match_fee_per_team = @MatchFeePerTeam,
                    fixture_mode = @FixtureMode,
                    updated_at = @UpdatedAt,
                    updated_by = @UpdatedBy
                WHERE id = @Id AND complex_id = @ComplexId AND deleted_at IS NULL;";

            await connection.ExecuteAsync(new CommandDefinition(updateSql, tournament, tx, cancellationToken: ct));

            if (rebuiltStages is not null && rebuiltGroups is not null)
            {
                const string detachTeamsSql = @"
                    UPDATE tournament_teams
                    SET group_id = NULL, updated_at = @Now, updated_by = @UserId
                    WHERE tournament_id = @TournamentId AND deleted_at IS NULL;";
                await connection.ExecuteAsync(new CommandDefinition(
                    detachTeamsSql,
                    new { TournamentId = tournament.Id, Now = tournament.UpdatedAt, UserId = tournament.UpdatedBy },
                    tx,
                    cancellationToken: ct));

                await CancelTournamentUnplayedBookingsInternalAsync(connection, tx, tournament.Id, null, "Reconfiguración de formato", tournament.UpdatedBy, tournament.UpdatedAt, ct);

                const string deleteMatchesSql = "DELETE FROM tournament_matches WHERE tournament_id = @TournamentId;";
                const string deleteGroupsSql = "DELETE FROM tournament_groups WHERE tournament_id = @TournamentId;";
                const string deleteStagesSql = "DELETE FROM tournament_stages WHERE tournament_id = @TournamentId;";
                var p = new { TournamentId = tournament.Id };
                await connection.ExecuteAsync(new CommandDefinition(deleteMatchesSql, p, tx, cancellationToken: ct));
                await connection.ExecuteAsync(new CommandDefinition(deleteGroupsSql, p, tx, cancellationToken: ct));
                await connection.ExecuteAsync(new CommandDefinition(deleteStagesSql, p, tx, cancellationToken: ct));

                await InsertStagesAndGroupsInternalAsync(connection, tx, rebuiltStages, rebuiltGroups, ct);
            }

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task CancelTournamentAsync(
        Guid tournamentId,
        Guid complexId,
        string reason,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        try
        {
            await CancelTournamentUnplayedBookingsInternalAsync(connection, tx, tournamentId, null, reason, userId, now, ct);

            const string cancelMatchesSql = @"
                UPDATE tournament_matches
                SET status = 'cancelled',
                    booking_id = NULL,
                    notes = CASE WHEN notes IS NULL THEN @Note ELSE notes || ' | ' || @Note END,
                    updated_at = @Now,
                    updated_by = @UserId
                WHERE tournament_id = @TournamentId
                  AND deleted_at IS NULL
                  AND status IN ('unscheduled', 'scheduled');";

            await connection.ExecuteAsync(new CommandDefinition(
                cancelMatchesSql,
                new { TournamentId = tournamentId, Note = $"Torneo cancelado: {reason}", Now = now, UserId = userId },
                tx,
                cancellationToken: ct));

            const string cancelTournamentSql = @"
                UPDATE tournaments
                SET status = 'cancelled',
                    updated_at = @Now,
                    updated_by = @UserId
                WHERE id = @TournamentId AND complex_id = @ComplexId AND deleted_at IS NULL;";

            await connection.ExecuteAsync(new CommandDefinition(
                cancelTournamentSql,
                new { TournamentId = tournamentId, ComplexId = complexId, Now = now, UserId = userId },
                tx,
                cancellationToken: ct));

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task CreateTeamWithPlayersAsync(
        Guid complexId,
        MasterTeam? newMasterTeam,
        TournamentTeam team,
        IReadOnlyList<TournamentPlayer> players,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        try
        {
            if (newMasterTeam is not null)
            {
                await InsertMasterTeamInternalAsync(connection, tx, newMasterTeam, ct);
                team.MasterTeamId = newMasterTeam.Id;
            }

            foreach (var p in players)
            {
                p.PlayerId = await ResolveOrCreateMasterPlayerInternalAsync(connection, tx, complexId, p, ct);
            }

            // Solo al crear un equipo maestro nuevo se pobla su plantel habitual inicial en team_players.
            // Al reutilizar un equipo existente NO se altera su plantel maestro (Decisión 4).
            if (newMasterTeam is not null && players.Count > 0)
            {
                await InsertInitialTeamMembershipsInternalAsync(connection, tx, newMasterTeam.Id, players, ct);
            }

            await InsertTeamInternalAsync(connection, tx, team, ct);
            await InsertPlayersInternalAsync(connection, tx, players, ct);
            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task UpdateTeamWithPlayersAsync(
        Guid complexId,
        TournamentTeam team,
        IReadOnlyList<TournamentPlayer> toInsert,
        IReadOnlyList<TournamentPlayer> toUpdate,
        IReadOnlyList<Guid> toSoftDeleteIds,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        try
        {
            foreach (var p in toInsert)
            {
                p.PlayerId = await ResolveOrCreateMasterPlayerInternalAsync(connection, tx, complexId, p, ct);
            }

            foreach (var p in toUpdate)
            {
                if (p.PlayerId == Guid.Empty)
                {
                    p.PlayerId = await ResolveOrCreateMasterPlayerInternalAsync(connection, tx, complexId, p, ct);
                }
            }

            const string updateTeamSql = @"
                UPDATE tournament_teams
                SET name = @Name,
                    captain_name = @CaptainName,
                    captain_phone = @CaptainPhone,
                    captain_email = @CaptainEmail,
                    group_id = @GroupId,
                    seed_number = @SeedNumber,
                    registration_fee_override = @RegistrationFeeOverride,
                    notes = @Notes,
                    updated_at = @UpdatedAt,
                    updated_by = @UpdatedBy
                WHERE id = @Id AND tournament_id = @TournamentId AND deleted_at IS NULL;";

            await connection.ExecuteAsync(new CommandDefinition(updateTeamSql, team, tx, cancellationToken: ct));

            if (toSoftDeleteIds.Count > 0)
            {
                const string softDeletePlayersSql = @"
                    UPDATE tournament_players
                    SET is_active = FALSE, deleted_at = @Now, deleted_by = @UserId, updated_at = @Now, updated_by = @UserId
                    WHERE tournament_id = @TournamentId AND team_id = @TeamId AND id = ANY(@Ids) AND deleted_at IS NULL;";

                await connection.ExecuteAsync(new CommandDefinition(
                    softDeletePlayersSql,
                    new { TournamentId = team.TournamentId, TeamId = team.Id, Ids = toSoftDeleteIds.ToArray(), Now = now, UserId = userId },
                    tx,
                    cancellationToken: ct));
            }

            if (toUpdate.Count > 0)
            {
                const string updatePlayerSql = @"
                    UPDATE tournament_players
                    SET player_id = @PlayerId,
                        full_name = @FullName,
                        document_number = @DocumentNumber,
                        phone = @Phone,
                        jersey_number = @JerseyNumber,
                        is_captain = @IsCaptain,
                        is_active = @IsActive,
                        updated_at = @UpdatedAt,
                        updated_by = @UpdatedBy
                    WHERE id = @Id AND tournament_id = @TournamentId AND team_id = @TeamId AND deleted_at IS NULL;";

                await connection.ExecuteAsync(new CommandDefinition(updatePlayerSql, toUpdate, tx, cancellationToken: ct));
            }

            await InsertPlayersInternalAsync(connection, tx, toInsert, ct);
            await SyncFutureBookingLabelsForTeamInternalAsync(connection, tx, team.TournamentId, team.Id, userId, now, ct);

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task ReplaceTeamAsync(
        Guid complexId,
        Guid oldTeamId,
        MasterTeam? newMasterTeam,
        TournamentTeam newTeam,
        IReadOnlyList<TournamentPlayer> newPlayers,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        try
        {
            if (newMasterTeam is not null)
            {
                await InsertMasterTeamInternalAsync(connection, tx, newMasterTeam, ct);
                newTeam.MasterTeamId = newMasterTeam.Id;
            }

            foreach (var player in newPlayers)
            {
                player.PlayerId = await ResolveOrCreateMasterPlayerInternalAsync(connection, tx, complexId, player, ct);
            }

            if (newMasterTeam is not null && newPlayers.Count > 0)
            {
                await InsertInitialTeamMembershipsInternalAsync(connection, tx, newMasterTeam.Id, newPlayers, ct);
            }

            // Desactivar jugadores del equipo saliente para permitir re-inscripción de DNIs en el equipo entrante si aplica.
            const string deactivateOldPlayersSql = @"
                UPDATE tournament_players
                SET is_active = FALSE, updated_at = @Now, updated_by = @UserId
                WHERE tournament_id = @TournamentId AND team_id = @OldTeamId AND deleted_at IS NULL;";

            await connection.ExecuteAsync(new CommandDefinition(
                deactivateOldPlayersSql,
                new { TournamentId = newTeam.TournamentId, OldTeamId = oldTeamId, Now = now, UserId = userId },
                tx,
                cancellationToken: ct));

            // Marcar temporalmente al equipo saliente como 'replaced' antes de insertar para liberar la unicidad de nombre si se repite.
            const string markOldReplacedTempSql = @"
                UPDATE tournament_teams
                SET status = 'replaced', updated_at = @Now, updated_by = @UserId
                WHERE id = @OldTeamId AND tournament_id = @TournamentId AND deleted_at IS NULL;";

            await connection.ExecuteAsync(new CommandDefinition(
                markOldReplacedTempSql,
                new { TournamentId = newTeam.TournamentId, OldTeamId = oldTeamId, Now = now, UserId = userId },
                tx,
                cancellationToken: ct));

            await InsertTeamInternalAsync(connection, tx, newTeam, ct);
            await InsertPlayersInternalAsync(connection, tx, newPlayers, ct);

            const string linkReplacementSql = @"
                UPDATE tournament_teams
                SET replaced_by_team_id = @NewTeamId, updated_at = @Now, updated_by = @UserId
                WHERE id = @OldTeamId AND tournament_id = @TournamentId;";

            await connection.ExecuteAsync(new CommandDefinition(
                linkReplacementSql,
                new { TournamentId = newTeam.TournamentId, OldTeamId = oldTeamId, NewTeamId = newTeam.Id, Now = now, UserId = userId },
                tx,
                cancellationToken: ct));

            // Reasignar partidos futuros (no jugados) al equipo reemplazante heredando sus reservas en bookings.
            const string reassignHomeSql = @"
                UPDATE tournament_matches
                SET home_team_id = @NewTeamId, updated_at = @Now, updated_by = @UserId
                WHERE tournament_id = @TournamentId
                  AND home_team_id = @OldTeamId
                  AND deleted_at IS NULL
                  AND status IN ('unscheduled', 'scheduled');";

            const string reassignAwaySql = @"
                UPDATE tournament_matches
                SET away_team_id = @NewTeamId, updated_at = @Now, updated_by = @UserId
                WHERE tournament_id = @TournamentId
                  AND away_team_id = @OldTeamId
                  AND deleted_at IS NULL
                  AND status IN ('unscheduled', 'scheduled');";

            var p = new { TournamentId = newTeam.TournamentId, OldTeamId = oldTeamId, NewTeamId = newTeam.Id, Now = now, UserId = userId };
            await connection.ExecuteAsync(new CommandDefinition(reassignHomeSql, p, tx, cancellationToken: ct));
            await connection.ExecuteAsync(new CommandDefinition(reassignAwaySql, p, tx, cancellationToken: ct));

            await SyncFutureBookingLabelsForTeamInternalAsync(connection, tx, newTeam.TournamentId, newTeam.Id, userId, now, ct);

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task WithdrawTeamAsync(
        Guid tournamentId,
        Guid teamId,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        try
        {
            await CancelTournamentUnplayedBookingsInternalAsync(connection, tx, tournamentId, teamId, "Baja de equipo del torneo", userId, now, ct);

            const string cancelMatchesSql = @"
                UPDATE tournament_matches
                SET status = 'cancelled',
                    booking_id = NULL,
                    notes = CASE WHEN notes IS NULL THEN 'Cancelado por baja de equipo' ELSE notes || ' | Cancelado por baja de equipo' END,
                    updated_at = @Now,
                    updated_by = @UserId
                WHERE tournament_id = @TournamentId
                  AND (home_team_id = @TeamId OR away_team_id = @TeamId)
                  AND deleted_at IS NULL
                  AND status IN ('unscheduled', 'scheduled');";

            await connection.ExecuteAsync(new CommandDefinition(
                cancelMatchesSql,
                new { TournamentId = tournamentId, TeamId = teamId, Now = now, UserId = userId },
                tx,
                cancellationToken: ct));

            const string withdrawSql = @"
                UPDATE tournament_teams
                SET status = 'withdrawn', updated_at = @Now, updated_by = @UserId
                WHERE id = @TeamId AND tournament_id = @TournamentId AND deleted_at IS NULL;";

            await connection.ExecuteAsync(new CommandDefinition(
                withdrawSql,
                new { TournamentId = tournamentId, TeamId = teamId, Now = now, UserId = userId },
                tx,
                cancellationToken: ct));

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task SaveGeneratedFixtureAsync(
        Guid tournamentId,
        string newTournamentStatus,
        IReadOnlyDictionary<Guid, Guid?> teamGroupAssignments,
        IReadOnlyList<Guid> stageIdsToClearMatches,
        IReadOnlyList<TournamentMatch> newMatches,
        Guid activeStageId,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        try
        {
            if (teamGroupAssignments.Count > 0)
            {
                const string assignGroupSql = @"
                    UPDATE tournament_teams
                    SET group_id = @GroupId, updated_at = @Now, updated_by = @UserId
                    WHERE id = @TeamId AND tournament_id = @TournamentId AND deleted_at IS NULL;";

                var batch = teamGroupAssignments.Select(kvp => new
                {
                    TournamentId = tournamentId,
                    TeamId = kvp.Key,
                    GroupId = kvp.Value,
                    Now = now,
                    UserId = userId
                }).ToList();

                await connection.ExecuteAsync(new CommandDefinition(assignGroupSql, batch, tx, cancellationToken: ct));
            }

            if (stageIdsToClearMatches.Count > 0)
            {
                const string cancelStageBookingsSql = @"
                    UPDATE bookings
                    SET status = 'cancelled',
                        notes = CASE WHEN notes IS NULL THEN 'Regeneración de fixture' ELSE notes || ' | Regeneración de fixture' END,
                        updated_at = @Now,
                        updated_by = @UserId
                    WHERE tournament_match_id IN (
                        SELECT id FROM tournament_matches
                        WHERE tournament_id = @TournamentId AND stage_id = ANY(@StageIds)
                    )
                    AND deleted_at IS NULL
                    AND status NOT IN ('cancelled', 'expired');";

                await connection.ExecuteAsync(new CommandDefinition(
                    cancelStageBookingsSql,
                    new { TournamentId = tournamentId, StageIds = stageIdsToClearMatches.ToArray(), Now = now, UserId = userId },
                    tx,
                    cancellationToken: ct));

                const string clearLinksSql = @"
                    UPDATE tournament_matches
                    SET next_match_id = NULL, loser_next_match_id = NULL, booking_id = NULL
                    WHERE tournament_id = @TournamentId AND stage_id = ANY(@StageIds);";

                await connection.ExecuteAsync(new CommandDefinition(
                    clearLinksSql,
                    new { TournamentId = tournamentId, StageIds = stageIdsToClearMatches.ToArray() },
                    tx,
                    cancellationToken: ct));

                const string deleteMatchesSql = @"
                    DELETE FROM tournament_matches
                    WHERE tournament_id = @TournamentId AND stage_id = ANY(@StageIds);";

                await connection.ExecuteAsync(new CommandDefinition(
                    deleteMatchesSql,
                    new { TournamentId = tournamentId, StageIds = stageIdsToClearMatches.ToArray() },
                    tx,
                    cancellationToken: ct));
            }

            await InsertMatchesInternalAsync(connection, tx, newMatches, ct);

            const string activateStageSql = @"
                UPDATE tournament_stages
                SET status = 'in_progress', updated_at = @Now, updated_by = @UserId
                WHERE id = @StageId AND tournament_id = @TournamentId;";

            await connection.ExecuteAsync(new CommandDefinition(
                activateStageSql,
                new { StageId = activeStageId, TournamentId = tournamentId, Now = now, UserId = userId },
                tx,
                cancellationToken: ct));

            const string updateTournamentStatusSql = @"
                UPDATE tournaments
                SET status = @Status, updated_at = @Now, updated_by = @UserId
                WHERE id = @TournamentId;";

            await connection.ExecuteAsync(new CommandDefinition(
                updateTournamentStatusSql,
                new { Status = newTournamentStatus, TournamentId = tournamentId, Now = now, UserId = userId },
                tx,
                cancellationToken: ct));

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task UpsertManualMatchAsync(
        TournamentMatch match,
        bool isInsert,
        Guid tournamentId,
        Guid stageId,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        try
        {
            if (isInsert)
            {
                await InsertMatchesInternalAsync(connection, tx, [match], ct);
            }
            else
            {
                const string updateSql = @"
                    UPDATE tournament_matches
                    SET group_id = @GroupId,
                        round_number = @RoundNumber,
                        round_label = @RoundLabel,
                        leg_number = @LegNumber,
                        home_team_id = @HomeTeamId,
                        away_team_id = @AwayTeamId,
                        updated_at = @UpdatedAt,
                        updated_by = @UpdatedBy
                    WHERE id = @Id AND tournament_id = @TournamentId AND deleted_at IS NULL;";

                await connection.ExecuteAsync(new CommandDefinition(updateSql, match, tx, cancellationToken: ct));

                if (match.HomeTeamId.HasValue)
                {
                    await SyncFutureBookingLabelsForTeamInternalAsync(connection, tx, tournamentId, match.HomeTeamId.Value, userId, now, ct);
                }
            }

            const string ensureInProgressSql = @"
                UPDATE tournament_stages
                SET status = CASE WHEN status = 'pending' THEN 'in_progress' ELSE status END,
                    updated_at = @Now, updated_by = @UserId
                WHERE id = @StageId;

                UPDATE tournaments
                SET status = CASE WHEN status = 'draft' THEN 'in_progress' ELSE status END,
                    updated_at = @Now, updated_by = @UserId
                WHERE id = @TournamentId;";

            await connection.ExecuteAsync(new CommandDefinition(
                ensureInProgressSql,
                new { StageId = stageId, TournamentId = tournamentId, Now = now, UserId = userId },
                tx,
                cancellationToken: ct));

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task DeleteManualMatchAsync(
        Guid tournamentId,
        Guid matchId,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        try
        {
            const string cancelBookingSql = @"
                UPDATE bookings
                SET status = 'cancelled', updated_at = @Now, updated_by = @UserId
                WHERE tournament_match_id = @MatchId
                  AND deleted_at IS NULL
                  AND status NOT IN ('cancelled', 'expired');";

            await connection.ExecuteAsync(new CommandDefinition(
                cancelBookingSql,
                new { MatchId = matchId, Now = now, UserId = userId },
                tx,
                cancellationToken: ct));

            const string softDeleteMatchSql = @"
                UPDATE tournament_matches
                SET booking_id = NULL, deleted_at = @Now, deleted_by = @UserId, updated_at = @Now, updated_by = @UserId
                WHERE id = @MatchId AND tournament_id = @TournamentId AND deleted_at IS NULL;";

            await connection.ExecuteAsync(new CommandDefinition(
                softDeleteMatchSql,
                new { MatchId = matchId, TournamentId = tournamentId, Now = now, UserId = userId },
                tx,
                cancellationToken: ct));

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task SavePlayoffBracketAsync(
        Guid tournamentId,
        Guid regularStageId,
        Guid playoffStageId,
        IReadOnlyList<TournamentMatch> bracketMatches,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        try
        {
            const string cancelExistingBookingsSql = @"
                UPDATE bookings
                SET status = 'cancelled', updated_at = @Now, updated_by = @UserId
                WHERE tournament_match_id IN (
                    SELECT id FROM tournament_matches WHERE tournament_id = @TournamentId AND stage_id = @PlayoffStageId
                )
                AND deleted_at IS NULL
                AND status NOT IN ('cancelled', 'expired');";

            await connection.ExecuteAsync(new CommandDefinition(
                cancelExistingBookingsSql,
                new { TournamentId = tournamentId, PlayoffStageId = playoffStageId, Now = now, UserId = userId },
                tx,
                cancellationToken: ct));

            const string clearLinksSql = @"
                UPDATE tournament_matches
                SET next_match_id = NULL, loser_next_match_id = NULL, booking_id = NULL
                WHERE tournament_id = @TournamentId AND stage_id = @PlayoffStageId;";

            await connection.ExecuteAsync(new CommandDefinition(
                clearLinksSql,
                new { TournamentId = tournamentId, PlayoffStageId = playoffStageId },
                tx,
                cancellationToken: ct));

            const string deleteExistingSql = @"
                DELETE FROM tournament_matches
                WHERE tournament_id = @TournamentId AND stage_id = @PlayoffStageId;";

            await connection.ExecuteAsync(new CommandDefinition(
                deleteExistingSql,
                new { TournamentId = tournamentId, PlayoffStageId = playoffStageId },
                tx,
                cancellationToken: ct));

            await InsertMatchesInternalAsync(connection, tx, bracketMatches, ct);

            const string updateStagesSql = @"
                UPDATE tournament_stages
                SET status = 'completed', updated_at = @Now, updated_by = @UserId
                WHERE id = @RegularStageId AND tournament_id = @TournamentId;

                UPDATE tournament_stages
                SET status = 'in_progress', updated_at = @Now, updated_by = @UserId
                WHERE id = @PlayoffStageId AND tournament_id = @TournamentId;";

            await connection.ExecuteAsync(new CommandDefinition(
                updateStagesSql,
                new { RegularStageId = regularStageId, PlayoffStageId = playoffStageId, TournamentId = tournamentId, Now = now, UserId = userId },
                tx,
                cancellationToken: ct));

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<MatchScheduleWriteResult> ScheduleMatchAsync(
        Guid complexId,
        Guid tournamentId,
        Guid matchId,
        Guid sportId,
        Guid? existingBookingId,
        Guid courtId,
        DateTimeOffset startTimeUtc,
        DateTimeOffset endTimeUtc,
        int? durationMinutesOverride,
        decimal? matchFeePerTeamOverride,
        decimal bookingTotalPrice,
        decimal bookingPaidAmount,
        string customerName,
        string customerPhone,
        string notes,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        try
        {
            var courtsToLock = new List<Guid> { courtId };

            if (existingBookingId.HasValue)
            {
                const string existingCourtSql = @"
                    SELECT court_id FROM bookings
                    WHERE id = @BookingId AND complex_id = @ComplexId AND deleted_at IS NULL;";

                var existingCourtId = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
                    existingCourtSql,
                    new { BookingId = existingBookingId.Value, ComplexId = complexId },
                    tx,
                    cancellationToken: ct));

                if (existingCourtId.HasValue && existingCourtId.Value != courtId)
                {
                    courtsToLock.Add(existingCourtId.Value);
                }
            }

            var orderedCourtIds = courtsToLock.Distinct().OrderBy(id => id).ToArray();

            const string lockCourtsSql = @"
                SELECT id FROM courts
                WHERE id = ANY(@CourtIds) AND complex_id = @ComplexId AND is_active = TRUE AND deleted_at IS NULL
                ORDER BY id
                FOR UPDATE;";

            var lockedCourts = (await connection.QueryAsync<Guid>(new CommandDefinition(
                lockCourtsSql,
                new { CourtIds = orderedCourtIds, ComplexId = complexId },
                tx,
                cancellationToken: ct))).AsList();

            if (!lockedCourts.Contains(courtId))
            {
                await tx.RollbackAsync(ct);
                return new MatchScheduleWriteResult(
                    MatchScheduleWriteStatus.CourtNotFound,
                    "La cancha seleccionada no existe o no se encuentra activa en el complejo.");
            }

            const string checkSportSql = @"
                SELECT EXISTS (
                    SELECT 1 FROM courts_sports
                    WHERE court_id = @CourtId AND sport_id = @SportId
                );";

            var hasSport = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
                checkSportSql,
                new { CourtId = courtId, SportId = sportId },
                tx,
                cancellationToken: ct));

            if (!hasSport)
            {
                await tx.RollbackAsync(ct);
                return new MatchScheduleWriteResult(
                    MatchScheduleWriteStatus.SportNotAvailableOnCourt,
                    "La cancha seleccionada no admite el deporte configurado para este torneo.");
            }

            const string rulesSql = @"
                SELECT cs.court_id, cs.sport_id, cpr.day_of_week, cpr.start_time, cpr.end_time, cpr.duration_minutes
                FROM court_pricing_rules cpr
                JOIN courts_sports cs ON cs.id = cpr.court_sport_id
                WHERE cs.court_id = @CourtId AND cs.sport_id = @SportId;";

            var operatingRules = (await connection.QueryAsync<CourtOperatingWindowRow>(new CommandDefinition(
                rulesSql,
                new { CourtId = courtId, SportId = sportId },
                tx,
                cancellationToken: ct))).AsList();

            const string recurringSql = @"
                SELECT id, court_id, customer_name, day_of_week, start_time, end_time
                FROM recurring_booking_rules
                WHERE complex_id = @ComplexId
                  AND court_id = @CourtId
                  AND is_active = TRUE
                  AND generation_mode = 'legacy_infinite'
                  AND deleted_at IS NULL;";

            var recurringRules = (await connection.QueryAsync<ActiveRecurringRuleRow>(new CommandDefinition(
                recurringSql,
                new { ComplexId = complexId, CourtId = courtId },
                tx,
                cancellationToken: ct))).AsList();

            var scheduleError = ValidateSlotAgainstRules(startTimeUtc, endTimeUtc, operatingRules, recurringRules);
            if (scheduleError is not null)
            {
                await tx.RollbackAsync(ct);
                return scheduleError;
            }

            var bookingStatus = bookingTotalPrice <= 0m || bookingPaidAmount >= bookingTotalPrice || bookingPaidAmount > 0m
                ? "confirmed"
                : "pending";

            Guid finalBookingId;
            if (existingBookingId.HasValue)
            {
                finalBookingId = existingBookingId.Value;
                const string updateBookingSql = @"
                    UPDATE bookings
                    SET court_id = @CourtId,
                        start_time_utc = @StartTimeUtc,
                        end_time_utc = @EndTimeUtc,
                        total_price = @TotalPrice,
                        deposit_amount = @DepositAmount,
                        status = @Status,
                        customer_name = @CustomerName,
                        customer_phone = @CustomerPhone,
                        notes = @Notes,
                        updated_at = @Now,
                        updated_by = @UserId
                    WHERE id = @BookingId AND complex_id = @ComplexId AND deleted_at IS NULL;";

                await connection.ExecuteAsync(new CommandDefinition(
                    updateBookingSql,
                    new
                    {
                        BookingId = finalBookingId,
                        ComplexId = complexId,
                        CourtId = courtId,
                        StartTimeUtc = startTimeUtc,
                        EndTimeUtc = endTimeUtc,
                        TotalPrice = bookingTotalPrice,
                        DepositAmount = Math.Max(0m, bookingPaidAmount),
                        Status = bookingStatus,
                        CustomerName = customerName,
                        CustomerPhone = customerPhone,
                        Notes = notes,
                        Now = now,
                        UserId = userId
                    },
                    tx,
                    cancellationToken: ct));
            }
            else
            {
                finalBookingId = Guid.NewGuid();
                const string insertBookingSql = @"
                    INSERT INTO bookings (
                        id, complex_id, court_id, sport_id, customer_id, customer_name, customer_phone,
                        customer_email, start_time_utc, end_time_utc, total_price, deposit_amount,
                        status, is_recurring, tournament_match_id, notes,
                        created_at, created_by, updated_at, updated_by
                    ) VALUES (
                        @Id, @ComplexId, @CourtId, @SportId, NULL, @CustomerName, @CustomerPhone,
                        NULL, @StartTimeUtc, @EndTimeUtc, @TotalPrice, @DepositAmount,
                        @Status, FALSE, @MatchId, @Notes,
                        @Now, @UserId, @Now, @UserId
                    );";

                await connection.ExecuteAsync(new CommandDefinition(
                    insertBookingSql,
                    new
                    {
                        Id = finalBookingId,
                        ComplexId = complexId,
                        CourtId = courtId,
                        SportId = sportId,
                        CustomerName = customerName,
                        CustomerPhone = customerPhone,
                        StartTimeUtc = startTimeUtc,
                        EndTimeUtc = endTimeUtc,
                        TotalPrice = bookingTotalPrice,
                        DepositAmount = Math.Max(0m, bookingPaidAmount),
                        Status = bookingStatus,
                        MatchId = matchId,
                        Notes = notes,
                        Now = now,
                        UserId = userId
                    },
                    tx,
                    cancellationToken: ct));
            }

            const string updateMatchSql = @"
                UPDATE tournament_matches
                SET booking_id = @BookingId,
                    status = 'scheduled',
                    duration_minutes = @DurationMinutesOverride,
                    match_fee_per_team_override = @MatchFeePerTeamOverride,
                    updated_at = @Now,
                    updated_by = @UserId
                WHERE id = @MatchId AND tournament_id = @TournamentId AND deleted_at IS NULL;";

            await connection.ExecuteAsync(new CommandDefinition(
                updateMatchSql,
                new
                {
                    BookingId = finalBookingId,
                    DurationMinutesOverride = durationMinutesOverride,
                    MatchFeePerTeamOverride = matchFeePerTeamOverride,
                    MatchId = matchId,
                    TournamentId = tournamentId,
                    Now = now,
                    UserId = userId
                },
                tx,
                cancellationToken: ct));

            await tx.CommitAsync(ct);
            return new MatchScheduleWriteResult(MatchScheduleWriteStatus.Success, null, finalBookingId);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<bool> UnscheduleMatchAsync(
        Guid complexId,
        Guid tournamentId,
        Guid matchId,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        try
        {
            const string cancelBookingSql = @"
                UPDATE bookings
                SET status = 'cancelled',
                    notes = CASE WHEN notes IS NULL THEN 'Desasignado desde fixture de torneo' ELSE notes || ' | Desasignado desde fixture de torneo' END,
                    updated_at = @Now,
                    updated_by = @UserId
                WHERE complex_id = @ComplexId
                  AND tournament_match_id = @MatchId
                  AND deleted_at IS NULL
                  AND status NOT IN ('cancelled', 'expired');";

            await connection.ExecuteAsync(new CommandDefinition(
                cancelBookingSql,
                new { ComplexId = complexId, MatchId = matchId, Now = now, UserId = userId },
                tx,
                cancellationToken: ct));

            const string updateMatchSql = @"
                UPDATE tournament_matches
                SET booking_id = NULL,
                    status = 'unscheduled',
                    updated_at = @Now,
                    updated_by = @UserId
                WHERE id = @MatchId
                  AND tournament_id = @TournamentId
                  AND deleted_at IS NULL
                  AND status = 'scheduled';";

            var affected = await connection.ExecuteAsync(new CommandDefinition(
                updateMatchSql,
                new { MatchId = matchId, TournamentId = tournamentId, Now = now, UserId = userId },
                tx,
                cancellationToken: ct));

            await tx.CommitAsync(ct);
            return affected > 0;
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task SaveMatchResultAndSyncAsync(
        TournamentMatch updatedMatch,
        IReadOnlyList<TournamentMatchSet> sets,
        IReadOnlyList<TournamentMatchEvent> events,
        IReadOnlyList<TournamentMatch> propagatedMatches,
        IReadOnlyList<TournamentSuspension> autoSuspensionsToInsert,
        IReadOnlyList<TournamentSuspension> suspensionsToUpdate,
        IReadOnlyList<Guid> autoSuspensionIdsToSoftDelete,
        Guid? completedStageId,
        bool markTournamentCompleted,
        Guid? championTeamId,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        try
        {
            const string updateMatchSql = @"
                UPDATE tournament_matches
                SET status = @Status,
                    home_score = @HomeScore,
                    away_score = @AwayScore,
                    home_penalty_score = @HomePenaltyScore,
                    away_penalty_score = @AwayPenaltyScore,
                    winner_team_id = @WinnerTeamId,
                    walkover_winner_side = @WalkoverWinnerSide,
                    notes = @Notes,
                    completed_at_utc = @CompletedAtUtc,
                    updated_at = @UpdatedAt,
                    updated_by = @UpdatedBy
                WHERE id = @Id AND tournament_id = @TournamentId AND deleted_at IS NULL;";

            await connection.ExecuteAsync(new CommandDefinition(updateMatchSql, updatedMatch, tx, cancellationToken: ct));

            if (updatedMatch.BookingId.HasValue)
            {
                const string completeBookingSql = @"
                    UPDATE bookings
                    SET status = 'completed', updated_at = @Now, updated_by = @UserId
                    WHERE id = @BookingId AND deleted_at IS NULL AND status NOT IN ('cancelled', 'expired');";

                await connection.ExecuteAsync(new CommandDefinition(
                    completeBookingSql,
                    new { BookingId = updatedMatch.BookingId.Value, Now = now, UserId = userId },
                    tx,
                    cancellationToken: ct));
            }

            const string deleteSetsSql = "DELETE FROM tournament_match_sets WHERE match_id = @MatchId;";
            await connection.ExecuteAsync(new CommandDefinition(deleteSetsSql, new { MatchId = updatedMatch.Id }, tx, cancellationToken: ct));

            if (sets.Count > 0)
            {
                const string insertSetSql = @"
                    INSERT INTO tournament_match_sets (id, match_id, set_number, home_games, away_games, home_tiebreak_points, away_tiebreak_points, created_at)
                    VALUES (@Id, @MatchId, @SetNumber, @HomeGames, @AwayGames, @HomeTiebreakPoints, @AwayTiebreakPoints, @CreatedAt);";

                await connection.ExecuteAsync(new CommandDefinition(insertSetSql, sets, tx, cancellationToken: ct));
            }

            const string softDeleteEventsSql = @"
                UPDATE tournament_match_events
                SET deleted_at = @Now, deleted_by = @UserId
                WHERE match_id = @MatchId AND deleted_at IS NULL;";

            await connection.ExecuteAsync(new CommandDefinition(
                softDeleteEventsSql,
                new { MatchId = updatedMatch.Id, Now = now, UserId = userId },
                tx,
                cancellationToken: ct));

            if (events.Count > 0)
            {
                const string insertEventSql = @"
                    INSERT INTO tournament_match_events (id, tournament_id, match_id, team_id, player_id, event_type, quantity, minute, notes, created_at, created_by)
                    VALUES (@Id, @TournamentId, @MatchId, @TeamId, @PlayerId, @EventType, @Quantity, @Minute, @Notes, @CreatedAt, @CreatedBy);";

                await connection.ExecuteAsync(new CommandDefinition(insertEventSql, events, tx, cancellationToken: ct));
            }

            if (propagatedMatches.Count > 0)
            {
                const string updatePropSql = @"
                    UPDATE tournament_matches
                    SET home_team_id = @HomeTeamId,
                        away_team_id = @AwayTeamId,
                        home_seed = @HomeSeed,
                        away_seed = @AwaySeed,
                        updated_at = @UpdatedAt,
                        updated_by = @UpdatedBy
                    WHERE id = @Id AND tournament_id = @TournamentId;";

                await connection.ExecuteAsync(new CommandDefinition(updatePropSql, propagatedMatches, tx, cancellationToken: ct));

                const string syncPropBookingSql = @"
                    UPDATE bookings b
                    SET customer_name = LEFT(COALESCE(ht.name, tm.home_placeholder, 'A definir') || ' vs ' || COALESCE(at_team.name, tm.away_placeholder, 'A definir'), 150),
                        customer_phone = COALESCE(ht.captain_phone, at_team.captain_phone, b.customer_phone),
                        updated_at = @Now,
                        updated_by = @UserId
                    FROM tournament_matches tm
                    LEFT JOIN tournament_teams ht ON ht.id = tm.home_team_id
                    LEFT JOIN tournament_teams at_team ON at_team.id = tm.away_team_id
                    WHERE b.id = tm.booking_id
                      AND tm.id = ANY(@MatchIds)
                      AND tm.status = 'scheduled'
                      AND b.deleted_at IS NULL
                      AND b.status NOT IN ('cancelled', 'expired', 'completed');";

                await connection.ExecuteAsync(new CommandDefinition(
                    syncPropBookingSql,
                    new { MatchIds = propagatedMatches.Select(m => m.Id).ToArray(), Now = now, UserId = userId },
                    tx,
                    cancellationToken: ct));
            }

            if (autoSuspensionIdsToSoftDelete.Count > 0)
            {
                const string deleteSuspSql = @"
                    UPDATE tournament_suspensions
                    SET deleted_at = @Now, deleted_by = @UserId, updated_at = @Now, updated_by = @UserId
                    WHERE tournament_id = @TournamentId AND id = ANY(@Ids) AND deleted_at IS NULL;";

                await connection.ExecuteAsync(new CommandDefinition(
                    deleteSuspSql,
                    new { TournamentId = updatedMatch.TournamentId, Ids = autoSuspensionIdsToSoftDelete.ToArray(), Now = now, UserId = userId },
                    tx,
                    cancellationToken: ct));
            }

            if (autoSuspensionsToInsert.Count > 0)
            {
                const string insertSuspSql = @"
                    INSERT INTO tournament_suspensions (
                        id, tournament_id, stage_id, team_id, player_id, source_match_id,
                        reason, matches_total, matches_served, status, is_manual_override,
                        notes, created_at, created_by, updated_at, updated_by
                    ) VALUES (
                        @Id, @TournamentId, @StageId, @TeamId, @PlayerId, @SourceMatchId,
                        @Reason, @MatchesTotal, @MatchesServed, @Status, @IsManualOverride,
                        @Notes, @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy
                    );";

                await connection.ExecuteAsync(new CommandDefinition(insertSuspSql, autoSuspensionsToInsert, tx, cancellationToken: ct));
            }

            if (suspensionsToUpdate.Count > 0)
            {
                const string updateSuspSql = @"
                    UPDATE tournament_suspensions
                    SET matches_served = @MatchesServed,
                        status = @Status,
                        updated_at = @UpdatedAt,
                        updated_by = @UpdatedBy
                    WHERE id = @Id AND tournament_id = @TournamentId;";

                await connection.ExecuteAsync(new CommandDefinition(updateSuspSql, suspensionsToUpdate, tx, cancellationToken: ct));
            }

            if (completedStageId.HasValue)
            {
                const string completeStageSql = @"
                    UPDATE tournament_stages
                    SET status = 'completed', updated_at = @Now, updated_by = @UserId
                    WHERE id = @StageId AND tournament_id = @TournamentId;";

                await connection.ExecuteAsync(new CommandDefinition(
                    completeStageSql,
                    new { StageId = completedStageId.Value, TournamentId = updatedMatch.TournamentId, Now = now, UserId = userId },
                    tx,
                    cancellationToken: ct));
            }

            if (markTournamentCompleted)
            {
                const string completeTournamentSql = @"
                    UPDATE tournaments
                    SET status = 'completed', champion_team_id = @ChampionTeamId, updated_at = @Now, updated_by = @UserId
                    WHERE id = @TournamentId;";

                await connection.ExecuteAsync(new CommandDefinition(
                    completeTournamentSql,
                    new { TournamentId = updatedMatch.TournamentId, ChampionTeamId = championTeamId, Now = now, UserId = userId },
                    tx,
                    cancellationToken: ct));
            }

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task UpdateSuspensionAsync(
        TournamentSuspension suspension,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        const string sql = @"
            UPDATE tournament_suspensions
            SET matches_total = @MatchesTotal,
                status = @Status,
                is_manual_override = TRUE,
                notes = @Notes,
                updated_at = @Now,
                updated_by = @UserId
            WHERE id = @Id AND tournament_id = @TournamentId AND deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                suspension.Id,
                suspension.TournamentId,
                suspension.MatchesTotal,
                suspension.Status,
                suspension.Notes,
                Now = now,
                UserId = userId
            },
            cancellationToken: ct));
    }

    public async Task RecordPaymentAndSyncBookingAsync(
        TournamentPayment payment,
        Guid? bookingIdToSync,
        decimal updatedBookingPaidAmount,
        decimal bookingTotalPrice,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        try
        {
            const string insertPaymentSql = @"
                INSERT INTO tournament_payments (
                    id, tournament_id, team_id, match_id, charge_concept,
                    payment_type, payment_method, amount, receipt_url, notes,
                    created_at, created_by
                ) VALUES (
                    @Id, @TournamentId, @TeamId, @MatchId, @ChargeConcept,
                    @PaymentType, @PaymentMethod, @Amount, @ReceiptUrl, @Notes,
                    @CreatedAt, @CreatedBy
                );";

            await connection.ExecuteAsync(new CommandDefinition(insertPaymentSql, payment, tx, cancellationToken: ct));

            if (bookingIdToSync.HasValue)
            {
                var safeDeposit = Math.Max(0m, updatedBookingPaidAmount);
                const string syncBookingSql = @"
                    UPDATE bookings
                    SET deposit_amount = @DepositAmount,
                        status = CASE
                            WHEN status IN ('completed', 'cancelled', 'expired') THEN status
                            WHEN @TotalPrice <= 0 OR @DepositAmount > 0 THEN 'confirmed'
                            ELSE 'pending'
                        END,
                        updated_at = @Now,
                        updated_by = @UserId
                    WHERE id = @BookingId AND deleted_at IS NULL;";

                await connection.ExecuteAsync(new CommandDefinition(
                    syncBookingSql,
                    new
                    {
                        BookingId = bookingIdToSync.Value,
                        DepositAmount = safeDeposit,
                        TotalPrice = bookingTotalPrice,
                        Now = now,
                        UserId = userId
                    },
                    tx,
                    cancellationToken: ct));
            }

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public static MatchScheduleWriteResult? ValidateSlotAgainstRules(
        DateTimeOffset startTimeUtc,
        DateTimeOffset endTimeUtc,
        IReadOnlyList<CourtOperatingWindowRow> operatingRules,
        IReadOnlyList<ActiveRecurringRuleRow> recurringRules)
    {
        var slices = ComplexTimeHelper.SplitIntoComplexLocalDaySlices(startTimeUtc, endTimeUtc);
        if (slices.Count == 0)
        {
            return new MatchScheduleWriteResult(
                MatchScheduleWriteStatus.OutsideOperatingHours,
                "El rango horario solicitado es inválido.");
        }

        if (slices.Count > 1)
        {
            for (var i = 0; i < slices.Count - 1; i++)
            {
                if (slices[i].SliceEnd != ComplexTimeHelper.EndOfDayTimeSpan ||
                    slices[i + 1].SliceStart != TimeSpan.Zero)
                {
                    return new MatchScheduleWriteResult(
                        MatchScheduleWriteStatus.OutsideOperatingHours,
                        "El partido que cruza medianoche debe mantener continuidad operativa entre las 24:00 y las 00:00.");
                }
            }
        }

        if (operatingRules.Count == 0)
        {
            return new MatchScheduleWriteResult(
                MatchScheduleWriteStatus.OutsideOperatingHours,
                "La cancha seleccionada no tiene horarios operativos configurados para este deporte.");
        }

        foreach (var slice in slices)
        {
            var dayIntervals = ProjectOperatingRulesOntoLocalDay(operatingRules, slice.DayOfWeek);

            if (!ComplexTimeHelper.IsSliceCoveredByContinuousIntervals(slice.SliceStart, slice.SliceEnd, dayIntervals))
            {
                var dayName = ComplexTimeHelper.GetDayOfWeekName(slice.DayOfWeek);
                return new MatchScheduleWriteResult(
                    MatchScheduleWriteStatus.OutsideOperatingHours,
                    $"El horario solicitado el día {dayName} queda fuera de las franjas operativas configuradas para esta cancha y deporte.");
            }

            foreach (var rule in recurringRules)
            {
                var projectedIntervals = ComplexTimeHelper.ProjectRecurringRuleOntoLocalDay(
                    rule.DayOfWeek,
                    rule.StartTime.ToTimeSpan(),
                    rule.EndTime.ToTimeSpan(),
                    slice.DayOfWeek);

                foreach (var projected in projectedIntervals)
                {
                    if (slice.SliceStart < projected.End && slice.SliceEnd > projected.Start)
                    {
                        var dayName = ComplexTimeHelper.GetDayOfWeekName(slice.DayOfWeek);
                        return new MatchScheduleWriteResult(
                            MatchScheduleWriteStatus.RecurringRuleConflict,
                            $"El horario el día {dayName} se superpone con el turno fijo de {rule.CustomerName}.");
                    }
                }
            }
        }

        return null;
    }

    private static IEnumerable<(TimeSpan Start, TimeSpan End)> ProjectOperatingRulesOntoLocalDay(
        IReadOnlyList<CourtOperatingWindowRow> operatingRules,
        int targetDayOfWeek)
    {
        var previousDayOfWeek = (targetDayOfWeek + 6) % 7;

        foreach (var rule in operatingRules)
        {
            var start = rule.StartTime.ToTimeSpan();
            var end = rule.EndTime == TimeOnly.MinValue
                ? ComplexTimeHelper.EndOfDayTimeSpan
                : rule.EndTime.ToTimeSpan();

            if (rule.DayOfWeek == targetDayOfWeek)
            {
                if (end > start)
                {
                    yield return (start, end);
                }
                else if (end < start)
                {
                    // Regla que cruza medianoche: cubre desde start hasta las 24:00 del día actual.
                    yield return (start, ComplexTimeHelper.EndOfDayTimeSpan);
                }
            }
            else if (rule.DayOfWeek == previousDayOfWeek && end < start && end > TimeSpan.Zero)
            {
                // Continuación de regla nocturna del día anterior: cubre desde las 00:00 hasta end.
                yield return (TimeSpan.Zero, end);
            }
        }
    }

    private static async Task InsertStagesAndGroupsInternalAsync(
        DbConnection connection,
        DbTransaction tx,
        IReadOnlyList<TournamentStage> stages,
        IReadOnlyList<TournamentGroup> groups,
        CancellationToken ct)
    {
        if (stages.Count > 0)
        {
            const string stageSql = @"
                INSERT INTO tournament_stages (id, tournament_id, stage_type, name, stage_order, status, is_home_and_away, created_at, created_by, updated_at, updated_by)
                VALUES (@Id, @TournamentId, @StageType, @Name, @StageOrder, @Status, @IsHomeAndAway, @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy);";

            await connection.ExecuteAsync(new CommandDefinition(stageSql, stages, tx, cancellationToken: ct));
        }

        if (groups.Count > 0)
        {
            const string groupSql = @"
                INSERT INTO tournament_groups (id, tournament_id, stage_id, name, group_order, created_at, created_by, updated_at, updated_by)
                VALUES (@Id, @TournamentId, @StageId, @Name, @GroupOrder, @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy);";

            await connection.ExecuteAsync(new CommandDefinition(groupSql, groups, tx, cancellationToken: ct));
        }
    }

    private static async Task InsertMasterTeamInternalAsync(
        DbConnection connection,
        DbTransaction tx,
        MasterTeam masterTeam,
        CancellationToken ct)
    {
        const string sql = @"
            INSERT INTO teams (
                id, complex_id, sport_id, name, default_captain_name, default_captain_phone,
                default_captain_email, notes, is_active, created_at, created_by, updated_at, updated_by
            ) VALUES (
                @Id, @ComplexId, @SportId, @Name, @DefaultCaptainName, @DefaultCaptainPhone,
                @DefaultCaptainEmail, @Notes, @IsActive, @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy
            );";

        await connection.ExecuteAsync(new CommandDefinition(sql, masterTeam, tx, cancellationToken: ct));
    }

    private static async Task<Guid> ResolveOrCreateMasterPlayerInternalAsync(
        DbConnection connection,
        DbTransaction tx,
        Guid complexId,
        TournamentPlayer tournamentPlayer,
        CancellationToken ct)
    {
        if (tournamentPlayer.PlayerId != Guid.Empty)
        {
            const string verifySql = @"
                SELECT id FROM players
                WHERE id = @PlayerId AND complex_id = @ComplexId AND deleted_at IS NULL;";

            var existingById = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
                verifySql,
                new { tournamentPlayer.PlayerId, ComplexId = complexId },
                tx,
                cancellationToken: ct));

            if (existingById.HasValue)
            {
                return existingById.Value;
            }
        }

        // Upsert seguro ante concurrencia: ON CONFLICT sobre uq_players_complex_dni evita duplicar personas.
        const string upsertPlayerSql = @"
            INSERT INTO players (
                id, complex_id, full_name, document_number, phone, email, is_active,
                created_at, created_by, updated_at, updated_by
            ) VALUES (
                @Id, @ComplexId, @FullName, @DocumentNumber, @Phone, NULL, TRUE,
                @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy
            )
            ON CONFLICT (complex_id, UPPER(document_number)) WHERE (deleted_at IS NULL)
            DO NOTHING;";

        await connection.ExecuteAsync(new CommandDefinition(
            upsertPlayerSql,
            new
            {
                Id = Guid.NewGuid(),
                ComplexId = complexId,
                tournamentPlayer.FullName,
                tournamentPlayer.DocumentNumber,
                tournamentPlayer.Phone,
                tournamentPlayer.CreatedAt,
                tournamentPlayer.CreatedBy,
                tournamentPlayer.UpdatedAt,
                tournamentPlayer.UpdatedBy
            },
            tx,
            cancellationToken: ct));

        const string selectPlayerIdSql = @"
            SELECT id FROM players
            WHERE complex_id = @ComplexId
              AND UPPER(document_number) = UPPER(@DocumentNumber)
              AND deleted_at IS NULL
            LIMIT 1;";

        return await connection.ExecuteScalarAsync<Guid>(new CommandDefinition(
            selectPlayerIdSql,
            new { ComplexId = complexId, tournamentPlayer.DocumentNumber },
            tx,
            cancellationToken: ct));
    }

    private static async Task InsertInitialTeamMembershipsInternalAsync(
        DbConnection connection,
        DbTransaction tx,
        Guid masterTeamId,
        IReadOnlyList<TournamentPlayer> players,
        CancellationToken ct)
    {
        const string sql = @"
            INSERT INTO team_players (
                id, team_id, player_id, default_jersey_number, is_captain, is_active,
                joined_at, left_at, created_at, created_by, updated_at, updated_by
            ) VALUES (
                @Id, @TeamId, @PlayerId, @DefaultJerseyNumber, @IsCaptain, TRUE,
                @CreatedAt, NULL, @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy
            )
            ON CONFLICT (team_id, player_id) WHERE (is_active = TRUE AND deleted_at IS NULL)
            DO NOTHING;";

        var rows = players.Select(p => new
        {
            Id = Guid.NewGuid(),
            TeamId = masterTeamId,
            p.PlayerId,
            DefaultJerseyNumber = p.JerseyNumber,
            p.IsCaptain,
            p.CreatedAt,
            p.CreatedBy,
            p.UpdatedAt,
            p.UpdatedBy
        });

        await connection.ExecuteAsync(new CommandDefinition(sql, rows, tx, cancellationToken: ct));
    }

    private static async Task InsertTeamInternalAsync(
        DbConnection connection,
        DbTransaction tx,
        TournamentTeam team,
        CancellationToken ct)
    {
        const string sql = @"
            INSERT INTO tournament_teams (
                id, tournament_id, master_team_id, group_id, name, captain_name, captain_phone, captain_email,
                seed_number, registration_fee_override, status, replaced_by_team_id, notes,
                created_at, created_by, updated_at, updated_by
            ) VALUES (
                @Id, @TournamentId, @MasterTeamId, @GroupId, @Name, @CaptainName, @CaptainPhone, @CaptainEmail,
                @SeedNumber, @RegistrationFeeOverride, @Status, @ReplacedByTeamId, @Notes,
                @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy
            );";

        await connection.ExecuteAsync(new CommandDefinition(sql, team, tx, cancellationToken: ct));
    }

    private static async Task InsertPlayersInternalAsync(
        DbConnection connection,
        DbTransaction tx,
        IReadOnlyList<TournamentPlayer> players,
        CancellationToken ct)
    {
        if (players.Count == 0)
        {
            return;
        }

        const string sql = @"
            INSERT INTO tournament_players (
                id, tournament_id, team_id, player_id, full_name, document_number, phone,
                jersey_number, is_captain, is_active, created_at, created_by, updated_at, updated_by
            ) VALUES (
                @Id, @TournamentId, @TeamId, @PlayerId, @FullName, @DocumentNumber, @Phone,
                @JerseyNumber, @IsCaptain, @IsActive, @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy
            );";

        await connection.ExecuteAsync(new CommandDefinition(sql, players, tx, cancellationToken: ct));
    }

    private static async Task InsertMatchesInternalAsync(
        DbConnection connection,
        DbTransaction tx,
        IReadOnlyList<TournamentMatch> matches,
        CancellationToken ct)
    {
        if (matches.Count == 0)
        {
            return;
        }

        // Insertar primero sin self-references next_match_id / loser_next_match_id para evitar ordenamiento estricto por FK.
        const string insertSql = @"
            INSERT INTO tournament_matches (
                id, tournament_id, stage_id, group_id, booking_id, round_number, round_label,
                match_order, leg_number, tie_key, home_team_id, away_team_id, home_placeholder,
                away_placeholder, home_seed, away_seed, is_bye, status, duration_minutes,
                match_fee_per_team_override, home_score, away_score, home_penalty_score,
                away_penalty_score, winner_team_id, walkover_winner_side, notes,
                completed_at_utc, created_at, created_by, updated_at, updated_by
            ) VALUES (
                @Id, @TournamentId, @StageId, @GroupId, @BookingId, @RoundNumber, @RoundLabel,
                @MatchOrder, @LegNumber, @TieKey, @HomeTeamId, @AwayTeamId, @HomePlaceholder,
                @AwayPlaceholder, @HomeSeed, @AwaySeed, @IsBye, @Status, @DurationMinutes,
                @MatchFeePerTeamOverride, @HomeScore, @AwayScore, @HomePenaltyScore,
                @AwayPenaltyScore, @WinnerTeamId, @WalkoverWinnerSide, @Notes,
                @CompletedAtUtc, @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy
            );";

        await connection.ExecuteAsync(new CommandDefinition(insertSql, matches, tx, cancellationToken: ct));

        var linked = matches.Where(m => m.NextMatchId.HasValue || m.LoserNextMatchId.HasValue).ToList();
        if (linked.Count > 0)
        {
            const string updateLinksSql = @"
                UPDATE tournament_matches
                SET next_match_id = @NextMatchId,
                    next_match_slot = @NextMatchSlot,
                    loser_next_match_id = @LoserNextMatchId,
                    loser_next_match_slot = @LoserNextMatchSlot
                WHERE id = @Id;";

            await connection.ExecuteAsync(new CommandDefinition(updateLinksSql, linked, tx, cancellationToken: ct));
        }
    }

    private static async Task CancelTournamentUnplayedBookingsInternalAsync(
        DbConnection connection,
        DbTransaction tx,
        Guid tournamentId,
        Guid? teamId,
        string reason,
        Guid? userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        const string sql = @"
            UPDATE bookings
            SET status = 'cancelled',
                notes = CASE WHEN notes IS NULL THEN @Note ELSE notes || ' | ' || @Note END,
                updated_at = @Now,
                updated_by = @UserId
            WHERE tournament_match_id IN (
                SELECT id FROM tournament_matches
                WHERE tournament_id = @TournamentId
                  AND deleted_at IS NULL
                  AND status = 'scheduled'
                  AND (@TeamId::uuid IS NULL OR home_team_id = @TeamId OR away_team_id = @TeamId)
            )
            AND deleted_at IS NULL
            AND status NOT IN ('cancelled', 'expired', 'completed');";

        await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new { TournamentId = tournamentId, TeamId = teamId, Note = reason, Now = now, UserId = userId },
            tx,
            cancellationToken: ct));
    }

    private static async Task SyncFutureBookingLabelsForTeamInternalAsync(
        DbConnection connection,
        DbTransaction tx,
        Guid tournamentId,
        Guid teamId,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        const string sql = @"
            UPDATE bookings b
            SET customer_name = LEFT(COALESCE(ht.name, tm.home_placeholder, 'A definir') || ' vs ' || COALESCE(at_team.name, tm.away_placeholder, 'A definir'), 150),
                customer_phone = COALESCE(ht.captain_phone, at_team.captain_phone, b.customer_phone),
                updated_at = @Now,
                updated_by = @UserId
            FROM tournament_matches tm
            LEFT JOIN tournament_teams ht ON ht.id = tm.home_team_id
            LEFT JOIN tournament_teams at_team ON at_team.id = tm.away_team_id
            WHERE b.id = tm.booking_id
              AND tm.tournament_id = @TournamentId
              AND (tm.home_team_id = @TeamId OR tm.away_team_id = @TeamId)
              AND tm.status = 'scheduled'
              AND b.deleted_at IS NULL
              AND b.status NOT IN ('cancelled', 'expired', 'completed');";

        await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new { TournamentId = tournamentId, TeamId = teamId, Now = now, UserId = userId },
            tx,
            cancellationToken: ct));
    }
}
