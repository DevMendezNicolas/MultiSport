using Dapper;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Statistics.Models.Dtos;

namespace MultiSport.Api.Features.Statistics.Repositories;

public sealed class StatisticsRepository : IStatisticsRepository
{
    private const string ComplexTimeZone = "America/Argentina/Buenos_Aires";

    // Regla aprobada: los torneos draft solo ingresan si tienen al menos 1 equipo activo o 1 pago registrado.
    private const string TournamentEligibilityPredicate = @"
        (
            t.status IN ('in_progress', 'completed', 'cancelled')
            OR (
                t.status = 'draft'
                AND (
                    EXISTS (
                        SELECT 1
                        FROM tournament_teams tt0
                        WHERE tt0.tournament_id = t.id
                          AND tt0.deleted_at IS NULL
                          AND tt0.status <> 'withdrawn'
                    )
                    OR EXISTS (
                        SELECT 1
                        FROM tournament_payments tp0
                        WHERE tp0.tournament_id = t.id
                    )
                )
            )
        )";

    // Expresiones canónicas a nivel unidad facturable (v = valor vigente >= 0, g = cobros brutos >= 0, r = reembolsos >= 0, n = g - r)
    private const string CanonicalUnitAggregationColumns = @"
        COALESCE(SUM(v) FILTER (WHERE is_valid), 0) AS valid_value,
        COALESCE(SUM(g) FILTER (WHERE is_valid), 0) AS valid_gross_collected,
        COALESCE(SUM(r) FILTER (WHERE is_valid), 0) AS valid_refunds,
        COALESCE(SUM(LEAST(v, g) - GREATEST(0, LEAST(v, n))) FILTER (WHERE is_valid), 0) AS valid_service_refund,
        COALESCE(SUM(LEAST(r, GREATEST(0, g - v))) FILTER (WHERE is_valid), 0) AS valid_overpayment_refund,
        COALESCE(SUM(GREATEST(0, -n)) FILTER (WHERE is_valid), 0) AS valid_excess_refund,
        COALESCE(SUM(GREATEST(0, LEAST(v, n))) FILTER (WHERE is_valid), 0) AS valid_net_applied,
        COALESCE(SUM(n) FILTER (WHERE is_valid), 0) AS valid_net_collected,
        COALESCE(SUM(GREATEST(0, v - g)) FILTER (WHERE is_valid), 0) AS valid_outstanding_debt,
        COALESCE(SUM(GREATEST(0, n - v)) FILTER (WHERE is_valid), 0) AS valid_overpayment,
        COALESCE(SUM(g) FILTER (WHERE NOT is_valid), 0) AS cancelled_gross_collected,
        COALESCE(SUM(r) FILTER (WHERE NOT is_valid), 0) AS cancelled_refunds,
        COALESCE(SUM(n) FILTER (WHERE NOT is_valid), 0) AS cancelled_net_retained";

    // CTEs compartidos de unidades facturables de torneos (inscripciones por equipo + partidos por cupo de equipo)
    private const string TournamentUnitsCtes = @"
        eligible_tournaments AS (
            SELECT
                t.id,
                t.sport_id,
                t.status,
                t.start_date,
                t.registration_fee_per_team,
                t.match_fee_per_team
            FROM tournaments t
            WHERE @IncludeTournaments = TRUE
              AND t.complex_id = @ComplexId
              AND t.deleted_at IS NULL
              AND (@SportId IS NULL OR t.sport_id = @SportId)
              AND " + TournamentEligibilityPredicate + @"
        ),
        tour_reg_payments AS (
            SELECT
                tp.tournament_id,
                tp.team_id,
                COALESCE(SUM(tp.amount) FILTER (WHERE tp.amount > 0), 0) AS gross_paid,
                COALESCE(ABS(SUM(tp.amount) FILTER (WHERE tp.amount < 0)), 0) AS refunds,
                COALESCE(SUM(tp.amount), 0) AS net_paid
            FROM tournament_payments tp
            INNER JOIN eligible_tournaments t ON t.id = tp.tournament_id
            WHERE @CourtId IS NULL
              AND tp.charge_concept = 'registration'
              AND t.start_date >= @FromDate
              AND t.start_date <= @ToDate
            GROUP BY tp.tournament_id, tp.team_id
        ),
        tour_reg_units AS (
            SELECT
                t.id AS tournament_id,
                t.sport_id,
                t.start_date AS activity_date,
                (t.status <> 'cancelled' AND tt.deleted_at IS NULL AND tt.status <> 'withdrawn') AS is_valid,
                CASE
                    WHEN t.status <> 'cancelled' AND tt.deleted_at IS NULL AND tt.status <> 'withdrawn'
                        THEN COALESCE(tt.registration_fee_override, t.registration_fee_per_team)
                    ELSE 0::NUMERIC
                END AS v,
                COALESCE(rp.gross_paid, 0) AS g,
                COALESCE(rp.refunds, 0) AS r,
                COALESCE(rp.net_paid, 0) AS n
            FROM eligible_tournaments t
            INNER JOIN tournament_teams tt ON tt.tournament_id = t.id
            LEFT JOIN tour_reg_payments rp ON rp.tournament_id = t.id AND rp.team_id = tt.id
            WHERE @CourtId IS NULL
              AND t.start_date >= @FromDate
              AND t.start_date <= @ToDate
              AND (tt.deleted_at IS NULL OR rp.team_id IS NOT NULL)
        ),
        tour_matches_in_period AS (
            SELECT
                tm.id AS match_id,
                tm.tournament_id,
                t.sport_id,
                t.status AS tournament_status,
                tm.status AS match_status,
                tm.home_team_id,
                tm.away_team_id,
                mb.court_id,
                mb.start_time_utc AS booking_start_utc,
                mb.end_time_utc AS booking_end_utc,
                COALESCE(mb.start_time_utc, tm.completed_at_utc, tm.created_at) AS activity_utc,
                COALESCE(tm.match_fee_per_team_override, t.match_fee_per_team) AS fee_per_team,
                (
                    t.status <> 'cancelled'
                    AND (
                        tm.status IN ('scheduled', 'completed', 'walkover')
                        OR (
                            tm.status = 'unscheduled'
                            AND EXISTS (
                                SELECT 1
                                FROM tournament_payments tp0
                                WHERE tp0.match_id = tm.id
                                  AND tp0.charge_concept = 'match_fee'
                            )
                        )
                    )
                ) AS is_valid_match,
                (t.status = 'cancelled' OR tm.status = 'cancelled') AS is_cancelled_match
            FROM tournament_matches tm
            INNER JOIN eligible_tournaments t ON t.id = tm.tournament_id
            LEFT JOIN bookings mb ON mb.id = tm.booking_id AND mb.deleted_at IS NULL
            WHERE tm.deleted_at IS NULL
              AND tm.is_bye = FALSE
              AND COALESCE(mb.start_time_utc, tm.completed_at_utc, tm.created_at) >= @StartUtc
              AND COALESCE(mb.start_time_utc, tm.completed_at_utc, tm.created_at) < @EndUtc
              AND (@CourtId IS NULL OR mb.court_id = @CourtId)
        ),
        tour_match_payments AS (
            SELECT
                tp.match_id,
                tp.team_id,
                COALESCE(SUM(tp.amount) FILTER (WHERE tp.amount > 0), 0) AS gross_paid,
                COALESCE(ABS(SUM(tp.amount) FILTER (WHERE tp.amount < 0)), 0) AS refunds,
                COALESCE(SUM(tp.amount), 0) AS net_paid
            FROM tournament_payments tp
            INNER JOIN tour_matches_in_period mp ON mp.match_id = tp.match_id
            WHERE tp.charge_concept = 'match_fee'
            GROUP BY tp.match_id, tp.team_id
        ),
        tour_match_expected_slots AS (
            SELECT
                mp.match_id,
                mp.tournament_id,
                mp.sport_id,
                mp.court_id,
                mp.activity_utc,
                slot.team_id,
                TRUE AS is_valid,
                mp.fee_per_team AS v,
                COALESCE(p.gross_paid, 0) AS g,
                COALESCE(p.refunds, 0) AS r,
                COALESCE(p.net_paid, 0) AS n
            FROM tour_matches_in_period mp
            CROSS JOIN LATERAL (
                VALUES ('home', mp.home_team_id), ('away', mp.away_team_id)
            ) AS slot(side, team_id)
            LEFT JOIN tour_match_payments p
                ON p.match_id = mp.match_id
               AND slot.team_id IS NOT NULL
               AND p.team_id = slot.team_id
            WHERE mp.is_valid_match = TRUE
        ),
        tour_match_extra_or_cancelled_payments AS (
            SELECT
                mp.match_id,
                mp.tournament_id,
                mp.sport_id,
                mp.court_id,
                mp.activity_utc,
                p.team_id,
                mp.is_valid_match AS is_valid,
                0::NUMERIC AS v,
                p.gross_paid AS g,
                p.refunds AS r,
                p.net_paid AS n
            FROM tour_match_payments p
            INNER JOIN tour_matches_in_period mp ON mp.match_id = p.match_id
            WHERE mp.is_valid_match = FALSE
               OR (
                   (mp.home_team_id IS NULL OR p.team_id <> mp.home_team_id)
                   AND (mp.away_team_id IS NULL OR p.team_id <> mp.away_team_id)
               )
        ),
        tour_match_units AS (
            SELECT * FROM tour_match_expected_slots
            UNION ALL
            SELECT * FROM tour_match_extra_or_cancelled_payments
        )";

    private readonly IDbConnectionFactory _connectionFactory;

    public StatisticsRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    private static object BuildCommonParams(
        StatisticsResolvedFilter filter,
        DateOnly fromDate,
        DateOnly toDate,
        DateTimeOffset startUtc,
        DateTimeOffset endUtcExclusive)
    {
        var includeBookings = filter.ActivityType is StatisticsConstants.ActivityAll or StatisticsConstants.ActivityBookings;
        var includeEvents = filter.ActivityType is StatisticsConstants.ActivityAll or StatisticsConstants.ActivityEvents;
        var includeTournaments = filter.ActivityType is StatisticsConstants.ActivityAll or StatisticsConstants.ActivityTournaments;

        return new
        {
            filter.ComplexId,
            FromDate = fromDate,
            ToDate = toDate,
            StartUtc = startUtc,
            EndUtc = endUtcExclusive,
            filter.CourtId,
            filter.SportId,
            IncludeBookings = includeBookings,
            IncludeEvents = includeEvents,
            IncludeTournaments = includeTournaments
        };
    }

    public async Task<IReadOnlyList<StatisticsActivityLedgerTotalsRow>> GetActivityTotalsAsync(
        StatisticsResolvedFilter filter,
        DateOnly fromDate,
        DateOnly toDate,
        DateTimeOffset startUtc,
        DateTimeOffset endUtcExclusive,
        CancellationToken ct)
    {
        const string sql = @"
            WITH
            -- 1. TURNOS COMERCIALES (excluye técnicos de eventos, partidos de torneo y bloqueos operativos)
            bookings_in_period AS (
                SELECT
                    b.id,
                    b.status,
                    (b.status NOT IN ('cancelled', 'expired')) AS is_valid,
                    b.total_price,
                    COALESCE(b.original_price, b.total_price) AS gross_price,
                    b.coupon_id,
                    b.coupon_discount_amount,
                    GREATEST(0, COALESCE(b.original_price, b.total_price) - b.total_price - b.coupon_discount_amount) AS quick_discount_amount
                FROM bookings b
                WHERE @IncludeBookings = TRUE
                  AND b.complex_id = @ComplexId
                  AND b.deleted_at IS NULL
                  AND b.event_id IS NULL
                  AND b.tournament_match_id IS NULL
                  AND b.status <> 'blocked'
                  AND b.start_time_utc >= @StartUtc
                  AND b.start_time_utc < @EndUtc
                  AND (@CourtId IS NULL OR b.court_id = @CourtId)
                  AND (@SportId IS NULL OR b.sport_id = @SportId)
            ),
            booking_payments AS (
                SELECT
                    p.booking_id,
                    COALESCE(SUM(p.amount) FILTER (WHERE p.amount > 0), 0) AS gross_paid,
                    COALESCE(ABS(SUM(p.amount) FILTER (WHERE p.amount < 0)), 0) AS refunds,
                    COALESCE(SUM(p.amount), 0) AS net_paid
                FROM payments p
                INNER JOIN bookings_in_period cb ON cb.id = p.booking_id
                WHERE p.status = 'approved'
                GROUP BY p.booking_id
            ),
            booking_units AS (
                SELECT
                    cb.is_valid,
                    cb.status,
                    cb.coupon_id,
                    cb.gross_price,
                    (cb.coupon_discount_amount + cb.quick_discount_amount) AS discount_amount,
                    CASE WHEN cb.is_valid THEN cb.total_price ELSE 0::NUMERIC END AS v,
                    COALESCE(bp.gross_paid, 0) AS g,
                    COALESCE(bp.refunds, 0) AS r,
                    COALESCE(bp.net_paid, 0) AS n
                FROM bookings_in_period cb
                LEFT JOIN booking_payments bp ON bp.booking_id = cb.id
            ),
            booking_agg AS (
                SELECT
                    COUNT(*) FILTER (WHERE is_valid)::INT AS active_count,
                    COUNT(*) FILTER (WHERE NOT is_valid)::INT AS cancelled_count,
                    COUNT(*) FILTER (
                        WHERE status IN ('confirmed', 'completed')
                          AND v = 0
                          AND (coupon_id IS NOT NULL OR gross_price > 0)
                    )::INT AS fully_bonified_count,
                    COALESCE(SUM(gross_price) FILTER (WHERE is_valid), 0) AS valid_gross_value,
                    COALESCE(SUM(discount_amount) FILTER (WHERE is_valid), 0) AS valid_discounts,
                    " + CanonicalUnitAggregationColumns + @"
                FROM booking_units
            ),

            -- 2. EVENTOS
            event_court_counts AS (
                SELECT ec.event_id, COUNT(*)::INT AS courts_count, MIN(ec.court_id::text)::uuid AS single_court_id
                FROM event_courts ec
                GROUP BY ec.event_id
            ),
            events_in_period AS (
                SELECT
                    e.id,
                    (e.status <> 'cancelled') AS is_valid,
                    (e.base_cost + e.surcharge_amount) AS gross_value,
                    e.discount_amount,
                    e.final_price
                FROM events e
                LEFT JOIN event_court_counts ecc ON ecc.event_id = e.id
                WHERE @IncludeEvents = TRUE
                  AND @SportId IS NULL
                  AND e.complex_id = @ComplexId
                  AND e.deleted_at IS NULL
                  AND e.start_time_utc >= @StartUtc
                  AND e.start_time_utc < @EndUtc
                  AND (@CourtId IS NULL OR (COALESCE(ecc.courts_count, 0) = 1 AND ecc.single_court_id = @CourtId))
            ),
            event_payments_agg AS (
                SELECT
                    ep.event_id,
                    COALESCE(SUM(ep.amount) FILTER (WHERE ep.amount > 0), 0) AS gross_paid,
                    COALESCE(ABS(SUM(ep.amount) FILTER (WHERE ep.amount < 0)), 0) AS refunds,
                    COALESCE(SUM(ep.amount), 0) AS net_paid
                FROM event_payments ep
                INNER JOIN events_in_period eip ON eip.id = ep.event_id
                WHERE ep.status = 'approved'
                GROUP BY ep.event_id
            ),
            event_units AS (
                SELECT
                    eip.is_valid,
                    eip.gross_value,
                    eip.discount_amount,
                    CASE WHEN eip.is_valid THEN eip.final_price ELSE 0::NUMERIC END AS v,
                    COALESCE(ep.gross_paid, 0) AS g,
                    COALESCE(ep.refunds, 0) AS r,
                    COALESCE(ep.net_paid, 0) AS n
                FROM events_in_period eip
                LEFT JOIN event_payments_agg ep ON ep.event_id = eip.id
            ),
            event_agg AS (
                SELECT
                    COUNT(*) FILTER (WHERE is_valid)::INT AS active_count,
                    COUNT(*) FILTER (WHERE NOT is_valid)::INT AS cancelled_count,
                    COALESCE(SUM(gross_value) FILTER (WHERE is_valid), 0) AS valid_gross_value,
                    COALESCE(SUM(discount_amount) FILTER (WHERE is_valid), 0) AS valid_discounts,
                    " + CanonicalUnitAggregationColumns + @"
                FROM event_units
            ),

            -- 3. TORNEOS (inscripciones por equipo + partidos por cupo de equipo)
            " + TournamentUnitsCtes + @",
            tour_all_units AS (
                SELECT is_valid, v, g, r, n FROM tour_reg_units
                UNION ALL
                SELECT is_valid, v, g, r, n FROM tour_match_units
            ),
            tour_counts AS (
                SELECT
                    COALESCE((SELECT COUNT(*)::INT FROM tour_matches_in_period WHERE is_valid_match = TRUE), 0) AS active_count,
                    (
                        COALESCE((SELECT COUNT(*)::INT FROM tour_matches_in_period WHERE is_cancelled_match = TRUE), 0)
                        + COALESCE((
                            SELECT COUNT(*)::INT
                            FROM eligible_tournaments t
                            WHERE @CourtId IS NULL
                              AND t.status = 'cancelled'
                              AND t.start_date >= @FromDate
                              AND t.start_date <= @ToDate
                        ), 0)
                    ) AS cancelled_count
            ),
            tour_agg AS (
                SELECT
                    " + CanonicalUnitAggregationColumns + @"
                FROM tour_all_units
            )

            SELECT
                'bookings' AS ActivityType,
                ba.active_count AS ActiveCount,
                ba.cancelled_count AS CancelledCount,
                ba.fully_bonified_count AS FullyBonifiedCount,
                ba.valid_gross_value AS ValidGrossValueAmount,
                ba.valid_discounts AS ValidDiscountsAmount,
                ba.valid_value AS ValidValueAmount,
                ba.valid_gross_collected AS ValidGrossCollectedAmount,
                ba.valid_refunds AS ValidRefundsAmount,
                ba.valid_service_refund AS ValidServiceRefundAmount,
                ba.valid_overpayment_refund AS ValidOverpaymentRefundAmount,
                ba.valid_excess_refund AS ValidExcessRefundAmount,
                ba.valid_net_applied AS ValidNetAppliedAmount,
                ba.valid_net_collected AS ValidNetCollectedAmount,
                ba.valid_outstanding_debt AS ValidOutstandingDebtAmount,
                ba.valid_overpayment AS ValidOverpaymentAmount,
                ba.cancelled_gross_collected AS CancelledGrossCollectedAmount,
                ba.cancelled_refunds AS CancelledRefundsAmount,
                ba.cancelled_net_retained AS CancelledNetRetainedAmount
            FROM booking_agg ba
            UNION ALL
            SELECT
                'events' AS ActivityType,
                ea.active_count AS ActiveCount,
                ea.cancelled_count AS CancelledCount,
                0 AS FullyBonifiedCount,
                ea.valid_gross_value AS ValidGrossValueAmount,
                ea.valid_discounts AS ValidDiscountsAmount,
                ea.valid_value AS ValidValueAmount,
                ea.valid_gross_collected AS ValidGrossCollectedAmount,
                ea.valid_refunds AS ValidRefundsAmount,
                ea.valid_service_refund AS ValidServiceRefundAmount,
                ea.valid_overpayment_refund AS ValidOverpaymentRefundAmount,
                ea.valid_excess_refund AS ValidExcessRefundAmount,
                ea.valid_net_applied AS ValidNetAppliedAmount,
                ea.valid_net_collected AS ValidNetCollectedAmount,
                ea.valid_outstanding_debt AS ValidOutstandingDebtAmount,
                ea.valid_overpayment AS ValidOverpaymentAmount,
                ea.cancelled_gross_collected AS CancelledGrossCollectedAmount,
                ea.cancelled_refunds AS CancelledRefundsAmount,
                ea.cancelled_net_retained AS CancelledNetRetainedAmount
            FROM event_agg ea
            UNION ALL
            SELECT
                'tournaments' AS ActivityType,
                tc.active_count AS ActiveCount,
                tc.cancelled_count AS CancelledCount,
                0 AS FullyBonifiedCount,
                ta.valid_value AS ValidGrossValueAmount,
                0::NUMERIC AS ValidDiscountsAmount,
                ta.valid_value AS ValidValueAmount,
                ta.valid_gross_collected AS ValidGrossCollectedAmount,
                ta.valid_refunds AS ValidRefundsAmount,
                ta.valid_service_refund AS ValidServiceRefundAmount,
                ta.valid_overpayment_refund AS ValidOverpaymentRefundAmount,
                ta.valid_excess_refund AS ValidExcessRefundAmount,
                ta.valid_net_applied AS ValidNetAppliedAmount,
                ta.valid_net_collected AS ValidNetCollectedAmount,
                ta.valid_outstanding_debt AS ValidOutstandingDebtAmount,
                ta.valid_overpayment AS ValidOverpaymentAmount,
                ta.cancelled_gross_collected AS CancelledGrossCollectedAmount,
                ta.cancelled_refunds AS CancelledRefundsAmount,
                ta.cancelled_net_retained AS CancelledNetRetainedAmount
            FROM tour_agg ta CROSS JOIN tour_counts tc;";

        await using var conn = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await conn.QueryAsync<StatisticsActivityLedgerTotalsRow>(new CommandDefinition(
            sql,
            BuildCommonParams(filter, fromDate, toDate, startUtc, endUtcExclusive),
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<IReadOnlyList<StatisticsSeriesBucketRow>> GetRevenueSeriesAsync(
        StatisticsResolvedFilter filter,
        CancellationToken ct)
    {
        var truncUnit = filter.Granularity switch
        {
            StatisticsConstants.GranularityMonth => "month",
            StatisticsConstants.GranularityWeek => "week",
            _ => "day"
        };

        // Base Actividad única: devuelve tanto el Valor de actividades vigentes (V) como el Cobrado neto de vigentes (N) por bucket local Argentina.
        var sql = $@"
            WITH
            event_court_counts AS (
                SELECT ec.event_id, COUNT(*)::INT AS courts_count, MIN(ec.court_id::text)::uuid AS single_court_id
                FROM event_courts ec
                GROUP BY ec.event_id
            ),
            bookings_valid AS (
                SELECT b.id, b.start_time_utc, b.total_price
                FROM bookings b
                WHERE @IncludeBookings = TRUE
                  AND b.complex_id = @ComplexId
                  AND b.deleted_at IS NULL
                  AND b.event_id IS NULL
                  AND b.tournament_match_id IS NULL
                  AND b.status NOT IN ('blocked', 'cancelled', 'expired')
                  AND b.start_time_utc >= @StartUtc AND b.start_time_utc < @EndUtc
                  AND (@CourtId IS NULL OR b.court_id = @CourtId)
                  AND (@SportId IS NULL OR b.sport_id = @SportId)
            ),
            bookings_paid AS (
                SELECT p.booking_id, COALESCE(SUM(p.amount), 0) AS net_paid
                FROM payments p
                INNER JOIN bookings_valid bv ON bv.id = p.booking_id
                WHERE p.status = 'approved'
                GROUP BY p.booking_id
            ),
            events_valid AS (
                SELECT e.id, e.start_time_utc, e.final_price
                FROM events e
                LEFT JOIN event_court_counts ecc ON ecc.event_id = e.id
                WHERE @IncludeEvents = TRUE
                  AND @SportId IS NULL
                  AND e.complex_id = @ComplexId
                  AND e.deleted_at IS NULL
                  AND e.status <> 'cancelled'
                  AND e.start_time_utc >= @StartUtc AND e.start_time_utc < @EndUtc
                  AND (@CourtId IS NULL OR (COALESCE(ecc.courts_count, 0) = 1 AND ecc.single_court_id = @CourtId))
            ),
            events_paid AS (
                SELECT ep.event_id, COALESCE(SUM(ep.amount), 0) AS net_paid
                FROM event_payments ep
                INNER JOIN events_valid ev ON ev.id = ep.event_id
                WHERE ep.status = 'approved'
                GROUP BY ep.event_id
            ),
            {TournamentUnitsCtes},
            series_rows AS (
                SELECT
                    TO_CHAR(DATE_TRUNC('{truncUnit}', bv.start_time_utc AT TIME ZONE '{ComplexTimeZone}')::DATE, 'YYYY-MM-DD') AS bucket_key,
                    bv.total_price AS b_val,
                    0::NUMERIC AS e_val,
                    0::NUMERIC AS t_val,
                    COALESCE(bp.net_paid, 0) AS b_col,
                    0::NUMERIC AS e_col,
                    0::NUMERIC AS t_col
                FROM bookings_valid bv
                LEFT JOIN bookings_paid bp ON bp.booking_id = bv.id

                UNION ALL

                SELECT
                    TO_CHAR(DATE_TRUNC('{truncUnit}', ev.start_time_utc AT TIME ZONE '{ComplexTimeZone}')::DATE, 'YYYY-MM-DD') AS bucket_key,
                    0::NUMERIC AS b_val,
                    ev.final_price AS e_val,
                    0::NUMERIC AS t_val,
                    0::NUMERIC AS b_col,
                    COALESCE(ep.net_paid, 0) AS e_col,
                    0::NUMERIC AS t_col
                FROM events_valid ev
                LEFT JOIN events_paid ep ON ep.event_id = ev.id

                UNION ALL

                SELECT
                    TO_CHAR(DATE_TRUNC('{truncUnit}', tru.activity_date::TIMESTAMP)::DATE, 'YYYY-MM-DD') AS bucket_key,
                    0::NUMERIC AS b_val,
                    0::NUMERIC AS e_val,
                    tru.v AS t_val,
                    0::NUMERIC AS b_col,
                    0::NUMERIC AS e_col,
                    tru.n AS t_col
                FROM tour_reg_units tru
                WHERE tru.is_valid = TRUE

                UNION ALL

                SELECT
                    TO_CHAR(DATE_TRUNC('{truncUnit}', tmu.activity_utc AT TIME ZONE '{ComplexTimeZone}')::DATE, 'YYYY-MM-DD') AS bucket_key,
                    0::NUMERIC AS b_val,
                    0::NUMERIC AS e_val,
                    tmu.v AS t_val,
                    0::NUMERIC AS b_col,
                    0::NUMERIC AS e_col,
                    tmu.n AS t_col
                FROM tour_match_units tmu
                WHERE tmu.is_valid = TRUE
            )
            SELECT
                bucket_key AS BucketKey,
                COALESCE(SUM(b_val), 0) AS BookingsValueAmount,
                COALESCE(SUM(e_val), 0) AS EventsValueAmount,
                COALESCE(SUM(t_val), 0) AS TournamentsValueAmount,
                COALESCE(SUM(b_col), 0) AS BookingsCollectedAmount,
                COALESCE(SUM(e_col), 0) AS EventsCollectedAmount,
                COALESCE(SUM(t_col), 0) AS TournamentsCollectedAmount
            FROM series_rows
            GROUP BY bucket_key
            ORDER BY bucket_key ASC;";

        await using var conn = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await conn.QueryAsync<StatisticsSeriesBucketRow>(new CommandDefinition(
            sql,
            BuildCommonParams(filter, filter.FromDate, filter.ToDate, filter.StartUtc, filter.EndUtcExclusive),
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<IReadOnlyList<StatisticsPaymentMethodRow>> GetPaymentMethodBreakdownAsync(
        StatisticsResolvedFilter filter,
        CancellationToken ct)
    {
        const string sql = @"
            WITH
            event_court_counts AS (
                SELECT ec.event_id, COUNT(*)::INT AS courts_count, MIN(ec.court_id::text)::uuid AS single_court_id
                FROM event_courts ec
                GROUP BY ec.event_id
            ),
            eligible_tournaments AS (
                SELECT t.id, t.start_date
                FROM tournaments t
                WHERE @IncludeTournaments = TRUE
                  AND t.complex_id = @ComplexId
                  AND t.deleted_at IS NULL
                  AND (@SportId IS NULL OR t.sport_id = @SportId)
                  AND " + TournamentEligibilityPredicate + @"
            ),
            all_payments AS (
                SELECT
                    LOWER(TRIM(COALESCE(p.payment_method, 'other'))) AS method_key,
                    p.amount
                FROM payments p
                INNER JOIN bookings b ON b.id = p.booking_id
                WHERE @IncludeBookings = TRUE
                  AND b.complex_id = @ComplexId
                  AND b.deleted_at IS NULL
                  AND b.event_id IS NULL
                  AND b.tournament_match_id IS NULL
                  AND b.status <> 'blocked'
                  AND b.start_time_utc >= @StartUtc AND b.start_time_utc < @EndUtc
                  AND p.status = 'approved'
                  AND (@CourtId IS NULL OR b.court_id = @CourtId)
                  AND (@SportId IS NULL OR b.sport_id = @SportId)

                UNION ALL

                SELECT
                    LOWER(TRIM(COALESCE(ep.payment_method, 'other'))) AS method_key,
                    ep.amount
                FROM event_payments ep
                INNER JOIN events e ON e.id = ep.event_id
                LEFT JOIN event_court_counts ecc ON ecc.event_id = e.id
                WHERE @IncludeEvents = TRUE
                  AND @SportId IS NULL
                  AND e.complex_id = @ComplexId
                  AND e.deleted_at IS NULL
                  AND e.start_time_utc >= @StartUtc AND e.start_time_utc < @EndUtc
                  AND ep.status = 'approved'
                  AND (@CourtId IS NULL OR (COALESCE(ecc.courts_count, 0) = 1 AND ecc.single_court_id = @CourtId))

                UNION ALL

                SELECT
                    LOWER(TRIM(COALESCE(tp.payment_method, 'other'))) AS method_key,
                    tp.amount
                FROM tournament_payments tp
                INNER JOIN eligible_tournaments t ON t.id = tp.tournament_id
                WHERE @CourtId IS NULL
                  AND tp.charge_concept = 'registration'
                  AND t.start_date >= @FromDate AND t.start_date <= @ToDate

                UNION ALL

                SELECT
                    LOWER(TRIM(COALESCE(tp.payment_method, 'other'))) AS method_key,
                    tp.amount
                FROM tournament_payments tp
                INNER JOIN eligible_tournaments t ON t.id = tp.tournament_id
                INNER JOIN tournament_matches tm ON tm.id = tp.match_id AND tm.deleted_at IS NULL AND tm.is_bye = FALSE
                LEFT JOIN bookings mb ON mb.id = tm.booking_id AND mb.deleted_at IS NULL
                WHERE tp.charge_concept = 'match_fee'
                  AND COALESCE(mb.start_time_utc, tm.completed_at_utc, tm.created_at) >= @StartUtc
                  AND COALESCE(mb.start_time_utc, tm.completed_at_utc, tm.created_at) < @EndUtc
                  AND (@CourtId IS NULL OR mb.court_id = @CourtId)
            )
            SELECT
                CASE
                    WHEN method_key IN ('cash', 'transfer', 'card', 'mercadopago') THEN method_key
                    ELSE 'other'
                END AS PaymentMethod,
                COUNT(*)::INT AS TransactionsCount,
                COALESCE(SUM(amount) FILTER (WHERE amount > 0), 0) AS GrossCollectedAmount,
                COALESCE(ABS(SUM(amount) FILTER (WHERE amount < 0)), 0) AS RefundsAmount,
                COALESCE(SUM(amount), 0) AS NetCollectedAmount
            FROM all_payments
            GROUP BY 1
            ORDER BY NetCollectedAmount DESC, PaymentMethod ASC;";

        await using var conn = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await conn.QueryAsync<StatisticsPaymentMethodRow>(new CommandDefinition(
            sql,
            BuildCommonParams(filter, filter.FromDate, filter.ToDate, filter.StartUtc, filter.EndUtcExclusive),
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<bool> HasActiveLegacyInfiniteRecurringRulesAsync(Guid complexId, CancellationToken ct)
    {
        const string sql = @"
            SELECT EXISTS (
                SELECT 1
                FROM recurring_booking_rules
                WHERE complex_id = @ComplexId
                  AND deleted_at IS NULL
                  AND is_active = TRUE
                  AND COALESCE(generation_mode, 'legacy_infinite') = 'legacy_infinite'
            );";

        await using var conn = await _connectionFactory.CreateConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<bool>(new CommandDefinition(
            sql,
            new { ComplexId = complexId },
            cancellationToken: ct));
    }

    public async Task<(IReadOnlyList<StatisticsCourtAggRow> Courts, IReadOnlyList<StatisticsCourtRuleRow> Rules, IReadOnlyList<StatisticsReconciliationSourceRow> ReconciliationSources)> GetCourtPerformanceAsync(
        StatisticsResolvedFilter filter,
        CancellationToken ct)
    {
        const string courtsSql = @"
            WITH
            event_court_counts AS (
                SELECT ec.event_id, COUNT(*)::INT AS courts_count, MIN(ec.court_id::text)::uuid AS single_court_id
                FROM event_courts ec
                GROUP BY ec.event_id
            ),
            -- Turnos regulares por cancha
            bookings_in_period AS (
                SELECT
                    b.id,
                    b.court_id,
                    (b.status NOT IN ('cancelled', 'expired')) AS is_valid,
                    b.total_price,
                    EXTRACT(EPOCH FROM (b.end_time_utc - b.start_time_utc)) / 60.0 AS duration_minutes
                FROM bookings b
                WHERE @IncludeBookings = TRUE
                  AND b.complex_id = @ComplexId
                  AND b.deleted_at IS NULL
                  AND b.event_id IS NULL
                  AND b.tournament_match_id IS NULL
                  AND b.status <> 'blocked'
                  AND b.start_time_utc >= @StartUtc AND b.start_time_utc < @EndUtc
                  AND (@CourtId IS NULL OR b.court_id = @CourtId)
                  AND (@SportId IS NULL OR b.sport_id = @SportId)
            ),
            booking_payments AS (
                SELECT
                    p.booking_id,
                    COALESCE(SUM(p.amount) FILTER (WHERE p.amount > 0), 0) AS gross_paid,
                    COALESCE(ABS(SUM(p.amount) FILTER (WHERE p.amount < 0)), 0) AS refunds,
                    COALESCE(SUM(p.amount), 0) AS net_paid
                FROM payments p
                INNER JOIN bookings_in_period bp ON bp.id = p.booking_id
                WHERE p.status = 'approved'
                GROUP BY p.booking_id
            ),
            booking_units AS (
                SELECT
                    b.court_id,
                    b.is_valid,
                    CASE WHEN b.is_valid THEN b.total_price ELSE 0::NUMERIC END AS v,
                    COALESCE(p.gross_paid, 0) AS g,
                    COALESCE(p.refunds, 0) AS r,
                    COALESCE(p.net_paid, 0) AS n
                FROM bookings_in_period b
                LEFT JOIN booking_payments p ON p.booking_id = b.id
            ),
            booking_occ AS (
                SELECT
                    court_id,
                    COUNT(*) FILTER (WHERE is_valid)::INT AS bookings_count,
                    COALESCE(SUM(duration_minutes) FILTER (WHERE is_valid), 0) AS occupied_minutes
                FROM bookings_in_period
                GROUP BY court_id
            ),
            -- Torneos: partidos asignados a cancha
            " + TournamentUnitsCtes + @",
            match_occ AS (
                SELECT
                    mp.court_id,
                    COUNT(*)::INT AS matches_count,
                    COALESCE(SUM(EXTRACT(EPOCH FROM (mp.booking_end_utc - mp.booking_start_utc)) / 60.0), 0) AS occupied_minutes
                FROM tour_matches_in_period mp
                WHERE mp.is_valid_match = TRUE
                  AND mp.court_id IS NOT NULL
                GROUP BY mp.court_id
            ),
            -- Eventos: ocupación y conteo único por cancha (incluye 1 cancha y multicancha); financiero directo solo cancha única
            event_occ AS (
                SELECT
                    ec.court_id,
                    COUNT(DISTINCT ec.event_id)::INT AS events_count,
                    COALESCE(SUM(EXTRACT(EPOCH FROM (e.end_time_utc - e.start_time_utc)) / 60.0), 0) AS occupied_minutes
                FROM event_courts ec
                INNER JOIN events e ON e.id = ec.event_id
                WHERE @IncludeEvents = TRUE
                  AND @SportId IS NULL
                  AND e.complex_id = @ComplexId
                  AND e.deleted_at IS NULL
                  AND e.status <> 'cancelled'
                  AND e.start_time_utc >= @StartUtc AND e.start_time_utc < @EndUtc
                  AND (@CourtId IS NULL OR ec.court_id = @CourtId)
                GROUP BY ec.court_id
            ),
            single_events_in_period AS (
                SELECT
                    e.id,
                    ecc.single_court_id AS court_id,
                    (e.status <> 'cancelled') AS is_valid,
                    e.final_price
                FROM events e
                INNER JOIN event_court_counts ecc ON ecc.event_id = e.id AND ecc.courts_count = 1
                WHERE @IncludeEvents = TRUE
                  AND @SportId IS NULL
                  AND e.complex_id = @ComplexId
                  AND e.deleted_at IS NULL
                  AND e.start_time_utc >= @StartUtc AND e.start_time_utc < @EndUtc
                  AND (@CourtId IS NULL OR ecc.single_court_id = @CourtId)
            ),
            single_event_payments AS (
                SELECT
                    ep.event_id,
                    COALESCE(SUM(ep.amount) FILTER (WHERE ep.amount > 0), 0) AS gross_paid,
                    COALESCE(ABS(SUM(ep.amount) FILTER (WHERE ep.amount < 0)), 0) AS refunds,
                    COALESCE(SUM(ep.amount), 0) AS net_paid
                FROM event_payments ep
                INNER JOIN single_events_in_period se ON se.id = ep.event_id
                WHERE ep.status = 'approved'
                GROUP BY ep.event_id
            ),
            single_event_units AS (
                SELECT
                    se.court_id,
                    se.is_valid,
                    CASE WHEN se.is_valid THEN se.final_price ELSE 0::NUMERIC END AS v,
                    COALESCE(p.gross_paid, 0) AS g,
                    COALESCE(p.refunds, 0) AS r,
                    COALESCE(p.net_paid, 0) AS n
                FROM single_events_in_period se
                LEFT JOIN single_event_payments p ON p.event_id = se.id
            ),
            all_court_financial_units AS (
                SELECT court_id, is_valid, v, g, r, n FROM booking_units
                UNION ALL
                SELECT court_id, is_valid, v, g, r, n FROM tour_match_units WHERE court_id IS NOT NULL
                UNION ALL
                SELECT court_id, is_valid, v, g, r, n FROM single_event_units
            ),
            court_fin AS (
                SELECT
                    court_id,
                    " + CanonicalUnitAggregationColumns + @"
                FROM all_court_financial_units
                GROUP BY court_id
            )
            SELECT
                c.id AS CourtId,
                c.name AS CourtName,
                c.surface_type AS SurfaceType,
                c.is_active AS IsActive,
                c.created_at AS CreatedAt,
                c.deleted_at AS DeletedAt,
                COALESCE(bo.bookings_count, 0) AS BookingsCount,
                COALESCE(mo.matches_count, 0) AS TournamentMatchesCount,
                COALESCE(eo.events_count, 0) AS EventsCount,
                (COALESCE(bo.occupied_minutes, 0) + COALESCE(mo.occupied_minutes, 0) + COALESCE(eo.occupied_minutes, 0)) AS OccupiedMinutes,
                COALESCE(cf.valid_value, 0) AS ValidValueAmount,
                COALESCE(cf.valid_gross_collected, 0) AS ValidGrossCollectedAmount,
                COALESCE(cf.valid_refunds, 0) AS ValidRefundsAmount,
                COALESCE(cf.valid_service_refund, 0) AS ValidServiceRefundAmount,
                COALESCE(cf.valid_overpayment_refund, 0) AS ValidOverpaymentRefundAmount,
                COALESCE(cf.valid_excess_refund, 0) AS ValidExcessRefundAmount,
                COALESCE(cf.valid_net_applied, 0) AS ValidNetAppliedAmount,
                COALESCE(cf.valid_net_collected, 0) AS ValidNetCollectedAmount,
                COALESCE(cf.valid_outstanding_debt, 0) AS ValidOutstandingDebtAmount,
                COALESCE(cf.valid_overpayment, 0) AS ValidOverpaymentAmount,
                COALESCE(cf.cancelled_gross_collected, 0) AS CancelledGrossCollectedAmount,
                COALESCE(cf.cancelled_refunds, 0) AS CancelledRefundsAmount,
                COALESCE(cf.cancelled_net_retained, 0) AS CancelledNetRetainedAmount
            FROM courts c
            LEFT JOIN booking_occ bo ON bo.court_id = c.id
            LEFT JOIN match_occ mo ON mo.court_id = c.id
            LEFT JOIN event_occ eo ON eo.court_id = c.id
            LEFT JOIN court_fin cf ON cf.court_id = c.id
            WHERE c.complex_id = @ComplexId
              AND (
                  c.deleted_at IS NULL
                  OR COALESCE(bo.bookings_count, 0) > 0
                  OR COALESCE(mo.matches_count, 0) > 0
                  OR COALESCE(eo.events_count, 0) > 0
                  OR COALESCE(cf.valid_value, 0) <> 0
                  OR COALESCE(cf.valid_net_collected, 0) <> 0
                  OR COALESCE(cf.cancelled_net_retained, 0) <> 0
              )
              AND (@CourtId IS NULL OR c.id = @CourtId)
            ORDER BY ValidNetCollectedAmount DESC, ValidValueAmount DESC, c.name ASC;";

        const string rulesSql = @"
            SELECT
                cs.court_id AS CourtId,
                r.day_of_week AS DayOfWeek,
                r.start_time AS StartTime,
                r.end_time AS EndTime
            FROM court_pricing_rules r
            INNER JOIN courts_sports cs ON cs.id = r.court_sport_id
            INNER JOIN courts c ON c.id = cs.court_id
            WHERE c.complex_id = @ComplexId
              AND c.deleted_at IS NULL
              AND (@CourtId IS NULL OR c.id = @CourtId);";

        const string reconciliationSql = @"
            WITH
            event_court_counts AS (
                SELECT ec.event_id, COUNT(*)::INT AS courts_count, MIN(ec.court_id::text)::uuid AS single_court_id
                FROM event_courts ec
                GROUP BY ec.event_id
            ),
            bookings_in_period AS (
                SELECT b.id, (b.status NOT IN ('cancelled', 'expired')) AS is_valid, b.total_price
                FROM bookings b
                WHERE @IncludeBookings = TRUE
                  AND b.complex_id = @ComplexId
                  AND b.deleted_at IS NULL
                  AND b.event_id IS NULL
                  AND b.tournament_match_id IS NULL
                  AND b.status <> 'blocked'
                  AND b.start_time_utc >= @StartUtc AND b.start_time_utc < @EndUtc
                  AND (@CourtId IS NULL OR b.court_id = @CourtId)
                  AND (@SportId IS NULL OR b.sport_id = @SportId)
            ),
            booking_payments AS (
                SELECT
                    p.booking_id,
                    COALESCE(SUM(p.amount) FILTER (WHERE p.amount > 0), 0) AS gross_paid,
                    COALESCE(ABS(SUM(p.amount) FILTER (WHERE p.amount < 0)), 0) AS refunds,
                    COALESCE(SUM(p.amount), 0) AS net_paid
                FROM payments p
                INNER JOIN bookings_in_period b ON b.id = p.booking_id
                WHERE p.status = 'approved'
                GROUP BY p.booking_id
            ),
            events_in_period AS (
                SELECT
                    e.id,
                    COALESCE(ecc.courts_count, 0) AS courts_count,
                    (e.status <> 'cancelled') AS is_valid,
                    e.final_price
                FROM events e
                LEFT JOIN event_court_counts ecc ON ecc.event_id = e.id
                WHERE @IncludeEvents = TRUE
                  AND @SportId IS NULL
                  AND e.complex_id = @ComplexId
                  AND e.deleted_at IS NULL
                  AND e.start_time_utc >= @StartUtc AND e.start_time_utc < @EndUtc
                  AND (@CourtId IS NULL OR (COALESCE(ecc.courts_count, 0) = 1 AND ecc.single_court_id = @CourtId))
            ),
            event_payments_agg AS (
                SELECT
                    ep.event_id,
                    COALESCE(SUM(ep.amount) FILTER (WHERE ep.amount > 0), 0) AS gross_paid,
                    COALESCE(ABS(SUM(ep.amount) FILTER (WHERE ep.amount < 0)), 0) AS refunds,
                    COALESCE(SUM(ep.amount), 0) AS net_paid
                FROM event_payments ep
                INNER JOIN events_in_period e ON e.id = ep.event_id
                WHERE ep.status = 'approved'
                GROUP BY ep.event_id
            ),
            " + TournamentUnitsCtes + @",
            all_sources AS (
                SELECT
                    'bookings' AS source_key,
                    b.is_valid,
                    CASE WHEN b.is_valid THEN b.total_price ELSE 0::NUMERIC END AS v,
                    COALESCE(p.gross_paid, 0) AS g,
                    COALESCE(p.refunds, 0) AS r,
                    COALESCE(p.net_paid, 0) AS n
                FROM bookings_in_period b
                LEFT JOIN booking_payments p ON p.booking_id = b.id

                UNION ALL

                SELECT
                    CASE WHEN tmu.court_id IS NOT NULL THEN 'tournament_matches_assigned' ELSE 'tournament_matches_unassigned' END AS source_key,
                    tmu.is_valid,
                    tmu.v,
                    tmu.g,
                    tmu.r,
                    tmu.n
                FROM tour_match_units tmu

                UNION ALL

                SELECT
                    'tournament_registrations' AS source_key,
                    tru.is_valid,
                    tru.v,
                    tru.g,
                    tru.r,
                    tru.n
                FROM tour_reg_units tru

                UNION ALL

                SELECT
                    CASE WHEN e.courts_count = 1 THEN 'events_single_court' ELSE 'events_multi_court' END AS source_key,
                    e.is_valid,
                    CASE WHEN e.is_valid THEN e.final_price ELSE 0::NUMERIC END AS v,
                    COALESCE(ep.gross_paid, 0) AS g,
                    COALESCE(ep.refunds, 0) AS r,
                    COALESCE(ep.net_paid, 0) AS n
                FROM events_in_period e
                LEFT JOIN event_payments_agg ep ON ep.event_id = e.id
            ),
            reconciliation_agg AS (
                SELECT
                    source_key,
                    " + CanonicalUnitAggregationColumns + @"
                FROM all_sources
                GROUP BY source_key
            )
            SELECT
                source_key AS SourceKey,
                valid_value AS ValidValueAmount,
                valid_gross_collected AS ValidGrossCollectedAmount,
                valid_refunds AS ValidRefundsAmount,
                valid_service_refund AS ValidServiceRefundAmount,
                valid_overpayment_refund AS ValidOverpaymentRefundAmount,
                valid_excess_refund AS ValidExcessRefundAmount,
                valid_net_applied AS ValidNetAppliedAmount,
                valid_net_collected AS ValidNetCollectedAmount,
                valid_outstanding_debt AS ValidOutstandingDebtAmount,
                valid_overpayment AS ValidOverpaymentAmount,
                cancelled_gross_collected AS CancelledGrossCollectedAmount,
                cancelled_refunds AS CancelledRefundsAmount,
                cancelled_net_retained AS CancelledNetRetainedAmount
            FROM reconciliation_agg;";

        var p = BuildCommonParams(filter, filter.FromDate, filter.ToDate, filter.StartUtc, filter.EndUtcExclusive);
        await using var conn = await _connectionFactory.CreateConnectionAsync(ct);

        var courts = (await conn.QueryAsync<StatisticsCourtAggRow>(new CommandDefinition(courtsSql, p, cancellationToken: ct))).AsList();
        var rules = (await conn.QueryAsync<StatisticsCourtRuleRow>(new CommandDefinition(rulesSql, new { filter.ComplexId, filter.CourtId }, cancellationToken: ct))).AsList();
        var sources = (await conn.QueryAsync<StatisticsReconciliationSourceRow>(new CommandDefinition(reconciliationSql, p, cancellationToken: ct))).AsList();

        return (courts, rules, sources);
    }

    public async Task<IReadOnlyList<StatisticsSportAggRow>> GetSportPerformanceAsync(
        StatisticsResolvedFilter filter,
        CancellationToken ct)
    {
        const string sql = @"
            WITH
            event_court_counts AS (
                SELECT ec.event_id, COUNT(*)::INT AS courts_count, MIN(ec.court_id::text)::uuid AS single_court_id
                FROM event_courts ec
                GROUP BY ec.event_id
            ),
            bookings_in_period AS (
                SELECT
                    b.id,
                    b.sport_id,
                    (b.status NOT IN ('cancelled', 'expired')) AS is_valid,
                    b.total_price,
                    EXTRACT(EPOCH FROM (b.end_time_utc - b.start_time_utc)) / 60.0 AS duration_minutes
                FROM bookings b
                WHERE @IncludeBookings = TRUE
                  AND b.complex_id = @ComplexId
                  AND b.deleted_at IS NULL
                  AND b.event_id IS NULL
                  AND b.tournament_match_id IS NULL
                  AND b.status <> 'blocked'
                  AND b.start_time_utc >= @StartUtc AND b.start_time_utc < @EndUtc
                  AND (@CourtId IS NULL OR b.court_id = @CourtId)
                  AND (@SportId IS NULL OR b.sport_id = @SportId)
            ),
            booking_payments AS (
                SELECT
                    p.booking_id,
                    COALESCE(SUM(p.amount) FILTER (WHERE p.amount > 0), 0) AS gross_paid,
                    COALESCE(ABS(SUM(p.amount) FILTER (WHERE p.amount < 0)), 0) AS refunds,
                    COALESCE(SUM(p.amount), 0) AS net_paid
                FROM payments p
                INNER JOIN bookings_in_period b ON b.id = p.booking_id
                WHERE p.status = 'approved'
                GROUP BY p.booking_id
            ),
            booking_occ AS (
                SELECT
                    sport_id,
                    COUNT(*) FILTER (WHERE is_valid)::INT AS bookings_count,
                    COALESCE(SUM(duration_minutes) FILTER (WHERE is_valid), 0) AS occupied_minutes
                FROM bookings_in_period
                GROUP BY sport_id
            ),
            " + TournamentUnitsCtes + @",
            tour_occ AS (
                SELECT
                    sport_id,
                    COUNT(DISTINCT tournament_id)::INT AS tournaments_count,
                    COALESCE(SUM(occupied_minutes), 0) AS occupied_minutes
                FROM (
                    SELECT t.sport_id, t.id AS tournament_id, 0::NUMERIC AS occupied_minutes
                    FROM eligible_tournaments t
                    WHERE @CourtId IS NULL
                      AND t.status <> 'cancelled'
                      AND t.start_date >= @FromDate AND t.start_date <= @ToDate
                    UNION ALL
                    SELECT
                        mp.sport_id,
                        mp.tournament_id,
                        CASE
                            WHEN mp.booking_start_utc IS NOT NULL AND mp.booking_end_utc IS NOT NULL
                                THEN EXTRACT(EPOCH FROM (mp.booking_end_utc - mp.booking_start_utc)) / 60.0
                            ELSE 0::NUMERIC
                        END AS occupied_minutes
                    FROM tour_matches_in_period mp
                    WHERE mp.is_valid_match = TRUE
                ) x
                GROUP BY sport_id
            ),
            sport_units AS (
                SELECT
                    b.sport_id,
                    b.is_valid,
                    CASE WHEN b.is_valid THEN b.total_price ELSE 0::NUMERIC END AS v,
                    COALESCE(p.gross_paid, 0) AS g,
                    COALESCE(p.refunds, 0) AS r,
                    COALESCE(p.net_paid, 0) AS n
                FROM bookings_in_period b
                LEFT JOIN booking_payments p ON p.booking_id = b.id

                UNION ALL

                SELECT sport_id, is_valid, v, g, r, n FROM tour_reg_units

                UNION ALL

                SELECT sport_id, is_valid, v, g, r, n FROM tour_match_units
            ),
            sport_fin AS (
                SELECT
                    sport_id,
                    " + CanonicalUnitAggregationColumns + @"
                FROM sport_units
                GROUP BY sport_id
            ),
            active_sport_ids AS (
                SELECT sport_id FROM booking_occ
                UNION SELECT sport_id FROM tour_occ
                UNION SELECT sport_id FROM sport_fin
            ),
            sport_rows AS (
                SELECT
                    s.id AS SportId,
                    s.name AS SportName,
                    FALSE AS IsEventsBucket,
                    COALESCE(bo.bookings_count, 0) AS BookingsCount,
                    COALESCE(toc.tournaments_count, 0) AS TournamentsCount,
                    0 AS EventsCount,
                    (COALESCE(bo.occupied_minutes, 0) + COALESCE(toc.occupied_minutes, 0)) AS OccupiedMinutes,
                    COALESCE(sf.valid_value, 0) AS ValidValueAmount,
                    COALESCE(sf.valid_gross_collected, 0) AS ValidGrossCollectedAmount,
                    COALESCE(sf.valid_refunds, 0) AS ValidRefundsAmount,
                    COALESCE(sf.valid_service_refund, 0) AS ValidServiceRefundAmount,
                    COALESCE(sf.valid_overpayment_refund, 0) AS ValidOverpaymentRefundAmount,
                    COALESCE(sf.valid_excess_refund, 0) AS ValidExcessRefundAmount,
                    COALESCE(sf.valid_net_applied, 0) AS ValidNetAppliedAmount,
                    COALESCE(sf.valid_net_collected, 0) AS ValidNetCollectedAmount,
                    COALESCE(sf.valid_outstanding_debt, 0) AS ValidOutstandingDebtAmount,
                    COALESCE(sf.valid_overpayment, 0) AS ValidOverpaymentAmount,
                    COALESCE(sf.cancelled_gross_collected, 0) AS CancelledGrossCollectedAmount,
                    COALESCE(sf.cancelled_refunds, 0) AS CancelledRefundsAmount,
                    COALESCE(sf.cancelled_net_retained, 0) AS CancelledNetRetainedAmount
                FROM active_sport_ids asi
                INNER JOIN sports s ON s.id = asi.sport_id
                LEFT JOIN booking_occ bo ON bo.sport_id = s.id
                LEFT JOIN tour_occ toc ON toc.sport_id = s.id
                LEFT JOIN sport_fin sf ON sf.sport_id = s.id
            ),
            events_in_period AS (
                SELECT
                    e.id,
                    (e.status <> 'cancelled') AS is_valid,
                    e.final_price,
                    EXTRACT(EPOCH FROM (e.end_time_utc - e.start_time_utc)) / 60.0 AS duration_minutes
                FROM events e
                LEFT JOIN event_court_counts ecc ON ecc.event_id = e.id
                WHERE @IncludeEvents = TRUE
                  AND @SportId IS NULL
                  AND e.complex_id = @ComplexId
                  AND e.deleted_at IS NULL
                  AND e.start_time_utc >= @StartUtc AND e.start_time_utc < @EndUtc
                  AND (@CourtId IS NULL OR (COALESCE(ecc.courts_count, 0) = 1 AND ecc.single_court_id = @CourtId))
            ),
            event_payments_agg AS (
                SELECT
                    ep.event_id,
                    COALESCE(SUM(ep.amount) FILTER (WHERE ep.amount > 0), 0) AS gross_paid,
                    COALESCE(ABS(SUM(ep.amount) FILTER (WHERE ep.amount < 0)), 0) AS refunds,
                    COALESCE(SUM(ep.amount), 0) AS net_paid
                FROM event_payments ep
                INNER JOIN events_in_period e ON e.id = ep.event_id
                WHERE ep.status = 'approved'
                GROUP BY ep.event_id
            ),
            event_units AS (
                SELECT
                    e.is_valid,
                    e.duration_minutes,
                    CASE WHEN e.is_valid THEN e.final_price ELSE 0::NUMERIC END AS v,
                    COALESCE(p.gross_paid, 0) AS g,
                    COALESCE(p.refunds, 0) AS r,
                    COALESCE(p.net_paid, 0) AS n
                FROM events_in_period e
                LEFT JOIN event_payments_agg p ON p.event_id = e.id
            ),
            events_bucket AS (
                SELECT
                    NULL::UUID AS SportId,
                    'Eventos' AS SportName,
                    TRUE AS IsEventsBucket,
                    0 AS BookingsCount,
                    0 AS TournamentsCount,
                    COUNT(*) FILTER (WHERE is_valid)::INT AS EventsCount,
                    COALESCE(SUM(duration_minutes) FILTER (WHERE is_valid), 0) AS OccupiedMinutes,
                    " + CanonicalUnitAggregationColumns + @"
                FROM event_units
            )
            SELECT * FROM sport_rows
            UNION ALL
            SELECT
                SportId,
                SportName,
                IsEventsBucket,
                BookingsCount,
                TournamentsCount,
                EventsCount,
                OccupiedMinutes,
                valid_value AS ValidValueAmount,
                valid_gross_collected AS ValidGrossCollectedAmount,
                valid_refunds AS ValidRefundsAmount,
                valid_service_refund AS ValidServiceRefundAmount,
                valid_overpayment_refund AS ValidOverpaymentRefundAmount,
                valid_excess_refund AS ValidExcessRefundAmount,
                valid_net_applied AS ValidNetAppliedAmount,
                valid_net_collected AS ValidNetCollectedAmount,
                valid_outstanding_debt AS ValidOutstandingDebtAmount,
                valid_overpayment AS ValidOverpaymentAmount,
                cancelled_gross_collected AS CancelledGrossCollectedAmount,
                cancelled_refunds AS CancelledRefundsAmount,
                cancelled_net_retained AS CancelledNetRetainedAmount
            FROM events_bucket
            WHERE EventsCount > 0 OR valid_value <> 0 OR valid_net_collected <> 0 OR cancelled_net_retained <> 0
            ORDER BY ValidNetCollectedAmount DESC, ValidValueAmount DESC, SportName ASC;";

        await using var conn = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await conn.QueryAsync<StatisticsSportAggRow>(new CommandDefinition(
            sql,
            BuildCommonParams(filter, filter.FromDate, filter.ToDate, filter.StartUtc, filter.EndUtcExclusive),
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<IReadOnlyList<StatisticsHeatmapRow>> GetDemandHeatmapAsync(
        StatisticsResolvedFilter filter,
        CancellationToken ct)
    {
        const string sql = $@"
            WITH
            regular_and_tournament_slots AS (
                SELECT
                    EXTRACT(DOW FROM (b.start_time_utc AT TIME ZONE '{ComplexTimeZone}'))::INT AS day_of_week,
                    EXTRACT(HOUR FROM (b.start_time_utc AT TIME ZONE '{ComplexTimeZone}'))::INT AS hour_slot,
                    EXTRACT(EPOCH FROM (b.end_time_utc - b.start_time_utc)) / 60.0 AS duration_minutes
                FROM bookings b
                WHERE b.complex_id = @ComplexId
                  AND b.deleted_at IS NULL
                  AND b.event_id IS NULL
                  AND b.status NOT IN ('blocked', 'cancelled', 'expired')
                  AND b.start_time_utc >= @StartUtc AND b.start_time_utc < @EndUtc
                  AND (@CourtId IS NULL OR b.court_id = @CourtId)
                  AND (@SportId IS NULL OR b.sport_id = @SportId)
                  AND (
                      (b.tournament_match_id IS NULL AND @IncludeBookings = TRUE)
                      OR (b.tournament_match_id IS NOT NULL AND @IncludeTournaments = TRUE)
                  )
            ),
            event_slots AS (
                SELECT
                    EXTRACT(DOW FROM (e.start_time_utc AT TIME ZONE '{ComplexTimeZone}'))::INT AS day_of_week,
                    EXTRACT(HOUR FROM (e.start_time_utc AT TIME ZONE '{ComplexTimeZone}'))::INT AS hour_slot,
                    EXTRACT(EPOCH FROM (e.end_time_utc - e.start_time_utc)) / 60.0 AS duration_minutes
                FROM events e
                WHERE @IncludeEvents = TRUE
                  AND @SportId IS NULL
                  AND e.complex_id = @ComplexId
                  AND e.deleted_at IS NULL
                  AND e.status <> 'cancelled'
                  AND e.start_time_utc >= @StartUtc AND e.start_time_utc < @EndUtc
                  AND (@CourtId IS NULL OR EXISTS (SELECT 1 FROM event_courts ec WHERE ec.event_id = e.id AND ec.court_id = @CourtId))
            ),
            all_slots AS (
                SELECT * FROM regular_and_tournament_slots
                UNION ALL
                SELECT * FROM event_slots
            )
            SELECT
                day_of_week AS DayOfWeek,
                hour_slot AS Hour,
                COUNT(*)::INT AS ActivitiesCount,
                COALESCE(SUM(duration_minutes), 0) AS OccupiedMinutes
            FROM all_slots
            GROUP BY day_of_week, hour_slot
            ORDER BY day_of_week ASC, hour_slot ASC;";

        await using var conn = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await conn.QueryAsync<StatisticsHeatmapRow>(new CommandDefinition(
            sql,
            BuildCommonParams(filter, filter.FromDate, filter.ToDate, filter.StartUtc, filter.EndUtcExclusive),
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<IReadOnlyList<StatisticsTournamentAggRow>> GetTournamentBreakdownAsync(
        StatisticsResolvedFilter filter,
        CancellationToken ct)
    {
        // Usa exactamente los mismos CTEs y filtros de período que Overview/CourtsSports para conciliación exacta al centavo.
        const string sql = @"
            WITH
            " + TournamentUnitsCtes + @",
            candidate_tournaments AS (
                SELECT id FROM eligible_tournaments
                WHERE @CourtId IS NULL AND start_date >= @FromDate AND start_date <= @ToDate
                UNION
                SELECT DISTINCT tournament_id AS id FROM tour_reg_units
                UNION
                SELECT DISTINCT tournament_id AS id FROM tour_match_units
            ),
            active_teams AS (
                SELECT tt.tournament_id, COUNT(*)::INT AS active_teams_count
                FROM tournament_teams tt
                INNER JOIN candidate_tournaments ct ON ct.id = tt.tournament_id
                WHERE tt.deleted_at IS NULL
                  AND tt.status <> 'withdrawn'
                GROUP BY tt.tournament_id
            ),
            reg_agg AS (
                SELECT
                    tournament_id,
                    COALESCE(SUM(v) FILTER (WHERE is_valid), 0) AS reg_valid_value,
                    COALESCE(SUM(n) FILTER (WHERE is_valid), 0) AS reg_valid_net_collected
                FROM tour_reg_units
                GROUP BY tournament_id
            ),
            match_agg AS (
                SELECT
                    tournament_id,
                    COALESCE(SUM(v) FILTER (WHERE is_valid), 0) AS match_valid_value,
                    COALESCE(SUM(n) FILTER (WHERE is_valid), 0) AS match_valid_net_collected
                FROM tour_match_units
                GROUP BY tournament_id
            ),
            combined_units AS (
                SELECT tournament_id, is_valid, v, g, r, n FROM tour_reg_units
                UNION ALL
                SELECT tournament_id, is_valid, v, g, r, n FROM tour_match_units
            ),
            tour_fin AS (
                SELECT
                    tournament_id,
                    " + CanonicalUnitAggregationColumns + @"
                FROM combined_units
                GROUP BY tournament_id
            )
            SELECT
                t.id AS TournamentId,
                t.name AS Name,
                t.sport_id AS SportId,
                s.name AS SportName,
                t.status AS Status,
                TO_CHAR(t.start_date, 'YYYY-MM-DD') AS StartDate,
                COALESCE(at.active_teams_count, 0) AS ActiveTeamsCount,
                COALESCE(ra.reg_valid_value, 0) AS RegistrationValidValueAmount,
                COALESCE(ma.match_valid_value, 0) AS MatchFeesValidValueAmount,
                COALESCE(ra.reg_valid_net_collected, 0) AS RegistrationValidNetCollectedAmount,
                COALESCE(ma.match_valid_net_collected, 0) AS MatchFeesValidNetCollectedAmount,
                COALESCE(tf.valid_gross_collected, 0) AS ValidGrossCollectedAmount,
                COALESCE(tf.valid_refunds, 0) AS ValidRefundsAmount,
                COALESCE(tf.valid_service_refund, 0) AS ValidServiceRefundAmount,
                COALESCE(tf.valid_overpayment_refund, 0) AS ValidOverpaymentRefundAmount,
                COALESCE(tf.valid_excess_refund, 0) AS ValidExcessRefundAmount,
                COALESCE(tf.valid_net_applied, 0) AS ValidNetAppliedAmount,
                COALESCE(tf.valid_net_collected, 0) AS ValidNetCollectedAmount,
                COALESCE(tf.valid_outstanding_debt, 0) AS ValidOutstandingDebtAmount,
                COALESCE(tf.valid_overpayment, 0) AS ValidOverpaymentAmount,
                COALESCE(tf.cancelled_gross_collected, 0) AS CancelledGrossCollectedAmount,
                COALESCE(tf.cancelled_refunds, 0) AS CancelledRefundsAmount,
                COALESCE(tf.cancelled_net_retained, 0) AS CancelledNetRetainedAmount
            FROM candidate_tournaments ct
            INNER JOIN tournaments t ON t.id = ct.id
            INNER JOIN sports s ON s.id = t.sport_id
            LEFT JOIN active_teams at ON at.tournament_id = t.id
            LEFT JOIN reg_agg ra ON ra.tournament_id = t.id
            LEFT JOIN match_agg ma ON ma.tournament_id = t.id
            LEFT JOIN tour_fin tf ON tf.tournament_id = t.id
            ORDER BY (t.status = 'cancelled') ASC, ValidNetCollectedAmount DESC, t.start_date DESC, t.name ASC;";

        await using var conn = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await conn.QueryAsync<StatisticsTournamentAggRow>(new CommandDefinition(
            sql,
            BuildCommonParams(filter, filter.FromDate, filter.ToDate, filter.StartUtc, filter.EndUtcExclusive),
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<IReadOnlyList<StatisticsEventAggRow>> GetEventBreakdownAsync(
        StatisticsResolvedFilter filter,
        CancellationToken ct)
    {
        const string sql = @"
            WITH
            event_court_counts AS (
                SELECT ec.event_id, COUNT(*)::INT AS courts_count, MIN(ec.court_id::text)::uuid AS single_court_id
                FROM event_courts ec
                GROUP BY ec.event_id
            ),
            events_in_period AS (
                SELECT
                    e.id,
                    e.title,
                    e.event_type,
                    e.status,
                    e.customer_id,
                    e.start_time_utc,
                    e.end_time_utc,
                    COALESCE(ecc.courts_count, 0) AS courts_count,
                    (e.base_cost + e.surcharge_amount) AS original_gross_value,
                    e.discount_amount AS original_discount,
                    e.final_price AS original_final_price
                FROM events e
                LEFT JOIN event_court_counts ecc ON ecc.event_id = e.id
                WHERE @IncludeEvents = TRUE
                  AND @SportId IS NULL
                  AND e.complex_id = @ComplexId
                  AND e.deleted_at IS NULL
                  AND e.start_time_utc >= @StartUtc AND e.start_time_utc < @EndUtc
                  AND (@CourtId IS NULL OR (COALESCE(ecc.courts_count, 0) = 1 AND ecc.single_court_id = @CourtId))
            ),
            event_payments_agg AS (
                SELECT
                    ep.event_id,
                    COALESCE(SUM(ep.amount) FILTER (WHERE ep.amount > 0), 0) AS gross_paid,
                    COALESCE(ABS(SUM(ep.amount) FILTER (WHERE ep.amount < 0)), 0) AS refunds,
                    COALESCE(SUM(ep.amount), 0) AS net_paid
                FROM event_payments ep
                INNER JOIN events_in_period eip ON eip.id = ep.event_id
                WHERE ep.status = 'approved'
                GROUP BY ep.event_id
            )
            SELECT
                e.id AS EventId,
                e.title AS Title,
                e.event_type AS EventType,
                e.status AS Status,
                c.name AS CustomerName,
                e.start_time_utc AS StartTimeUtc,
                e.end_time_utc AS EndTimeUtc,
                e.courts_count AS CourtsCount,
                e.original_gross_value AS OriginalGrossValueAmount,
                e.original_discount AS OriginalDiscountAmount,
                e.original_final_price AS OriginalFinalPrice,
                COALESCE(ep.gross_paid, 0) AS GrossCollectedAmount,
                COALESCE(ep.refunds, 0) AS RefundsAmount,
                COALESCE(ep.net_paid, 0) AS NetCollectedAmount
            FROM events_in_period e
            INNER JOIN customers c ON c.id = e.customer_id
            LEFT JOIN event_payments_agg ep ON ep.event_id = e.id
            ORDER BY (e.status = 'cancelled') ASC, e.start_time_utc DESC, e.title ASC;";

        await using var conn = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await conn.QueryAsync<StatisticsEventAggRow>(new CommandDefinition(
            sql,
            BuildCommonParams(filter, filter.FromDate, filter.ToDate, filter.StartUtc, filter.EndUtcExclusive),
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<(int NewCustomersCount, IReadOnlyList<StatisticsCustomerMetricsRow> Customers)> GetCustomerMetricsAsync(
        StatisticsResolvedFilter filter,
        CancellationToken ct)
    {
        const string newCustomersSql = @"
            SELECT COUNT(*)::INT
            FROM customers
            WHERE complex_id = @ComplexId
              AND deleted_at IS NULL
              AND created_at >= @StartUtc
              AND created_at < @EndUtc;";

        const string customersSql = @"
            WITH
            event_court_counts AS (
                SELECT ec.event_id, COUNT(*)::INT AS courts_count, MIN(ec.court_id::text)::uuid AS single_court_id
                FROM event_courts ec
                GROUP BY ec.event_id
            ),
            b_in_period AS (
                SELECT
                    b.id,
                    b.customer_id,
                    (b.status NOT IN ('cancelled', 'expired')) AS is_valid,
                    b.total_price,
                    b.start_time_utc
                FROM bookings b
                WHERE @IncludeBookings = TRUE
                  AND b.complex_id = @ComplexId
                  AND b.deleted_at IS NULL
                  AND b.event_id IS NULL
                  AND b.tournament_match_id IS NULL
                  AND b.status <> 'blocked'
                  AND b.customer_id IS NOT NULL
                  AND b.start_time_utc >= @StartUtc AND b.start_time_utc < @EndUtc
                  AND (@CourtId IS NULL OR b.court_id = @CourtId)
                  AND (@SportId IS NULL OR b.sport_id = @SportId)
            ),
            b_payments AS (
                SELECT
                    p.booking_id,
                    COALESCE(SUM(p.amount) FILTER (WHERE p.amount > 0), 0) AS gross_paid,
                    COALESCE(ABS(SUM(p.amount) FILTER (WHERE p.amount < 0)), 0) AS refunds,
                    COALESCE(SUM(p.amount), 0) AS net_paid
                FROM payments p
                INNER JOIN b_in_period b ON b.id = p.booking_id
                WHERE p.status = 'approved'
                GROUP BY p.booking_id
            ),
            e_in_period AS (
                SELECT
                    e.id,
                    e.customer_id,
                    (e.status <> 'cancelled') AS is_valid,
                    e.final_price,
                    e.start_time_utc
                FROM events e
                LEFT JOIN event_court_counts ecc ON ecc.event_id = e.id
                WHERE @IncludeEvents = TRUE
                  AND @SportId IS NULL
                  AND e.complex_id = @ComplexId
                  AND e.deleted_at IS NULL
                  AND e.start_time_utc >= @StartUtc AND e.start_time_utc < @EndUtc
                  AND (@CourtId IS NULL OR (COALESCE(ecc.courts_count, 0) = 1 AND ecc.single_court_id = @CourtId))
            ),
            e_payments AS (
                SELECT
                    ep.event_id,
                    COALESCE(SUM(ep.amount) FILTER (WHERE ep.amount > 0), 0) AS gross_paid,
                    COALESCE(ABS(SUM(ep.amount) FILTER (WHERE ep.amount < 0)), 0) AS refunds,
                    COALESCE(SUM(ep.amount), 0) AS net_paid
                FROM event_payments ep
                INNER JOIN e_in_period e ON e.id = ep.event_id
                WHERE ep.status = 'approved'
                GROUP BY ep.event_id
            ),
            customer_units AS (
                SELECT
                    b.customer_id,
                    'booking' AS kind,
                    b.is_valid,
                    b.start_time_utc,
                    CASE WHEN b.is_valid THEN b.total_price ELSE 0::NUMERIC END AS v,
                    COALESCE(p.gross_paid, 0) AS g,
                    COALESCE(p.refunds, 0) AS r,
                    COALESCE(p.net_paid, 0) AS n
                FROM b_in_period b
                LEFT JOIN b_payments p ON p.booking_id = b.id

                UNION ALL

                SELECT
                    e.customer_id,
                    'event' AS kind,
                    e.is_valid,
                    e.start_time_utc,
                    CASE WHEN e.is_valid THEN e.final_price ELSE 0::NUMERIC END AS v,
                    COALESCE(p.gross_paid, 0) AS g,
                    COALESCE(p.refunds, 0) AS r,
                    COALESCE(p.net_paid, 0) AS n
                FROM e_in_period e
                LEFT JOIN e_payments p ON p.event_id = e.id
            ),
            customer_agg AS (
                SELECT
                    customer_id,
                    COUNT(*) FILTER (WHERE kind = 'booking' AND is_valid)::INT AS bookings_count,
                    COUNT(*) FILTER (WHERE kind = 'event' AND is_valid)::INT AS events_count,
                    MAX(start_time_utc) FILTER (WHERE is_valid) AS last_activity_at,
                    " + CanonicalUnitAggregationColumns + @"
                FROM customer_units
                GROUP BY customer_id
            )
            SELECT
                c.id AS CustomerId,
                c.name AS CustomerName,
                c.customer_type AS CustomerType,
                ca.bookings_count AS BookingsCount,
                ca.events_count AS EventsCount,
                ca.valid_value AS ValidValueAmount,
                ca.valid_net_applied AS ValidNetAppliedAmount,
                ca.valid_net_collected AS ValidNetCollectedAmount,
                ca.valid_outstanding_debt AS ValidOutstandingDebtAmount,
                ca.valid_service_refund AS ValidServiceRefundAmount,
                ca.valid_overpayment AS ValidOverpaymentAmount,
                ca.valid_excess_refund AS ValidExcessRefundAmount,
                ca.cancelled_net_retained AS CancelledNetRetainedAmount,
                ca.last_activity_at AS LastActivityAt
            FROM customer_agg ca
            INNER JOIN customers c ON c.id = ca.customer_id AND c.complex_id = @ComplexId AND c.deleted_at IS NULL
            WHERE (ca.bookings_count + ca.events_count) > 0
            ORDER BY ca.valid_net_collected DESC, (ca.bookings_count + ca.events_count) DESC, LOWER(c.name) ASC;";

        var p = BuildCommonParams(filter, filter.FromDate, filter.ToDate, filter.StartUtc, filter.EndUtcExclusive);
        await using var conn = await _connectionFactory.CreateConnectionAsync(ct);

        var newCount = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            newCustomersSql,
            new { filter.ComplexId, StartUtc = filter.StartUtc, EndUtc = filter.EndUtcExclusive },
            cancellationToken: ct));

        var rows = (await conn.QueryAsync<StatisticsCustomerMetricsRow>(new CommandDefinition(
            customersSql,
            p,
            cancellationToken: ct))).AsList();

        return (newCount, rows);
    }

    public async Task<(StatisticsCouponsSummaryRow Summary, IReadOnlyList<StatisticsTopCouponRow> TopCoupons)> GetCouponMetricsAsync(
        StatisticsResolvedFilter filter,
        CancellationToken ct)
    {
        const string summarySql = @"
            WITH
            event_court_counts AS (
                SELECT ec.event_id, COUNT(*)::INT AS courts_count, MIN(ec.court_id::text)::uuid AS single_court_id
                FROM event_courts ec
                GROUP BY ec.event_id
            ),
            redemption_stats AS (
                SELECT
                    COUNT(*) FILTER (WHERE cr.status = 'applied')::INT AS active_redemptions,
                    COUNT(*) FILTER (WHERE cr.status = 'released')::INT AS released_redemptions,
                    COUNT(*) FILTER (WHERE cr.status = 'applied' AND cr.final_price = 0)::INT AS fully_bonified_count,
                    COALESCE(SUM(cr.discount_applied) FILTER (WHERE cr.status = 'applied'), 0) AS coupon_discount_amount
                FROM coupon_redemptions cr
                INNER JOIN bookings b ON b.id = cr.booking_id AND b.deleted_at IS NULL
                WHERE @IncludeBookings = TRUE
                  AND cr.complex_id = @ComplexId
                  AND cr.deleted_at IS NULL
                  AND b.start_time_utc >= @StartUtc AND b.start_time_utc < @EndUtc
                  AND (@CourtId IS NULL OR b.court_id = @CourtId)
                  AND (@SportId IS NULL OR b.sport_id = @SportId)
            ),
            quick_stats AS (
                SELECT
                    COALESCE(SUM(GREATEST(0, COALESCE(b.original_price, b.total_price) - b.total_price - b.coupon_discount_amount)), 0) AS quick_discount_amount
                FROM bookings b
                WHERE @IncludeBookings = TRUE
                  AND b.complex_id = @ComplexId
                  AND b.deleted_at IS NULL
                  AND b.event_id IS NULL
                  AND b.tournament_match_id IS NULL
                  AND b.status NOT IN ('blocked', 'cancelled', 'expired')
                  AND b.start_time_utc >= @StartUtc AND b.start_time_utc < @EndUtc
                  AND (@CourtId IS NULL OR b.court_id = @CourtId)
                  AND (@SportId IS NULL OR b.sport_id = @SportId)
            ),
            event_discounts AS (
                SELECT COALESCE(SUM(e.discount_amount), 0) AS event_discount_amount
                FROM events e
                LEFT JOIN event_court_counts ecc ON ecc.event_id = e.id
                WHERE @IncludeEvents = TRUE
                  AND @SportId IS NULL
                  AND e.complex_id = @ComplexId
                  AND e.deleted_at IS NULL
                  AND e.status <> 'cancelled'
                  AND e.start_time_utc >= @StartUtc AND e.start_time_utc < @EndUtc
                  AND (@CourtId IS NULL OR (COALESCE(ecc.courts_count, 0) = 1 AND ecc.single_court_id = @CourtId))
            )
            SELECT
                rs.active_redemptions AS ActiveRedemptionsCount,
                rs.released_redemptions AS ReleasedRedemptionsCount,
                rs.fully_bonified_count AS FullyBonifiedBookingsCount,
                rs.coupon_discount_amount AS TotalCouponDiscountAmount,
                qs.quick_discount_amount AS TotalQuickDiscountAmount,
                ed.event_discount_amount AS TotalEventDiscountAmount
            FROM redemption_stats rs
            CROSS JOIN quick_stats qs
            CROSS JOIN event_discounts ed;";

        const string topCouponsSql = @"
            SELECT
                c.id AS CouponId,
                c.code AS Code,
                c.name AS Name,
                c.discount_type AS DiscountType,
                c.discount_value AS DiscountValue,
                CASE
                    WHEN c.cancelled_at IS NOT NULL THEN 'cancelled'
                    WHEN c.exhausted_at IS NOT NULL THEN 'exhausted'
                    WHEN c.valid_until IS NOT NULL AND c.valid_until < NOW() THEN 'expired'
                    WHEN c.valid_from > NOW() THEN 'scheduled'
                    ELSE 'active'
                END AS EffectiveStatus,
                COUNT(*)::INT AS RedemptionsCount,
                COUNT(*) FILTER (WHERE cr.final_price = 0)::INT AS FullyBonifiedCount,
                COALESCE(SUM(cr.discount_applied), 0) AS TotalDiscountAmount,
                COALESCE(SUM(cr.final_price), 0) AS NetFinalPriceGenerated
            FROM coupon_redemptions cr
            INNER JOIN coupons c ON c.id = cr.coupon_id AND c.complex_id = @ComplexId AND c.deleted_at IS NULL
            INNER JOIN bookings b ON b.id = cr.booking_id AND b.deleted_at IS NULL
            WHERE @IncludeBookings = TRUE
              AND cr.complex_id = @ComplexId
              AND cr.deleted_at IS NULL
              AND cr.status = 'applied'
              AND b.start_time_utc >= @StartUtc AND b.start_time_utc < @EndUtc
              AND (@CourtId IS NULL OR b.court_id = @CourtId)
              AND (@SportId IS NULL OR b.sport_id = @SportId)
            GROUP BY c.id, c.code, c.name, c.discount_type, c.discount_value, c.cancelled_at, c.exhausted_at, c.valid_until, c.valid_from
            ORDER BY TotalDiscountAmount DESC, RedemptionsCount DESC, c.code ASC
            LIMIT 10;";

        var p = BuildCommonParams(filter, filter.FromDate, filter.ToDate, filter.StartUtc, filter.EndUtcExclusive);
        await using var conn = await _connectionFactory.CreateConnectionAsync(ct);

        var summary = await conn.QuerySingleAsync<StatisticsCouponsSummaryRow>(new CommandDefinition(summarySql, p, cancellationToken: ct));
        var top = (await conn.QueryAsync<StatisticsTopCouponRow>(new CommandDefinition(topCouponsSql, p, cancellationToken: ct))).AsList();

        return (summary, top);
    }
}
