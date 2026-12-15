using System.Data;
using System.Data.Common;
using Dapper;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Bookings.Models.Dtos;
using MultiSport.Api.Features.Bookings.Models.Entities;
using MultiSport.Api.Features.Coupons.Repositories;

namespace MultiSport.Api.Features.Bookings.Repositories;

public sealed class BookingRepository : IBookingRepository
{
    private readonly IDbConnectionFactory _connectionFactory;
    private readonly ICouponRepository _couponRepository;

    private sealed record CourtOperatingSlotRow(
        Guid SportId,
        int DayOfWeek,
        TimeOnly StartTime,
        TimeOnly EndTime,
        decimal Price,
        int DurationMinutes
    );

    public BookingRepository(IDbConnectionFactory connectionFactory, ICouponRepository? couponRepository = null)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        _couponRepository = couponRepository ?? new CouponRepository(_connectionFactory);
    }

    private sealed record ComplexCourtOperatingSlotRow(
        Guid CourtId,
        Guid SportId,
        int DayOfWeek,
        TimeOnly StartTime,
        TimeOnly EndTime,
        decimal Price,
        int DurationMinutes
    );

    public async Task<IReadOnlyList<DailyGridCourtItem>> GetComplexCourtsWithSportsAsync(Guid complexId, CancellationToken ct)
    {
        const string sql = @"
            SELECT 
                c.id AS CourtId,
                c.name AS CourtName,
                c.surface_type AS Surface,
                c.is_covered AS IsIndoor,
                cs.sport_id AS SportId,
                s.name AS SportName,
                cs.duration_minutes AS DurationMinutes,
                cs.base_price AS BasePrice
            FROM courts c
            JOIN courts_sports cs ON cs.court_id = c.id
            JOIN sports s ON s.id = cs.sport_id
            WHERE c.complex_id = @ComplexId 
              AND c.deleted_at IS NULL 
              AND s.deleted_at IS NULL 
              AND s.is_active = TRUE
            ORDER BY c.name ASC, s.name ASC;";

        const string operatingRulesSql = @"
            SELECT
                cs.court_id AS CourtId,
                cs.sport_id AS SportId,
                cpr.day_of_week AS DayOfWeek,
                cpr.start_time AS StartTime,
                cpr.end_time AS EndTime,
                cpr.price AS Price,
                cpr.duration_minutes AS DurationMinutes
            FROM court_pricing_rules cpr
            JOIN courts_sports cs ON cs.id = cpr.court_sport_id
            JOIN courts c ON c.id = cs.court_id
            WHERE c.complex_id = @ComplexId
              AND c.deleted_at IS NULL
            ORDER BY cpr.day_of_week ASC, cpr.start_time ASC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<dynamic>(new CommandDefinition(sql, new { ComplexId = complexId }, cancellationToken: ct));
        var ruleRows = await connection.QueryAsync<ComplexCourtOperatingSlotRow>(new CommandDefinition(
            operatingRulesSql,
            new { ComplexId = complexId },
            cancellationToken: ct));

        var windowsByCourt = ruleRows
            .GroupBy(r => r.CourtId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<GridOperatingWindowItem>)g.Select(r => new GridOperatingWindowItem(
                    r.SportId,
                    r.DayOfWeek,
                    r.StartTime.ToString("HH:mm"),
                    r.EndTime == TimeOnly.MinValue && r.StartTime > TimeOnly.MinValue
                        ? "24:00"
                        : r.EndTime.ToString("HH:mm"),
                    r.Price,
                    r.DurationMinutes
                )).ToList());

        var courtMap = new Dictionary<Guid, (DailyGridCourtItem Court, List<GridSportItem> Sports)>();

        foreach (var row in rows)
        {
            Guid courtId = row.courtid;
            if (!courtMap.TryGetValue(courtId, out var entry))
            {
                var court = new DailyGridCourtItem(
                    courtId,
                    (string)row.courtname,
                    (string)row.surface,
                    (bool)row.isindoor,
                    Array.Empty<GridSportItem>(),
                    Array.Empty<GridBookingItem>(),
                    Array.Empty<GridOperatingWindowItem>()
                );
                entry = (court, new List<GridSportItem>());
                courtMap[courtId] = entry;
            }

            entry.Sports.Add(new GridSportItem(
                (Guid)row.sportid,
                (string)row.sportname,
                (int)row.durationminutes,
                (decimal)row.baseprice
            ));
        }

        return courtMap.Values.Select(v => v.Court with
        {
            Sports = v.Sports,
            OperatingWindows = windowsByCourt.TryGetValue(v.Court.CourtId, out var windows)
                ? windows
                : Array.Empty<GridOperatingWindowItem>()
        }).ToList();
    }

    public async Task<IReadOnlyList<GridBookingItem>> GetBookingsForDateRangeAsync(
        Guid complexId,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        CancellationToken ct)
    {
        const string sql = @"
            WITH range_bookings AS (
                SELECT id, recurring_group_id
                FROM bookings
                WHERE complex_id = @ComplexId
                  AND start_time_utc < @EndUtc
                  AND end_time_utc > @StartUtc
                  AND deleted_at IS NULL
                  AND status NOT IN ('cancelled', 'expired')
            ),
            series_stats AS (
                SELECT
                    b2.id,
                    ROW_NUMBER() OVER (
                        PARTITION BY b2.recurring_group_id
                        ORDER BY b2.start_time_utc ASC, b2.created_at ASC, b2.id ASC
                    )::int AS series_position,
                    COUNT(*) OVER (PARTITION BY b2.recurring_group_id)::int AS series_total
                FROM bookings b2
                WHERE b2.complex_id = @ComplexId
                  AND b2.deleted_at IS NULL
                  AND b2.status NOT IN ('cancelled', 'expired')
                  AND b2.recurring_group_id IN (
                      SELECT DISTINCT recurring_group_id
                      FROM range_bookings
                      WHERE recurring_group_id IS NOT NULL
                  )
            )
            SELECT 
                b.id AS Id,
                b.court_id AS CourtId,
                b.sport_id AS SportId,
                s.name AS SportName,
                b.customer_name AS CustomerName,
                b.customer_phone AS CustomerPhone,
                b.start_time_utc AS StartTimeUtc,
                b.end_time_utc AS EndTimeUtc,
                b.total_price AS TotalPrice,
                b.deposit_amount AS DepositAmount,
                b.status AS Status,
                b.is_recurring AS IsRecurring,
                b.recurring_group_id AS RecurringGroupId,
                ss.series_position AS SeriesPosition,
                ss.series_total AS SeriesTotal,
                COALESCE(ss.series_position = ss.series_total, FALSE) AS IsLastInSeries,
                b.notes AS Notes,
                b.tournament_match_id AS TournamentMatchId,
                tm.tournament_id AS TournamentId,
                t.name AS TournamentName,
                b.event_id AS EventId,
                ev.title AS EventTitle,
                b.original_price AS OriginalPrice,
                b.coupon_code_snapshot AS CouponCodeSnapshot,
                b.coupon_discount_amount AS CouponDiscountAmount
            FROM bookings b
            JOIN range_bookings rb ON rb.id = b.id
            JOIN sports s ON s.id = b.sport_id
            LEFT JOIN series_stats ss ON ss.id = b.id
            LEFT JOIN tournament_matches tm ON tm.id = b.tournament_match_id AND tm.deleted_at IS NULL
            LEFT JOIN tournaments t ON t.id = tm.tournament_id AND t.deleted_at IS NULL
            LEFT JOIN events ev ON ev.id = b.event_id AND ev.deleted_at IS NULL
            ORDER BY b.start_time_utc ASC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var bookings = await connection.QueryAsync<GridBookingItem>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, StartUtc = startUtc, EndUtc = endUtc },
            cancellationToken: ct));

        return bookings.AsList();
    }

    public async Task<IReadOnlyList<RecurringBookingRule>> GetActiveRecurringRulesForDayAsync(
        Guid complexId,
        int dayOfWeek,
        CancellationToken ct)
    {
        var previousDayOfWeek = (dayOfWeek + 6) % 7;

        const string sql = @"
            SELECT 
                id AS Id,
                complex_id AS ComplexId,
                court_id AS CourtId,
                sport_id AS SportId,
                customer_id AS CustomerId,
                customer_name AS CustomerName,
                customer_phone AS CustomerPhone,
                day_of_week AS DayOfWeek,
                start_time AS StartTime,
                end_time AS EndTime,
                price AS Price,
                is_active AS IsActive,
                notes AS Notes,
                created_at AS CreatedAt,
                created_by AS CreatedBy,
                updated_at AS UpdatedAt,
                updated_by AS UpdatedBy,
                deleted_at AS DeletedAt,
                deleted_by AS DeletedBy
            FROM recurring_booking_rules
            WHERE complex_id = @ComplexId
              AND is_active = TRUE
              AND generation_mode = 'legacy_infinite'
              AND deleted_at IS NULL
              AND (
                  day_of_week = @DayOfWeek
                  OR (day_of_week = @PreviousDayOfWeek AND end_time < start_time AND end_time > '00:00:00'::time)
              );";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rules = await connection.QueryAsync<RecurringBookingRule>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, DayOfWeek = dayOfWeek, PreviousDayOfWeek = previousDayOfWeek },
            cancellationToken: ct));

        return rules.AsList();
    }

    public async Task<BookingResponse?> GetBookingDetailByIdAsync(Guid bookingId, Guid complexId, CancellationToken ct)
    {
        const string bookingSql = @"
            SELECT 
                b.id AS Id,
                b.complex_id AS ComplexId,
                b.court_id AS CourtId,
                c.name AS CourtName,
                b.sport_id AS SportId,
                s.name AS SportName,
                b.customer_id AS CustomerId,
                b.customer_name AS CustomerName,
                b.customer_phone AS CustomerPhone,
                b.customer_email AS CustomerEmail,
                b.start_time_utc AS StartTimeUtc,
                b.end_time_utc AS EndTimeUtc,
                b.total_price AS TotalPrice,
                b.deposit_amount AS DepositAmount,
                (b.total_price - b.deposit_amount) AS Balance,
                b.status AS Status,
                b.is_recurring AS IsRecurring,
                b.recurring_group_id AS RecurringGroupId,
                b.notes AS Notes,
                b.created_at AS CreatedAt,
                b.tournament_match_id AS TournamentMatchId,
                tm.tournament_id AS TournamentId,
                t.name AS TournamentName,
                b.event_id AS EventId,
                ev.title AS EventTitle,
                b.original_price AS OriginalPrice,
                b.quick_discount_percent AS QuickDiscountPercent,
                b.coupon_id AS CouponId,
                b.coupon_code_snapshot AS CouponCodeSnapshot,
                b.coupon_discount_amount AS CouponDiscountAmount
            FROM bookings b
            JOIN courts c ON c.id = b.court_id
            JOIN sports s ON s.id = b.sport_id
            LEFT JOIN tournament_matches tm ON tm.id = b.tournament_match_id AND tm.deleted_at IS NULL
            LEFT JOIN tournaments t ON t.id = tm.tournament_id AND t.deleted_at IS NULL
            LEFT JOIN events ev ON ev.id = b.event_id AND ev.deleted_at IS NULL
            WHERE b.id = @BookingId 
              AND b.complex_id = @ComplexId
              AND b.deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var row = await connection.QuerySingleOrDefaultAsync<dynamic>(new CommandDefinition(
            bookingSql,
            new { BookingId = bookingId, ComplexId = complexId },
            cancellationToken: ct));

        if (row is null)
        {
            return null;
        }

        var payments = await GetPaymentsByBookingIdInternalAsync(connection, bookingId, ct);
        Guid? recurringGroupId = (Guid?)row.recurringgroupid;
        RecurringSeriesInfoResponse? seriesInfo = null;
        if (recurringGroupId.HasValue)
        {
            seriesInfo = await GetSeriesInfoInternalAsync(
                connection,
                complexId,
                recurringGroupId.Value,
                bookingId,
                (DateTimeOffset)row.starttimeutc,
                (string)row.status,
                ct);
        }

        return new BookingResponse(
            (Guid)row.id,
            (Guid)row.complexid,
            (Guid)row.courtid,
            (string)row.courtname,
            (Guid)row.sportid,
            (string)row.sportname,
            (Guid?)row.customerid,
            (string)row.customername,
            (string)row.customerphone,
            (string?)row.customeremail,
            (DateTimeOffset)row.starttimeutc,
            (DateTimeOffset)row.endtimeutc,
            (decimal)row.totalprice,
            (decimal)row.depositamount,
            (decimal)row.balance,
            (string)row.status,
            (bool)row.isrecurring,
            recurringGroupId,
            (string?)row.notes,
            (DateTimeOffset)row.createdat,
            payments,
            (Guid?)row.tournamentmatchid,
            (Guid?)row.tournamentid,
            (string?)row.tournamentname,
            (Guid?)row.eventid,
            (string?)row.eventtitle,
            seriesInfo,
            null,
            (decimal?)row.originalprice,
            (int?)row.quickdiscountpercent,
            (Guid?)row.couponid,
            (string?)row.couponcodesnapshot,
            (decimal)(row.coupondiscountamount ?? 0m)
        );
    }

    public async Task<Booking?> GetBookingEntityByIdAsync(Guid bookingId, Guid complexId, CancellationToken ct)
    {
        const string sql = @"
            SELECT 
                id AS Id,
                complex_id AS ComplexId,
                court_id AS CourtId,
                sport_id AS SportId,
                customer_id AS CustomerId,
                customer_name AS CustomerName,
                customer_phone AS CustomerPhone,
                customer_email AS CustomerEmail,
                start_time_utc AS StartTimeUtc,
                end_time_utc AS EndTimeUtc,
                total_price AS TotalPrice,
                deposit_amount AS DepositAmount,
                status AS Status,
                expires_at_utc AS ExpiresAtUtc,
                is_recurring AS IsRecurring,
                recurring_group_id AS RecurringGroupId,
                tournament_match_id AS TournamentMatchId,
                event_id AS EventId,
                notes AS Notes,
                created_at AS CreatedAt,
                created_by AS CreatedBy,
                updated_at AS UpdatedAt,
                updated_by AS UpdatedBy,
                deleted_at AS DeletedAt,
                deleted_by AS DeletedBy
            FROM bookings
            WHERE id = @BookingId 
              AND complex_id = @ComplexId
              AND deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<Booking>(new CommandDefinition(
            sql,
            new { BookingId = bookingId, ComplexId = complexId },
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<PaymentResponse>> GetPaymentsByBookingIdAsync(Guid bookingId, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await GetPaymentsByBookingIdInternalAsync(connection, bookingId, ct);
    }

    private static async Task<IReadOnlyList<PaymentResponse>> GetPaymentsByBookingIdInternalAsync(
        DbConnection connection,
        Guid bookingId,
        CancellationToken ct)
    {
        const string sql = @"
            SELECT 
                id AS Id,
                booking_id AS BookingId,
                amount AS Amount,
                payment_method AS PaymentMethod,
                payment_type AS PaymentType,
                status AS Status,
                receipt_url AS ReceiptUrl,
                notes AS Notes,
                created_at AS CreatedAt
            FROM payments
            WHERE booking_id = @BookingId
            ORDER BY created_at ASC;";

        var payments = await connection.QueryAsync<PaymentResponse>(new CommandDefinition(
            sql,
            new { BookingId = bookingId },
            cancellationToken: ct));

        return payments.AsList();
    }

    private static async Task<bool> LockCourtsInDeterministicOrderAsync(
        DbConnection connection,
        DbTransaction transaction,
        Guid complexId,
        IEnumerable<Guid> courtIds,
        CancellationToken ct)
    {
        var distinctOrderedIds = courtIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .OrderBy(id => id)
            .ToArray();

        if (distinctOrderedIds.Length == 0)
        {
            return false;
        }

        const string lockSql = @"
            SELECT id
            FROM courts
            WHERE id = ANY(@CourtIds)
              AND complex_id = @ComplexId
              AND deleted_at IS NULL
              AND is_active = TRUE
            ORDER BY id ASC
            FOR UPDATE;";

        var lockedIds = (await connection.QueryAsync<Guid>(new CommandDefinition(
            lockSql,
            new { CourtIds = distinctOrderedIds, ComplexId = complexId },
            transaction: transaction,
            cancellationToken: ct))).AsList();

        return lockedIds.Count == distinctOrderedIds.Length;
    }

    private static async Task<List<CourtOperatingSlotRow>> GetCourtOperatingRulesInternalAsync(
        DbConnection connection,
        DbTransaction transaction,
        Guid courtId,
        CancellationToken ct)
    {
        const string sql = @"
            SELECT
                cs.sport_id AS SportId,
                cpr.day_of_week AS DayOfWeek,
                cpr.start_time AS StartTime,
                cpr.end_time AS EndTime,
                cpr.price AS Price,
                cpr.duration_minutes AS DurationMinutes
            FROM court_pricing_rules cpr
            JOIN courts_sports cs ON cs.id = cpr.court_sport_id
            WHERE cs.court_id = @CourtId
            ORDER BY cpr.day_of_week ASC, cpr.start_time ASC;";

        var rows = await connection.QueryAsync<CourtOperatingSlotRow>(new CommandDefinition(
            sql,
            new { CourtId = courtId },
            transaction: transaction,
            cancellationToken: ct));

        return rows.AsList();
    }

    private static async Task<List<Guid>> GetCourtSportIdsInternalAsync(
        DbConnection connection,
        DbTransaction transaction,
        Guid courtId,
        CancellationToken ct)
    {
        const string sql = @"
            SELECT sport_id
            FROM courts_sports
            WHERE court_id = @CourtId;";

        var sportIds = await connection.QueryAsync<Guid>(new CommandDefinition(
            sql,
            new { CourtId = courtId },
            transaction: transaction,
            cancellationToken: ct));

        return sportIds.AsList();
    }

    private static async Task<List<RecurringBookingRule>> GetActiveRecurringRulesForCourtInternalAsync(
        DbConnection connection,
        DbTransaction transaction,
        Guid complexId,
        Guid courtId,
        CancellationToken ct)
    {
        const string sql = @"
            SELECT 
                id AS Id,
                complex_id AS ComplexId,
                court_id AS CourtId,
                sport_id AS SportId,
                customer_id AS CustomerId,
                customer_name AS CustomerName,
                customer_phone AS CustomerPhone,
                day_of_week AS DayOfWeek,
                start_time AS StartTime,
                end_time AS EndTime,
                price AS Price,
                is_active AS IsActive,
                notes AS Notes,
                created_at AS CreatedAt,
                created_by AS CreatedBy,
                updated_at AS UpdatedAt,
                updated_by AS UpdatedBy,
                deleted_at AS DeletedAt,
                deleted_by AS DeletedBy
            FROM recurring_booking_rules
            WHERE complex_id = @ComplexId
              AND court_id = @CourtId
              AND is_active = TRUE
              AND generation_mode = 'legacy_infinite'
              AND deleted_at IS NULL;";

        var rules = await connection.QueryAsync<RecurringBookingRule>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, CourtId = courtId },
            transaction: transaction,
            cancellationToken: ct));

        return rules.AsList();
    }

    private static string FormatSliceTime(TimeSpan ts) =>
        ts >= ComplexTimeHelper.EndOfDayTimeSpan
            ? "24:00"
            : $"{(int)ts.TotalHours:D2}:{ts.Minutes:D2}";

    private static BookingWriteResult? ValidateOperatingScheduleAndRecurringRules(
        DateTimeOffset startTimeUtc,
        DateTimeOffset endTimeUtc,
        bool isBlock,
        Guid sportId,
        IReadOnlyList<Guid> courtSportIds,
        IReadOnlyList<CourtOperatingSlotRow> operatingRules,
        IReadOnlyList<RecurringBookingRule> activeRecurringRules)
    {
        if (!isBlock && !courtSportIds.Contains(sportId))
        {
            return new BookingWriteResult(
                BookingWriteStatus.SportNotAvailableOnCourt,
                "La disciplina seleccionada no se encuentra habilitada en esta cancha.");
        }

        var slices = ComplexTimeHelper.SplitIntoComplexLocalDaySlices(startTimeUtc, endTimeUtc);
        if (slices.Count == 0)
        {
            return new BookingWriteResult(
                BookingWriteStatus.OutsideOperatingHours,
                "El rango horario solicitado es inválido.");
        }

        if (slices.Count > 1)
        {
            for (var i = 0; i < slices.Count - 1; i++)
            {
                if (slices[i].SliceEnd != ComplexTimeHelper.EndOfDayTimeSpan ||
                    slices[i + 1].SliceStart != TimeSpan.Zero)
                {
                    return new BookingWriteResult(
                        BookingWriteStatus.OutsideOperatingHours,
                        "El rango que cruza medianoche debe mantener continuidad operativa ininterrumpida entre el cierre a las 24:00 y la apertura a las 00:00 del día siguiente.");
                }
            }
        }

        foreach (var slice in slices)
        {
            var dayRules = isBlock
                ? operatingRules.Where(r => r.DayOfWeek == slice.DayOfWeek)
                : operatingRules.Where(r => r.DayOfWeek == slice.DayOfWeek && r.SportId == sportId);

            var availableIntervals = dayRules.Select(r => (
                Start: r.StartTime.ToTimeSpan(),
                End: ComplexTimeHelper.NormalizeEndTimeSpan(r.EndTime)
            ));

            var isCovered = ComplexTimeHelper.IsSliceCoveredByContinuousIntervals(
                slice.SliceStart,
                slice.SliceEnd,
                availableIntervals);

            if (!isCovered)
            {
                var dayName = ComplexTimeHelper.GetDayOfWeekName(slice.DayOfWeek);
                var startLabel = FormatSliceTime(slice.SliceStart);
                var endLabel = FormatSliceTime(slice.SliceEnd);
                var message = isBlock
                    ? $"El bloqueo solicitado para el día {dayName} ({startLabel} a {endLabel} hs) excede el horario de apertura/cierre configurado para la cancha o atraviesa un cierre intermedio."
                    : $"El turno solicitado para el día {dayName} ({startLabel} a {endLabel} hs) se encuentra fuera del horario operativo continuo configurado para esta disciplina.";

                return new BookingWriteResult(BookingWriteStatus.OutsideOperatingHours, message);
            }

            // Verificar colisión contra reglas fijas (tanto del mismo día como derrames nocturnos del día anterior)
            foreach (var rule in activeRecurringRules)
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
                        var pStart = FormatSliceTime(projected.Start);
                        var pEnd = FormatSliceTime(projected.End);
                        return new BookingWriteResult(
                            BookingWriteStatus.RecurringRuleConflict,
                            $"El horario solicitado el día {dayName} se superpone con el turno fijo de {rule.CustomerName} ({pStart} a {pEnd} hs).");
                    }
                }
            }
        }

        return null;
    }

    public async Task<BookingWriteResult> CreateBookingWithOptionalPaymentAsync(
        Booking booking,
        Payment? payment,
        Customer? customer,
        RecurringBookingRule? recurringRule,
        CancellationToken ct,
        string? couponCode = null)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            // 1. Bloquear la fila de la cancha en orden determinístico
            var courtLocked = await LockCourtsInDeterministicOrderAsync(
                connection,
                transaction,
                booking.ComplexId,
                [booking.CourtId],
                ct);

            if (!courtLocked)
            {
                await transaction.RollbackAsync(ct);
                return new BookingWriteResult(
                    BookingWriteStatus.CourtNotFound,
                    "La cancha especificada no existe o no se encuentra activa en el complejo.");
            }

            var isBlock = booking.Status == "blocked";
            var courtSportIds = await GetCourtSportIdsInternalAsync(connection, transaction, booking.CourtId, ct);
            if (courtSportIds.Count == 0)
            {
                await transaction.RollbackAsync(ct);
                return new BookingWriteResult(
                    BookingWriteStatus.SportNotAvailableOnCourt,
                    "La cancha no posee disciplinas configuradas.");
            }

            if (isBlock && booking.SportId == Guid.Empty)
            {
                booking.SportId = courtSportIds[0];
            }

            var operatingRules = await GetCourtOperatingRulesInternalAsync(connection, transaction, booking.CourtId, ct);
            var activeRecurringRules = await GetActiveRecurringRulesForCourtInternalAsync(
                connection,
                transaction,
                booking.ComplexId,
                booking.CourtId,
                ct);

            // 2. Validar cobertura continua de horario operativo y ausencia de colisiones con turnos fijos
            var validationError = ValidateOperatingScheduleAndRecurringRules(
                booking.StartTimeUtc,
                booking.EndTimeUtc,
                isBlock,
                booking.SportId,
                courtSportIds,
                operatingRules,
                activeRecurringRules);

            if (validationError is not null)
            {
                await transaction.RollbackAsync(ct);
                return validationError;
            }

            // 3. Resolver o registrar cliente si es reserva comercial (sin sobrescribir datos maestros existentes)
            if (booking.CustomerId.HasValue)
            {
                const string verifyCustomerSql = @"
                    SELECT id
                    FROM customers
                    WHERE id = @CustomerId
                      AND complex_id = @ComplexId
                      AND deleted_at IS NULL
                    LIMIT 1;";

                var validCustomerId = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
                    verifyCustomerSql,
                    new { booking.CustomerId, booking.ComplexId },
                    transaction,
                    cancellationToken: ct));

                booking.CustomerId = validCustomerId;
            }

            if (!booking.CustomerId.HasValue && customer != null)
            {
                const string customerLookupSql = @"
                    SELECT id 
                    FROM customers 
                    WHERE complex_id = @ComplexId 
                      AND phone = @Phone 
                      AND deleted_at IS NULL 
                    LIMIT 1;";

                var existingCustomerId = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
                    customerLookupSql,
                    new { customer.ComplexId, customer.Phone },
                    transaction,
                    cancellationToken: ct));

                if (existingCustomerId.HasValue)
                {
                    booking.CustomerId = existingCustomerId.Value;

                    // Completar email solo si estaba ausente; nunca sobrescribir el nombre maestro del cliente
                    if (!string.IsNullOrWhiteSpace(customer.Email))
                    {
                        const string backfillEmailSql = @"
                            UPDATE customers
                            SET email = COALESCE(email, @Email),
                                updated_at = @UpdatedAt,
                                updated_by = @UpdatedBy
                            WHERE id = @Id
                              AND email IS NULL;";

                        await connection.ExecuteAsync(new CommandDefinition(
                            backfillEmailSql,
                            new
                            {
                                Id = existingCustomerId.Value,
                                customer.Email,
                                UpdatedAt = DateTimeOffset.UtcNow,
                                UpdatedBy = booking.CreatedBy
                            },
                            transaction,
                            cancellationToken: ct));
                    }
                }
                else
                {
                    customer.Id = Guid.NewGuid();
                    customer.CreatedAt = DateTimeOffset.UtcNow;
                    customer.UpdatedAt = DateTimeOffset.UtcNow;
                    customer.CreatedBy = booking.CreatedBy;

                    const string insertCustomerSql = @"
                        INSERT INTO customers (
                            id, complex_id, customer_type, name, phone, email, notes, is_active, created_at, created_by, updated_at
                        ) VALUES (
                            @Id, @ComplexId, 'individual', @Name, @Phone, @Email, @Notes, TRUE, @CreatedAt, @CreatedBy, @UpdatedAt
                        );";

                    await connection.ExecuteAsync(new CommandDefinition(
                        insertCustomerSql,
                        customer,
                        transaction,
                        cancellationToken: ct));

                    booking.CustomerId = customer.Id;
                }
            }

            // 4. Si incluye regla de turno fijo, insertarla dentro de la misma transacción
            if (recurringRule != null)
            {
                recurringRule.CustomerId = booking.CustomerId;

                const string insertRecurringRuleSql = @"
                    INSERT INTO recurring_booking_rules (
                        id, complex_id, court_id, sport_id, customer_id, customer_name, customer_phone,
                        day_of_week, start_time, end_time, price, is_active, notes,
                        created_at, created_by, updated_at, updated_by
                    ) VALUES (
                        @Id, @ComplexId, @CourtId, @SportId, @CustomerId, @CustomerName, @CustomerPhone,
                        @DayOfWeek, @StartTime, @EndTime, @Price, @IsActive, @Notes,
                        @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy
                    );";

                await connection.ExecuteAsync(new CommandDefinition(
                    insertRecurringRuleSql,
                    recurringRule,
                    transaction,
                    cancellationToken: ct));

                booking.RecurringGroupId = recurringRule.Id;
            }

            // 5. Insertar reserva o bloqueo (protegido por GiST exc_bookings_no_overlap)
            const string insertBookingSql = @"
                INSERT INTO bookings (
                    id, complex_id, court_id, sport_id, customer_id, customer_name, customer_phone,
                    customer_email, start_time_utc, end_time_utc, total_price, original_price,
                    quick_discount_percent, coupon_id, coupon_code_snapshot, coupon_discount_amount,
                    deposit_amount, status, expires_at_utc, is_recurring, recurring_group_id, notes,
                    created_at, created_by, updated_at, updated_by
                ) VALUES (
                    @Id, @ComplexId, @CourtId, @SportId, @CustomerId, @CustomerName, @CustomerPhone,
                    @CustomerEmail, @StartTimeUtc, @EndTimeUtc, @TotalPrice, @OriginalPrice,
                    @QuickDiscountPercent, @CouponId, @CouponCodeSnapshot, @CouponDiscountAmount,
                    @DepositAmount, @Status, @ExpiresAtUtc, @IsRecurring, @RecurringGroupId, @Notes,
                    @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy
                );";

            await connection.ExecuteAsync(new CommandDefinition(
                insertBookingSql,
                booking,
                transaction,
                cancellationToken: ct));

            // 5b. Si se indicó un cupón, validarlo y redimirlo atómicamente en la misma transacción
            if (!string.IsNullOrWhiteSpace(couponCode))
            {
                if (!booking.CustomerId.HasValue)
                {
                    await transaction.RollbackAsync(ct);
                    return new BookingWriteResult(
                        BookingWriteStatus.CouponInvalid,
                        ErrorMessage: "No se pudo identificar el cliente del turno para aplicar el cupón.");
                }

                var redemption = await _couponRepository.RedeemInTransactionAsync(
                    connection,
                    transaction,
                    booking.ComplexId,
                    couponCode,
                    booking.Id,
                    booking.CustomerId.Value,
                    booking.SportId,
                    booking.TotalPrice,
                    booking.CreatedBy ?? Guid.Empty,
                    booking.CreatedAt,
                    ct);

                if (!redemption.Success || !redemption.CouponId.HasValue)
                {
                    await transaction.RollbackAsync(ct);
                    return new BookingWriteResult(
                        BookingWriteStatus.CouponInvalid,
                        ErrorMessage: redemption.ErrorMessage ?? "El cupón no pudo aplicarse al turno.");
                }

                if (booking.DepositAmount > redemption.FinalPrice)
                {
                    await transaction.RollbackAsync(ct);
                    return new BookingWriteResult(
                        BookingWriteStatus.CouponInvalid,
                        ErrorMessage: $"El monto de la seña (${booking.DepositAmount:N0}) supera el valor final con cupón (${redemption.FinalPrice:N0}).");
                }

                booking.CouponId = redemption.CouponId.Value;
                booking.CouponCodeSnapshot = redemption.CouponCode;
                booking.CouponDiscountAmount = redemption.DiscountApplied;
                booking.TotalPrice = redemption.FinalPrice;
                booking.Status = booking.DepositAmount >= booking.TotalPrice
                    ? "confirmed"
                    : (booking.DepositAmount > 0 ? "confirmed" : "pending");

                const string applyCouponUpdateSql = @"
                    UPDATE bookings
                    SET coupon_id = @CouponId,
                        coupon_code_snapshot = @CouponCodeSnapshot,
                        coupon_discount_amount = @CouponDiscountAmount,
                        total_price = @TotalPrice,
                        status = @Status
                    WHERE id = @Id;";

                await connection.ExecuteAsync(new CommandDefinition(
                    applyCouponUpdateSql,
                    new
                    {
                        booking.Id,
                        booking.CouponId,
                        booking.CouponCodeSnapshot,
                        booking.CouponDiscountAmount,
                        booking.TotalPrice,
                        booking.Status
                    },
                    transaction,
                    cancellationToken: ct));

                if (payment != null)
                {
                    payment.PaymentType = payment.Amount >= booking.TotalPrice ? "full" : "deposit";
                }
            }

            // 6. Registrar pago o seña inicial si corresponde
            if (payment != null)
            {
                payment.BookingId = booking.Id;
                payment.CreatedAt = DateTimeOffset.UtcNow;
                payment.CreatedBy = booking.CreatedBy;

                const string insertPaymentSql = @"
                    INSERT INTO payments (
                        id, booking_id, amount, payment_method, payment_type, status, receipt_url, notes, created_at, created_by
                    ) VALUES (
                        @Id, @BookingId, @Amount, @PaymentMethod, @PaymentType, @Status, @ReceiptUrl, @Notes, @CreatedAt, @CreatedBy
                    );";

                await connection.ExecuteAsync(new CommandDefinition(
                    insertPaymentSql,
                    payment,
                    transaction,
                    cancellationToken: ct));
            }

            await transaction.CommitAsync(ct);
            return new BookingWriteResult(BookingWriteStatus.Success, Booking: booking);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<Payment> RecordPaymentAsync(
        Payment payment,
        decimal newDepositAmount,
        string newStatus,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            const string insertPaymentSql = @"
                INSERT INTO payments (
                    id, booking_id, amount, payment_method, payment_type, status, receipt_url, notes, created_at, created_by
                ) VALUES (
                    @Id, @BookingId, @Amount, @PaymentMethod, @PaymentType, @Status, @ReceiptUrl, @Notes, @CreatedAt, @CreatedBy
                );";

            await connection.ExecuteAsync(new CommandDefinition(
                insertPaymentSql,
                payment,
                transaction,
                cancellationToken: ct));

            const string updateBookingSql = @"
                UPDATE bookings 
                SET deposit_amount = @NewDepositAmount,
                    status = @NewStatus,
                    updated_at = @Now,
                    updated_by = @UserId
                WHERE id = @BookingId;";

            await connection.ExecuteAsync(new CommandDefinition(
                updateBookingSql,
                new
                {
                    NewDepositAmount = newDepositAmount,
                    NewStatus = newStatus,
                    Now = now,
                    UserId = userId,
                    BookingId = payment.BookingId
                },
                transaction,
                cancellationToken: ct));

            await transaction.CommitAsync(ct);
            return payment;
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<bool> CancelBookingAsync(
        Guid bookingId,
        Guid complexId,
        string reason,
        Payment? refundPayment,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            var cancelNote = $"[Cancelado: {reason.Trim()}]";

            const string cancelBookingSql = @"
                UPDATE bookings
                SET status = 'cancelled',
                    notes = CASE 
                        WHEN notes IS NULL OR notes = '' THEN @CancelNote
                        ELSE CONCAT(notes, ' | ', @CancelNote)
                    END,
                    updated_at = @Now,
                    updated_by = @UserId
                WHERE id = @BookingId 
                  AND complex_id = @ComplexId 
                  AND deleted_at IS NULL;";

            var affected = await connection.ExecuteAsync(new CommandDefinition(
                cancelBookingSql,
                new
                {
                    BookingId = bookingId,
                    ComplexId = complexId,
                    CancelNote = cancelNote,
                    Now = now,
                    UserId = userId
                },
                transaction,
                cancellationToken: ct));

            if (affected == 0)
            {
                await transaction.RollbackAsync(ct);
                return false;
            }

            if (refundPayment != null)
            {
                const string insertPaymentSql = @"
                    INSERT INTO payments (
                        id, booking_id, amount, payment_method, payment_type, status, receipt_url, notes, created_at, created_by
                    ) VALUES (
                        @Id, @BookingId, @Amount, @PaymentMethod, @PaymentType, @Status, @ReceiptUrl, @Notes, @CreatedAt, @CreatedBy
                    );";

                await connection.ExecuteAsync(new CommandDefinition(
                    insertPaymentSql,
                    refundPayment,
                    transaction,
                    cancellationToken: ct));
            }

            // Q4-A: Restaurar automáticamente el uso de cupón si este turno tenía uno aplicado
            await _couponRepository.ReleaseByBookingsInTransactionAsync(
                connection,
                transaction,
                complexId,
                [bookingId],
                userId,
                now,
                reason,
                ct);

            await transaction.CommitAsync(ct);
            return true;
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<BookingWriteResult> RescheduleBookingAsync(
        Guid bookingId,
        Guid complexId,
        Guid sourceCourtId,
        Guid newCourtId,
        Guid sportId,
        DateTimeOffset newStartUtc,
        DateTimeOffset newEndUtc,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            // Bloquear tanto la cancha de origen como la de destino en orden determinístico ascendente
            var courtsLocked = await LockCourtsInDeterministicOrderAsync(
                connection,
                transaction,
                complexId,
                [sourceCourtId, newCourtId],
                ct);

            if (!courtsLocked)
            {
                await transaction.RollbackAsync(ct);
                return new BookingWriteResult(
                    BookingWriteStatus.CourtNotFound,
                    "La cancha seleccionada no existe o no se encuentra activa en el complejo.");
            }

            var targetCourtSportIds = await GetCourtSportIdsInternalAsync(connection, transaction, newCourtId, ct);
            var operatingRules = await GetCourtOperatingRulesInternalAsync(connection, transaction, newCourtId, ct);
            var activeRecurringRules = await GetActiveRecurringRulesForCourtInternalAsync(
                connection,
                transaction,
                complexId,
                newCourtId,
                ct);

            var validationError = ValidateOperatingScheduleAndRecurringRules(
                newStartUtc,
                newEndUtc,
                isBlock: false,
                sportId,
                targetCourtSportIds,
                operatingRules,
                activeRecurringRules);

            if (validationError is not null)
            {
                await transaction.RollbackAsync(ct);
                return validationError;
            }

            const string sql = @"
                UPDATE bookings
                SET court_id = @NewCourtId,
                    start_time_utc = @NewStartUtc,
                    end_time_utc = @NewEndUtc,
                    updated_at = @Now,
                    updated_by = @UserId
                WHERE id = @BookingId 
                  AND complex_id = @ComplexId 
                  AND deleted_at IS NULL;";

            var affected = await connection.ExecuteAsync(new CommandDefinition(
                sql,
                new
                {
                    BookingId = bookingId,
                    ComplexId = complexId,
                    NewCourtId = newCourtId,
                    NewStartUtc = newStartUtc,
                    NewEndUtc = newEndUtc,
                    Now = now,
                    UserId = userId
                },
                transaction: transaction,
                cancellationToken: ct));

            if (affected == 0)
            {
                await transaction.RollbackAsync(ct);
                return new BookingWriteResult(BookingWriteStatus.NotFound, "La reserva no fue encontrada.");
            }

            await transaction.CommitAsync(ct);
            return new BookingWriteResult(BookingWriteStatus.Success);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<BookingWriteResult> UpdateBlockAsync(
        Guid bookingId,
        Guid complexId,
        Guid sourceCourtId,
        Guid newCourtId,
        DateTimeOffset newStartUtc,
        DateTimeOffset newEndUtc,
        string reason,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            // Bloquear tanto la cancha de origen como la de destino en orden determinístico ascendente
            var courtsLocked = await LockCourtsInDeterministicOrderAsync(
                connection,
                transaction,
                complexId,
                [sourceCourtId, newCourtId],
                ct);

            if (!courtsLocked)
            {
                await transaction.RollbackAsync(ct);
                return new BookingWriteResult(
                    BookingWriteStatus.CourtNotFound,
                    "La cancha seleccionada no existe o no se encuentra activa en el complejo.");
            }

            var targetCourtSportIds = await GetCourtSportIdsInternalAsync(connection, transaction, newCourtId, ct);
            if (targetCourtSportIds.Count == 0)
            {
                await transaction.RollbackAsync(ct);
                return new BookingWriteResult(
                    BookingWriteStatus.SportNotAvailableOnCourt,
                    "La cancha seleccionada no tiene disciplinas configuradas.");
            }

            var operatingRules = await GetCourtOperatingRulesInternalAsync(connection, transaction, newCourtId, ct);
            var activeRecurringRules = await GetActiveRecurringRulesForCourtInternalAsync(
                connection,
                transaction,
                complexId,
                newCourtId,
                ct);

            var validationError = ValidateOperatingScheduleAndRecurringRules(
                newStartUtc,
                newEndUtc,
                isBlock: true,
                targetCourtSportIds[0],
                targetCourtSportIds,
                operatingRules,
                activeRecurringRules);

            if (validationError is not null)
            {
                await transaction.RollbackAsync(ct);
                return validationError;
            }

            const string sql = @"
                UPDATE bookings
                SET court_id = @NewCourtId,
                    sport_id = @NewSportId,
                    start_time_utc = @NewStartUtc,
                    end_time_utc = @NewEndUtc,
                    notes = @Reason,
                    updated_at = @Now,
                    updated_by = @UserId
                WHERE id = @BookingId 
                  AND complex_id = @ComplexId 
                  AND status = 'blocked'
                  AND deleted_at IS NULL;";

            var affected = await connection.ExecuteAsync(new CommandDefinition(
                sql,
                new
                {
                    BookingId = bookingId,
                    ComplexId = complexId,
                    NewCourtId = newCourtId,
                    NewSportId = targetCourtSportIds[0],
                    NewStartUtc = newStartUtc,
                    NewEndUtc = newEndUtc,
                    Reason = reason.Trim(),
                    Now = now,
                    UserId = userId
                },
                transaction: transaction,
                cancellationToken: ct));

            if (affected == 0)
            {
                await transaction.RollbackAsync(ct);
                return new BookingWriteResult(BookingWriteStatus.NotFound, "El bloqueo operativo no fue encontrado.");
            }

            await transaction.CommitAsync(ct);
            return new BookingWriteResult(BookingWriteStatus.Success);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<IReadOnlyList<CustomerLookupDto>> SearchCustomersAsync(
        Guid complexId,
        string searchTerm,
        CancellationToken ct)
    {
        const string sql = @"
            SELECT 
                id AS Id,
                name AS Name,
                phone AS Phone,
                email AS Email,
                notes AS Notes
            FROM customers
            WHERE complex_id = @ComplexId
              AND deleted_at IS NULL
              AND is_active = TRUE
              AND (
                  name ILIKE @SearchPattern
                  OR phone ILIKE @SearchPattern
                  OR COALESCE(document_number, '') ILIKE @SearchPattern
              )
            ORDER BY name ASC
            LIMIT 10;";

        var pattern = $"%{searchTerm.Trim()}%";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var customers = await connection.QueryAsync<CustomerLookupDto>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, SearchPattern = pattern },
            cancellationToken: ct));

        return customers.AsList();
    }

    public async Task<(decimal Price, string RuleName, bool HasRule)> GetPriceQuoteAsync(
        Guid courtId,
        Guid sportId,
        int dayOfWeek,
        TimeOnly startTime,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);

        const string ruleSql = @"
            SELECT 
                cpr.price AS Price,
                'Tarifa de Franja Horaria' AS RuleName
            FROM court_pricing_rules cpr
            JOIN courts_sports cs ON cs.id = cpr.court_sport_id
            WHERE cs.court_id = @CourtId 
              AND cs.sport_id = @SportId
              AND cpr.day_of_week = @DayOfWeek
              AND (
                  (@StartTime >= cpr.start_time AND @StartTime < cpr.end_time)
                  OR (cpr.end_time = '00:00:00'::time AND @StartTime >= cpr.start_time)
              )
            ORDER BY cpr.start_time ASC
            LIMIT 1;";

        var ruleResult = await connection.QuerySingleOrDefaultAsync<dynamic>(new CommandDefinition(
            ruleSql,
            new
            {
                CourtId = courtId,
                SportId = sportId,
                DayOfWeek = dayOfWeek,
                StartTime = startTime
            },
            cancellationToken: ct));

        if (ruleResult != null)
        {
            return ((decimal)ruleResult.price, (string)ruleResult.rulename, true);
        }

        const string basePriceSql = @"
            SELECT cs.base_price 
            FROM courts_sports cs
            WHERE cs.court_id = @CourtId AND cs.sport_id = @SportId
            LIMIT 1;";

        var basePrice = await connection.ExecuteScalarAsync<decimal?>(new CommandDefinition(
            basePriceSql,
            new { CourtId = courtId, SportId = sportId },
            cancellationToken: ct));

        return (basePrice ?? 0m, "Tarifa Base", false);
    }

    private sealed class SeriesHeaderRow
    {
        public Guid Id { get; init; }
        public Guid CourtId { get; init; }
        public string CourtName { get; init; } = string.Empty;
        public Guid SportId { get; init; }
        public Guid? CustomerId { get; init; }
        public string CustomerName { get; init; } = string.Empty;
        public string CustomerPhone { get; init; } = string.Empty;
        public int DayOfWeek { get; init; }
        public TimeOnly StartTime { get; init; }
        public TimeOnly EndTime { get; init; }
        public decimal Price { get; init; }
        public int PlannedOccurrences { get; init; }
        public string? Notes { get; init; }
    }

    private sealed class SeriesBookingSlotRow
    {
        public Guid Id { get; init; }
        public DateTimeOffset StartTimeUtc { get; init; }
        public string Status { get; init; } = string.Empty;
    }

    private sealed class OverlappingBookingRow
    {
        public DateTimeOffset StartTimeUtc { get; init; }
        public DateTimeOffset EndTimeUtc { get; init; }
        public string Status { get; init; } = string.Empty;
        public string CustomerName { get; init; } = string.Empty;
        public Guid? TournamentMatchId { get; init; }
        public Guid? EventId { get; init; }
        public string? EventTitle { get; init; }
        public string? Notes { get; init; }
    }

    private sealed class CancelableSeriesBookingRow
    {
        public Guid Id { get; init; }
        public decimal DepositAmount { get; init; }
    }

    private static async Task<RecurringSeriesInfoResponse?> GetSeriesInfoInternalAsync(
        DbConnection connection,
        Guid complexId,
        Guid groupId,
        Guid bookingId,
        DateTimeOffset bookingStartTimeUtc,
        string bookingStatus,
        CancellationToken ct)
    {
        const string headerSql = @"
            SELECT
                r.id AS Id,
                r.court_id AS CourtId,
                c.name AS CourtName,
                r.sport_id AS SportId,
                r.customer_id AS CustomerId,
                r.customer_name AS CustomerName,
                r.customer_phone AS CustomerPhone,
                r.day_of_week AS DayOfWeek,
                r.start_time AS StartTime,
                r.end_time AS EndTime,
                r.price AS Price,
                r.planned_occurrences AS PlannedOccurrences,
                r.notes AS Notes
            FROM recurring_booking_rules r
            JOIN courts c ON c.id = r.court_id
            WHERE r.id = @GroupId
              AND r.complex_id = @ComplexId
              AND r.deleted_at IS NULL;";

        var header = await connection.QuerySingleOrDefaultAsync<SeriesHeaderRow>(new CommandDefinition(
            headerSql,
            new { GroupId = groupId, ComplexId = complexId },
            cancellationToken: ct));

        if (header is null)
        {
            return null;
        }

        const string slotsSql = @"
            SELECT id AS Id, start_time_utc AS StartTimeUtc, status AS Status
            FROM bookings
            WHERE complex_id = @ComplexId
              AND recurring_group_id = @GroupId
              AND deleted_at IS NULL
              AND status NOT IN ('cancelled', 'expired')
            ORDER BY start_time_utc ASC, created_at ASC, id ASC;";

        var activeSlots = (await connection.QueryAsync<SeriesBookingSlotRow>(new CommandDefinition(
            slotsSql,
            new { ComplexId = complexId, GroupId = groupId },
            cancellationToken: ct))).AsList();

        var index = activeSlots.FindIndex(s => s.Id == bookingId);
        var position = index >= 0 ? index + 1 : 0;
        var activeTotal = activeSlots.Count;
        var isLast = index >= 0 && position == activeTotal && bookingStatus != "cancelled" && bookingStatus != "expired";
        var futureActiveCount = activeSlots.Count(s => s.StartTimeUtc >= bookingStartTimeUtc && s.Status != "completed");

        var startLabel = header.StartTime.ToString("HH:mm");
        var endLabel = header.EndTime == TimeOnly.MinValue && header.StartTime > TimeOnly.MinValue
            ? "24:00"
            : header.EndTime.ToString("HH:mm");

        return new RecurringSeriesInfoResponse(
            GroupId: header.Id,
            Position: position,
            ActiveTotal: activeTotal,
            PlannedOccurrences: header.PlannedOccurrences,
            IsLastInSeries: isLast,
            OriginalCourtId: header.CourtId,
            OriginalCourtName: header.CourtName,
            DayOfWeek: header.DayOfWeek,
            StartTime: startLabel,
            EndTime: endLabel,
            DefaultPrice: header.Price,
            FutureActiveCount: futureActiveCount);
    }

    private static async Task<string?> FindOverlappingBookingReasonInternalAsync(
        DbConnection connection,
        DbTransaction transaction,
        Guid complexId,
        Guid courtId,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        CancellationToken ct)
    {
        const string overlapSql = @"
            SELECT
                b.start_time_utc AS StartTimeUtc,
                b.end_time_utc AS EndTimeUtc,
                b.status AS Status,
                b.customer_name AS CustomerName,
                b.tournament_match_id AS TournamentMatchId,
                b.event_id AS EventId,
                ev.title AS EventTitle,
                b.notes AS Notes
            FROM bookings b
            LEFT JOIN events ev ON ev.id = b.event_id AND ev.deleted_at IS NULL
            WHERE b.complex_id = @ComplexId
              AND b.court_id = @CourtId
              AND b.deleted_at IS NULL
              AND b.status NOT IN ('cancelled', 'expired')
              AND b.start_time_utc < @EndUtc
              AND b.end_time_utc > @StartUtc
            ORDER BY b.start_time_utc ASC
            LIMIT 1;";

        var overlap = await connection.QuerySingleOrDefaultAsync<OverlappingBookingRow>(new CommandDefinition(
            overlapSql,
            new { ComplexId = complexId, CourtId = courtId, StartUtc = startUtc, EndUtc = endUtc },
            transaction,
            cancellationToken: ct));

        if (overlap is null)
        {
            return null;
        }

        var localStart = ComplexTimeHelper.ToComplexLocal(overlap.StartTimeUtc);
        var localEnd = ComplexTimeHelper.ToComplexLocal(overlap.EndTimeUtc);
        var range = $"{localStart:HH:mm} a {localEnd:HH:mm} hs";

        return overlap switch
        {
            { EventId: not null } => $"Ocupado por evento '{overlap.EventTitle ?? overlap.CustomerName}' ({range})",
            { TournamentMatchId: not null } => $"Ocupado por partido de torneo ({range})",
            { Status: "blocked" } => $"Bloqueo operativo ({overlap.Notes ?? "Mantenimiento"}) de {range}",
            _ => $"Ya reservado a nombre de {overlap.CustomerName} ({range})"
        };
    }

    public async Task<BookingWriteResult> CreateRecurringSeriesWithBookingsAsync(
        Booking primaryBooking,
        IReadOnlyList<(DateTimeOffset StartTimeUtc, DateTimeOffset EndTimeUtc)> candidateSlots,
        Payment? initialPayment,
        Customer? customer,
        RecurringBookingRule recurringRule,
        bool skipConflicts,
        CancellationToken ct,
        string? couponCode = null)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            var courtLocked = await LockCourtsInDeterministicOrderAsync(
                connection,
                transaction,
                primaryBooking.ComplexId,
                [primaryBooking.CourtId],
                ct);

            if (!courtLocked)
            {
                await transaction.RollbackAsync(ct);
                return new BookingWriteResult(
                    BookingWriteStatus.CourtNotFound,
                    "La cancha especificada no existe o no se encuentra activa en el complejo.");
            }

            var courtSportIds = await GetCourtSportIdsInternalAsync(connection, transaction, primaryBooking.CourtId, ct);
            if (!courtSportIds.Contains(primaryBooking.SportId))
            {
                await transaction.RollbackAsync(ct);
                return new BookingWriteResult(
                    BookingWriteStatus.SportNotAvailableOnCourt,
                    "La disciplina seleccionada no se encuentra habilitada en esta cancha.");
            }

            var operatingRules = await GetCourtOperatingRulesInternalAsync(connection, transaction, primaryBooking.CourtId, ct);
            var activeLegacyRules = await GetActiveRecurringRulesForCourtInternalAsync(
                connection,
                transaction,
                primaryBooking.ComplexId,
                primaryBooking.CourtId,
                ct);

            var validSlots = new List<(DateTimeOffset StartTimeUtc, DateTimeOffset EndTimeUtc)>();
            var conflicts = new List<RecurringConflictItem>();

            for (var i = 0; i < candidateSlots.Count; i++)
            {
                var (slotStartUtc, slotEndUtc) = candidateSlots[i];
                var localStart = ComplexTimeHelper.ToComplexLocal(slotStartUtc);
                var localEnd = ComplexTimeHelper.ToComplexLocal(slotEndUtc);
                var localDate = DateOnly.FromDateTime(localStart.DateTime);

                var ruleError = ValidateOperatingScheduleAndRecurringRules(
                    slotStartUtc,
                    slotEndUtc,
                    isBlock: false,
                    primaryBooking.SportId,
                    courtSportIds,
                    operatingRules,
                    activeLegacyRules);

                if (ruleError is not null)
                {
                    if (i == 0)
                    {
                        await transaction.RollbackAsync(ct);
                        return ruleError;
                    }

                    conflicts.Add(new RecurringConflictItem(
                        localDate,
                        localStart.ToString("HH:mm"),
                        localEnd.ToString("HH:mm"),
                        ruleError.ErrorMessage ?? "Horario no disponible."));
                    continue;
                }

                var overlapReason = await FindOverlappingBookingReasonInternalAsync(
                    connection,
                    transaction,
                    primaryBooking.ComplexId,
                    primaryBooking.CourtId,
                    slotStartUtc,
                    slotEndUtc,
                    ct);

                if (overlapReason is not null)
                {
                    if (i == 0)
                    {
                        await transaction.RollbackAsync(ct);
                        return new BookingWriteResult(
                            BookingWriteStatus.RecurringScheduleConflict,
                            $"El turno inicial del {localDate:dd/MM/yyyy} no está disponible: {overlapReason}.",
                            Conflicts: [new RecurringConflictItem(localDate, localStart.ToString("HH:mm"), localEnd.ToString("HH:mm"), overlapReason)]);
                    }

                    conflicts.Add(new RecurringConflictItem(
                        localDate,
                        localStart.ToString("HH:mm"),
                        localEnd.ToString("HH:mm"),
                        overlapReason));
                    continue;
                }

                validSlots.Add((slotStartUtc, slotEndUtc));
            }

            if (conflicts.Count > 0 && !skipConflicts)
            {
                await transaction.RollbackAsync(ct);
                var dateSummary = string.Join(", ", conflicts.Select(c => c.Date.ToString("dd/MM/yyyy")));
                return new BookingWriteResult(
                    BookingWriteStatus.RecurringScheduleConflict,
                    $"No se pudo generar la tanda completa porque {conflicts.Count} fecha(s) presentan conflictos ({dateSummary}). Podés activar 'Omitir fechas ocupadas' para reservar las {validSlots.Count} fechas libres.",
                    Conflicts: conflicts);
            }

            // Resolver o crear cliente
            if (primaryBooking.CustomerId.HasValue)
            {
                const string verifyCustomerSql = @"
                    SELECT id
                    FROM customers
                    WHERE id = @CustomerId
                      AND complex_id = @ComplexId
                      AND deleted_at IS NULL
                    LIMIT 1;";

                primaryBooking.CustomerId = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
                    verifyCustomerSql,
                    new { primaryBooking.CustomerId, primaryBooking.ComplexId },
                    transaction,
                    cancellationToken: ct));
            }

            if (!primaryBooking.CustomerId.HasValue && customer != null)
            {
                const string customerLookupSql = @"
                    SELECT id
                    FROM customers
                    WHERE complex_id = @ComplexId
                      AND phone = @Phone
                      AND deleted_at IS NULL
                    LIMIT 1;";

                var existingCustomerId = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
                    customerLookupSql,
                    new { customer.ComplexId, customer.Phone },
                    transaction,
                    cancellationToken: ct));

                if (existingCustomerId.HasValue)
                {
                    primaryBooking.CustomerId = existingCustomerId.Value;
                    if (!string.IsNullOrWhiteSpace(customer.Email))
                    {
                        const string backfillEmailSql = @"
                            UPDATE customers
                            SET email = COALESCE(email, @Email),
                                updated_at = @UpdatedAt,
                                updated_by = @UpdatedBy
                            WHERE id = @Id AND email IS NULL;";

                        await connection.ExecuteAsync(new CommandDefinition(
                            backfillEmailSql,
                            new
                            {
                                Id = existingCustomerId.Value,
                                customer.Email,
                                UpdatedAt = DateTimeOffset.UtcNow,
                                UpdatedBy = primaryBooking.CreatedBy
                            },
                            transaction,
                            cancellationToken: ct));
                    }
                }
                else
                {
                    customer.Id = Guid.NewGuid();
                    customer.CreatedAt = DateTimeOffset.UtcNow;
                    customer.UpdatedAt = DateTimeOffset.UtcNow;
                    customer.CreatedBy = primaryBooking.CreatedBy;

                    const string insertCustomerSql = @"
                        INSERT INTO customers (
                            id, complex_id, customer_type, name, phone, email, notes, is_active, created_at, created_by, updated_at
                        ) VALUES (
                            @Id, @ComplexId, 'individual', @Name, @Phone, @Email, @Notes, TRUE, @CreatedAt, @CreatedBy, @UpdatedAt
                        );";

                    await connection.ExecuteAsync(new CommandDefinition(
                        insertCustomerSql,
                        customer,
                        transaction,
                        cancellationToken: ct));

                    primaryBooking.CustomerId = customer.Id;
                }
            }

            // Insertar cabecera de serie semanal finita
            recurringRule.CustomerId = primaryBooking.CustomerId;
            recurringRule.GenerationMode = "finite_materialized";
            recurringRule.PlannedOccurrences = validSlots.Count;

            const string insertRecurringRuleSql = @"
                INSERT INTO recurring_booking_rules (
                    id, complex_id, court_id, sport_id, customer_id, customer_name, customer_phone,
                    day_of_week, start_time, end_time, price, is_active, generation_mode, planned_occurrences,
                    notes, created_at, created_by, updated_at, updated_by
                ) VALUES (
                    @Id, @ComplexId, @CourtId, @SportId, @CustomerId, @CustomerName, @CustomerPhone,
                    @DayOfWeek, @StartTime, @EndTime, @Price, @IsActive, @GenerationMode, @PlannedOccurrences,
                    @Notes, @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy
                );";

            await connection.ExecuteAsync(new CommandDefinition(
                insertRecurringRuleSql,
                recurringRule,
                transaction,
                cancellationToken: ct));

            primaryBooking.RecurringGroupId = recurringRule.Id;
            primaryBooking.IsRecurring = true;

            const string insertBookingSql = @"
                INSERT INTO bookings (
                    id, complex_id, court_id, sport_id, customer_id, customer_name, customer_phone,
                    customer_email, start_time_utc, end_time_utc, total_price, original_price,
                    quick_discount_percent, coupon_id, coupon_code_snapshot, coupon_discount_amount,
                    deposit_amount, status, expires_at_utc, is_recurring, recurring_group_id, notes,
                    created_at, created_by, updated_at, updated_by
                ) VALUES (
                    @Id, @ComplexId, @CourtId, @SportId, @CustomerId, @CustomerName, @CustomerPhone,
                    @CustomerEmail, @StartTimeUtc, @EndTimeUtc, @TotalPrice, @OriginalPrice,
                    @QuickDiscountPercent, @CouponId, @CouponCodeSnapshot, @CouponDiscountAmount,
                    @DepositAmount, @Status, @ExpiresAtUtc, @IsRecurring, @RecurringGroupId, @Notes,
                    @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy
                );";

            // Insertar turno 1 (con seña/pago inicial si corresponde)
            await connection.ExecuteAsync(new CommandDefinition(
                insertBookingSql,
                primaryBooking,
                transaction,
                cancellationToken: ct));

            // Q9: Si la tanda semanal incluye cupón, se aplica únicamente al primer turno (k = 0)
            if (!string.IsNullOrWhiteSpace(couponCode))
            {
                if (!primaryBooking.CustomerId.HasValue)
                {
                    await transaction.RollbackAsync(ct);
                    return new BookingWriteResult(
                        BookingWriteStatus.CouponInvalid,
                        ErrorMessage: "No se pudo identificar el cliente del turno para aplicar el cupón.");
                }

                var redemption = await _couponRepository.RedeemInTransactionAsync(
                    connection,
                    transaction,
                    primaryBooking.ComplexId,
                    couponCode,
                    primaryBooking.Id,
                    primaryBooking.CustomerId.Value,
                    primaryBooking.SportId,
                    primaryBooking.TotalPrice,
                    primaryBooking.CreatedBy ?? Guid.Empty,
                    primaryBooking.CreatedAt,
                    ct);

                if (!redemption.Success || !redemption.CouponId.HasValue)
                {
                    await transaction.RollbackAsync(ct);
                    return new BookingWriteResult(
                        BookingWriteStatus.CouponInvalid,
                        ErrorMessage: redemption.ErrorMessage ?? "El cupón no pudo aplicarse al primer turno de la tanda.");
                }

                if (primaryBooking.DepositAmount > redemption.FinalPrice)
                {
                    await transaction.RollbackAsync(ct);
                    return new BookingWriteResult(
                        BookingWriteStatus.CouponInvalid,
                        ErrorMessage: $"El monto de la seña (${primaryBooking.DepositAmount:N0}) supera el valor final con cupón (${redemption.FinalPrice:N0}).");
                }

                primaryBooking.CouponId = redemption.CouponId.Value;
                primaryBooking.CouponCodeSnapshot = redemption.CouponCode;
                primaryBooking.CouponDiscountAmount = redemption.DiscountApplied;
                primaryBooking.TotalPrice = redemption.FinalPrice;
                primaryBooking.Status = primaryBooking.DepositAmount >= primaryBooking.TotalPrice
                    ? "confirmed"
                    : (primaryBooking.DepositAmount > 0 ? "confirmed" : "pending");

                const string updatePrimaryCouponSql = @"
                    UPDATE bookings
                    SET coupon_id = @CouponId,
                        coupon_code_snapshot = @CouponCodeSnapshot,
                        coupon_discount_amount = @CouponDiscountAmount,
                        total_price = @TotalPrice,
                        status = @Status
                    WHERE id = @Id;";

                await connection.ExecuteAsync(new CommandDefinition(
                    updatePrimaryCouponSql,
                    new
                    {
                        primaryBooking.Id,
                        primaryBooking.CouponId,
                        primaryBooking.CouponCodeSnapshot,
                        primaryBooking.CouponDiscountAmount,
                        primaryBooking.TotalPrice,
                        primaryBooking.Status
                    },
                    transaction,
                    cancellationToken: ct));

                if (initialPayment != null)
                {
                    initialPayment.PaymentType = initialPayment.Amount >= primaryBooking.TotalPrice ? "full" : "deposit";
                }
            }

            if (initialPayment != null)
            {
                initialPayment.BookingId = primaryBooking.Id;
                initialPayment.CreatedAt = primaryBooking.CreatedAt;
                initialPayment.CreatedBy = primaryBooking.CreatedBy;

                const string insertPaymentSql = @"
                    INSERT INTO payments (
                        id, booking_id, amount, payment_method, payment_type, status, receipt_url, notes, created_at, created_by
                    ) VALUES (
                        @Id, @BookingId, @Amount, @PaymentMethod, @PaymentType, @Status, @ReceiptUrl, @Notes, @CreatedAt, @CreatedBy
                    );";

                await connection.ExecuteAsync(new CommandDefinition(
                    insertPaymentSql,
                    initialPayment,
                    transaction,
                    cancellationToken: ct));
            }

            // Insertar turnos 2..N como reservas reales independientes (sin cupón ni seña inicial; Q9)
            var followUpStatus = recurringRule.Price <= 0m ? "confirmed" : "pending";
            for (var i = 1; i < validSlots.Count; i++)
            {
                var followUp = new Booking
                {
                    Id = Guid.NewGuid(),
                    ComplexId = primaryBooking.ComplexId,
                    CourtId = primaryBooking.CourtId,
                    SportId = primaryBooking.SportId,
                    CustomerId = primaryBooking.CustomerId,
                    CustomerName = primaryBooking.CustomerName,
                    CustomerPhone = primaryBooking.CustomerPhone,
                    CustomerEmail = primaryBooking.CustomerEmail,
                    StartTimeUtc = validSlots[i].StartTimeUtc,
                    EndTimeUtc = validSlots[i].EndTimeUtc,
                    TotalPrice = recurringRule.Price,
                    OriginalPrice = primaryBooking.QuickDiscountPercent.HasValue ? primaryBooking.OriginalPrice : null,
                    QuickDiscountPercent = primaryBooking.QuickDiscountPercent,
                    CouponId = null,
                    CouponCodeSnapshot = null,
                    CouponDiscountAmount = 0m,
                    DepositAmount = 0m,
                    Status = followUpStatus,
                    IsRecurring = true,
                    RecurringGroupId = recurringRule.Id,
                    Notes = primaryBooking.Notes,
                    CreatedAt = primaryBooking.CreatedAt,
                    CreatedBy = primaryBooking.CreatedBy,
                    UpdatedAt = primaryBooking.UpdatedAt,
                    UpdatedBy = primaryBooking.UpdatedBy
                };

                await connection.ExecuteAsync(new CommandDefinition(
                    insertBookingSql,
                    followUp,
                    transaction,
                    cancellationToken: ct));
            }

            await transaction.CommitAsync(ct);

            var skippedDates = conflicts.Select(c => c.Date).ToList();
            return new BookingWriteResult(
                BookingWriteStatus.Success,
                Booking: primaryBooking,
                SkippedDates: skippedDates);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<ExtendSeriesWriteResult> ExtendRecurringSeriesAsync(
        Guid groupId,
        Guid complexId,
        Guid userId,
        int weeks,
        decimal? priceOverride,
        bool skipConflicts,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            const string headerSql = @"
                SELECT
                    r.id AS Id,
                    r.court_id AS CourtId,
                    c.name AS CourtName,
                    r.sport_id AS SportId,
                    r.customer_id AS CustomerId,
                    r.customer_name AS CustomerName,
                    r.customer_phone AS CustomerPhone,
                    r.day_of_week AS DayOfWeek,
                    r.start_time AS StartTime,
                    r.end_time AS EndTime,
                    r.price AS Price,
                    r.planned_occurrences AS PlannedOccurrences,
                    r.notes AS Notes
                FROM recurring_booking_rules r
                JOIN courts c ON c.id = r.court_id
                WHERE r.id = @GroupId
                  AND r.complex_id = @ComplexId
                  AND r.deleted_at IS NULL;";

            var header = await connection.QuerySingleOrDefaultAsync<SeriesHeaderRow>(new CommandDefinition(
                headerSql,
                new { GroupId = groupId, ComplexId = complexId },
                transaction,
                cancellationToken: ct));

            if (header is null)
            {
                await transaction.RollbackAsync(ct);
                return new ExtendSeriesWriteResult(BookingWriteStatus.NotFound, "No se encontró la tanda semanal solicitada.");
            }

            var courtLocked = await LockCourtsInDeterministicOrderAsync(
                connection,
                transaction,
                complexId,
                [header.CourtId],
                ct);

            if (!courtLocked)
            {
                await transaction.RollbackAsync(ct);
                return new ExtendSeriesWriteResult(
                    BookingWriteStatus.CourtNotFound,
                    "La cancha original de la tanda semanal ya no se encuentra activa en el complejo.");
            }

            var courtSportIds = await GetCourtSportIdsInternalAsync(connection, transaction, header.CourtId, ct);
            if (!courtSportIds.Contains(header.SportId))
            {
                await transaction.RollbackAsync(ct);
                return new ExtendSeriesWriteResult(
                    BookingWriteStatus.SportNotAvailableOnCourt,
                    "La disciplina original de la tanda ya no está habilitada en la cancha.");
            }

            // Buscar última fecha activa de la serie (o última creada si se cancelaron todas)
            const string lastStartSql = @"
                SELECT COALESCE(
                    MAX(start_time_utc) FILTER (WHERE status NOT IN ('cancelled', 'expired')),
                    MAX(start_time_utc)
                )
                FROM bookings
                WHERE complex_id = @ComplexId
                  AND recurring_group_id = @GroupId
                  AND deleted_at IS NULL;";

            var anchorStartDt = await connection.ExecuteScalarAsync<DateTime?>(new CommandDefinition(
                lastStartSql,
                new { ComplexId = complexId, GroupId = groupId },
                transaction,
                cancellationToken: ct));

            var anchorStartUtc = anchorStartDt.HasValue
                ? new DateTimeOffset(DateTime.SpecifyKind(anchorStartDt.Value, DateTimeKind.Utc))
                : (DateTimeOffset?)null;

            var anchorLocalDate = anchorStartUtc.HasValue
                ? DateOnly.FromDateTime(ComplexTimeHelper.ToComplexLocal(anchorStartUtc.Value).DateTime)
                : DateOnly.FromDateTime(ComplexTimeHelper.ToComplexLocal(now).DateTime);

            var deltaDays = ((header.DayOfWeek - (int)anchorLocalDate.DayOfWeek) + 7) % 7;
            if (deltaDays == 0)
            {
                deltaDays = 7;
            }
            var firstExtensionDate = anchorLocalDate.AddDays(deltaDays);

            var startSpan = header.StartTime.ToTimeSpan();
            var rawEndSpan = header.EndTime.ToTimeSpan();
            var duration = rawEndSpan <= startSpan
                ? rawEndSpan.Add(TimeSpan.FromDays(1)) - startSpan
                : rawEndSpan - startSpan;

            var operatingRules = await GetCourtOperatingRulesInternalAsync(connection, transaction, header.CourtId, ct);
            var activeLegacyRules = await GetActiveRecurringRulesForCourtInternalAsync(
                connection,
                transaction,
                complexId,
                header.CourtId,
                ct);

            var validSlots = new List<(DateTimeOffset StartTimeUtc, DateTimeOffset EndTimeUtc)>();
            var conflicts = new List<RecurringConflictItem>();

            for (var k = 0; k < weeks; k++)
            {
                var targetDate = firstExtensionDate.AddDays(7 * k);
                var slotStartUtc = ComplexTimeHelper.CombineComplexLocalToUtc(targetDate, startSpan);
                var slotEndUtc = slotStartUtc.Add(duration);
                var localStart = ComplexTimeHelper.ToComplexLocal(slotStartUtc);
                var localEnd = ComplexTimeHelper.ToComplexLocal(slotEndUtc);

                var ruleError = ValidateOperatingScheduleAndRecurringRules(
                    slotStartUtc,
                    slotEndUtc,
                    isBlock: false,
                    header.SportId,
                    courtSportIds,
                    operatingRules,
                    activeLegacyRules);

                if (ruleError is not null)
                {
                    conflicts.Add(new RecurringConflictItem(
                        targetDate,
                        localStart.ToString("HH:mm"),
                        localEnd.ToString("HH:mm"),
                        ruleError.ErrorMessage ?? "Horario fuera de franja operativa."));
                    continue;
                }

                var overlapReason = await FindOverlappingBookingReasonInternalAsync(
                    connection,
                    transaction,
                    complexId,
                    header.CourtId,
                    slotStartUtc,
                    slotEndUtc,
                    ct);

                if (overlapReason is not null)
                {
                    conflicts.Add(new RecurringConflictItem(
                        targetDate,
                        localStart.ToString("HH:mm"),
                        localEnd.ToString("HH:mm"),
                        overlapReason));
                    continue;
                }

                validSlots.Add((slotStartUtc, slotEndUtc));
            }

            if (conflicts.Count > 0 && !skipConflicts)
            {
                await transaction.RollbackAsync(ct);
                var dateSummary = string.Join(", ", conflicts.Select(c => c.Date.ToString("dd/MM/yyyy")));
                return new ExtendSeriesWriteResult(
                    BookingWriteStatus.RecurringScheduleConflict,
                    $"No se pudo extender la tanda completa porque {conflicts.Count} fecha(s) presentan conflictos ({dateSummary}). Podés activar 'Omitir fechas ocupadas' para generar las {validSlots.Count} disponibles.",
                    Conflicts: conflicts);
            }

            if (validSlots.Count == 0)
            {
                await transaction.RollbackAsync(ct);
                return new ExtendSeriesWriteResult(
                    BookingWriteStatus.RecurringScheduleConflict,
                    "Todas las fechas propuestas para extender esta tanda semanal presentan conflictos o están fuera de horario operativo.",
                    Conflicts: conflicts);
            }

            string? customerEmail = null;
            if (header.CustomerId.HasValue)
            {
                customerEmail = await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
                    "SELECT email FROM customers WHERE id = @Id AND deleted_at IS NULL LIMIT 1;",
                    new { Id = header.CustomerId.Value },
                    transaction,
                    cancellationToken: ct));
            }

            var effectivePrice = priceOverride ?? header.Price;
            var status = effectivePrice <= 0m ? "confirmed" : "pending";

            const string insertBookingSql = @"
                INSERT INTO bookings (
                    id, complex_id, court_id, sport_id, customer_id, customer_name, customer_phone,
                    customer_email, start_time_utc, end_time_utc, total_price, deposit_amount,
                    status, expires_at_utc, is_recurring, recurring_group_id, notes,
                    created_at, created_by, updated_at, updated_by
                ) VALUES (
                    @Id, @ComplexId, @CourtId, @SportId, @CustomerId, @CustomerName, @CustomerPhone,
                    @CustomerEmail, @StartTimeUtc, @EndTimeUtc, @TotalPrice, @DepositAmount,
                    @Status, @ExpiresAtUtc, @IsRecurring, @RecurringGroupId, @Notes,
                    @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy
                );";

            foreach (var (slotStartUtc, slotEndUtc) in validSlots)
            {
                var booking = new Booking
                {
                    Id = Guid.NewGuid(),
                    ComplexId = complexId,
                    CourtId = header.CourtId,
                    SportId = header.SportId,
                    CustomerId = header.CustomerId,
                    CustomerName = header.CustomerName,
                    CustomerPhone = header.CustomerPhone,
                    CustomerEmail = customerEmail,
                    StartTimeUtc = slotStartUtc,
                    EndTimeUtc = slotEndUtc,
                    TotalPrice = effectivePrice,
                    DepositAmount = 0m,
                    Status = status,
                    IsRecurring = true,
                    RecurringGroupId = header.Id,
                    Notes = header.Notes,
                    CreatedAt = now,
                    CreatedBy = userId,
                    UpdatedAt = now,
                    UpdatedBy = userId
                };

                await connection.ExecuteAsync(new CommandDefinition(
                    insertBookingSql,
                    booking,
                    transaction,
                    cancellationToken: ct));
            }

            const string updateHeaderSql = @"
                UPDATE recurring_booking_rules
                SET planned_occurrences = planned_occurrences + @AddedCount,
                    price = @EffectivePrice,
                    generation_mode = 'finite_materialized',
                    is_active = TRUE,
                    updated_at = @Now,
                    updated_by = @UserId
                WHERE id = @GroupId;";

            await connection.ExecuteAsync(new CommandDefinition(
                updateHeaderSql,
                new
                {
                    AddedCount = validSlots.Count,
                    EffectivePrice = effectivePrice,
                    Now = now,
                    UserId = userId,
                    GroupId = header.Id
                },
                transaction,
                cancellationToken: ct));

            const string countActiveSql = @"
                SELECT COUNT(*)::int
                FROM bookings
                WHERE complex_id = @ComplexId
                  AND recurring_group_id = @GroupId
                  AND deleted_at IS NULL
                  AND status NOT IN ('cancelled', 'expired');";

            var newActiveTotal = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                countActiveSql,
                new { ComplexId = complexId, GroupId = header.Id },
                transaction,
                cancellationToken: ct));

            await transaction.CommitAsync(ct);

            var response = new ExtendRecurringSeriesResponse(
                GroupId: header.Id,
                CreatedCount: validSlots.Count,
                RequestedCount: weeks,
                SkippedDates: conflicts.Select(c => c.Date).ToList(),
                NewActiveTotal: newActiveTotal);

            return new ExtendSeriesWriteResult(BookingWriteStatus.Success, Response: response);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<int> CancelFutureSeriesBookingsAsync(
        Guid groupId,
        Guid complexId,
        DateTimeOffset fromStartTimeUtc,
        string reason,
        bool refundDeposits,
        string? refundMethod,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            const string selectSql = @"
                SELECT id AS Id, deposit_amount AS DepositAmount
                FROM bookings
                WHERE complex_id = @ComplexId
                  AND recurring_group_id = @GroupId
                  AND deleted_at IS NULL
                  AND status NOT IN ('cancelled', 'completed', 'expired')
                  AND start_time_utc >= @FromStartTimeUtc
                ORDER BY start_time_utc ASC
                FOR UPDATE;";

            var targets = (await connection.QueryAsync<CancelableSeriesBookingRow>(new CommandDefinition(
                selectSql,
                new { ComplexId = complexId, GroupId = groupId, FromStartTimeUtc = fromStartTimeUtc },
                transaction,
                cancellationToken: ct))).AsList();

            if (targets.Count == 0)
            {
                await transaction.RollbackAsync(ct);
                return 0;
            }

            var targetIds = targets.Select(t => t.Id).ToArray();
            var cancelNote = $"[Cancelado en tanda: {reason.Trim()}]";

            const string cancelSql = @"
                UPDATE bookings
                SET status = 'cancelled',
                    notes = CASE
                        WHEN notes IS NULL OR notes = '' THEN @CancelNote
                        ELSE CONCAT(notes, ' | ', @CancelNote)
                    END,
                    updated_at = @Now,
                    updated_by = @UserId
                WHERE id = ANY(@Ids)
                  AND complex_id = @ComplexId;";

            await connection.ExecuteAsync(new CommandDefinition(
                cancelSql,
                new { Ids = targetIds, ComplexId = complexId, CancelNote = cancelNote, Now = now, UserId = userId },
                transaction,
                cancellationToken: ct));

            if (refundDeposits)
            {
                var method = string.IsNullOrWhiteSpace(refundMethod) ? "cash" : refundMethod.Trim().ToLowerInvariant();
                const string insertRefundSql = @"
                    INSERT INTO payments (
                        id, booking_id, amount, payment_method, payment_type, status, receipt_url, notes, created_at, created_by
                    ) VALUES (
                        @Id, @BookingId, @Amount, @PaymentMethod, 'refund', 'approved', NULL, @Notes, @CreatedAt, @CreatedBy
                    );";

                foreach (var target in targets.Where(t => t.DepositAmount > 0m))
                {
                    await connection.ExecuteAsync(new CommandDefinition(
                        insertRefundSql,
                        new
                        {
                            Id = Guid.NewGuid(),
                            BookingId = target.Id,
                            Amount = -target.DepositAmount,
                            PaymentMethod = method,
                            Notes = $"Reembolso por cancelación de tanda: {reason.Trim()}",
                            CreatedAt = now,
                            CreatedBy = userId
                        },
                        transaction,
                        cancellationToken: ct));
                }
            }

            // Q4-A: Liberar cupones aplicados en los turnos futuros cancelados de la tanda
            await _couponRepository.ReleaseByBookingsInTransactionAsync(
                connection,
                transaction,
                complexId,
                targetIds,
                userId,
                now,
                reason,
                ct);

            await transaction.CommitAsync(ct);
            return targets.Count;
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<BookingWriteResult> ApplyCouponToBookingAsync(
        Guid bookingId,
        Guid complexId,
        string couponCode,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            const string lockBookingSql = @"
                SELECT
                    id AS Id,
                    complex_id AS ComplexId,
                    court_id AS CourtId,
                    sport_id AS SportId,
                    customer_id AS CustomerId,
                    customer_name AS CustomerName,
                    customer_phone AS CustomerPhone,
                    customer_email AS CustomerEmail,
                    total_price AS TotalPrice,
                    original_price AS OriginalPrice,
                    quick_discount_percent AS QuickDiscountPercent,
                    coupon_id AS CouponId,
                    coupon_code_snapshot AS CouponCodeSnapshot,
                    coupon_discount_amount AS CouponDiscountAmount,
                    deposit_amount AS DepositAmount,
                    status AS Status,
                    tournament_match_id AS TournamentMatchId,
                    event_id AS EventId
                FROM bookings
                WHERE id = @BookingId
                  AND complex_id = @ComplexId
                  AND deleted_at IS NULL
                FOR UPDATE;";

            var booking = await connection.QueryFirstOrDefaultAsync<Booking>(new CommandDefinition(
                lockBookingSql,
                new { BookingId = bookingId, ComplexId = complexId },
                transaction,
                cancellationToken: ct));

            if (booking is null)
            {
                await transaction.RollbackAsync(ct);
                return new BookingWriteResult(BookingWriteStatus.NotFound);
            }

            if (booking.Status is "cancelled" or "blocked" or "expired" or "completed")
            {
                await transaction.RollbackAsync(ct);
                return new BookingWriteResult(
                    BookingWriteStatus.CouponInvalid,
                    ErrorMessage: "No se puede aplicar un cupón a un turno completado, cancelado, vencido o a un bloqueo operativo.");
            }

            if (booking.TournamentMatchId.HasValue || booking.EventId.HasValue)
            {
                await transaction.RollbackAsync(ct);
                return new BookingWriteResult(
                    BookingWriteStatus.CouponInvalid,
                    ErrorMessage: "Los cupones solo aplican a turnos individuales o fechas de tandas semanales, no a partidos de torneo ni eventos.");
            }

            if (booking.CouponId.HasValue)
            {
                await transaction.RollbackAsync(ct);
                return new BookingWriteResult(
                    BookingWriteStatus.CouponInvalid,
                    ErrorMessage: "Este turno ya posee un cupón de descuento aplicado.");
            }

            // Resolver o crear el cliente si es una reserva histórica sin customer_id vinculado
            var resolvedCustomerId = booking.CustomerId;
            if (!resolvedCustomerId.HasValue)
            {
                const string lookupCustomerSql = @"
                    SELECT id
                    FROM customers
                    WHERE complex_id = @ComplexId
                      AND phone = @Phone
                      AND deleted_at IS NULL
                    LIMIT 1;";

                resolvedCustomerId = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
                    lookupCustomerSql,
                    new { ComplexId = complexId, Phone = booking.CustomerPhone },
                    transaction,
                    cancellationToken: ct));

                if (!resolvedCustomerId.HasValue)
                {
                    var newCustomerId = Guid.NewGuid();
                    const string insertCustomerSql = @"
                        INSERT INTO customers (
                            id, complex_id, customer_type, name, phone, email, is_active,
                            created_at, created_by, updated_at, updated_by
                        ) VALUES (
                            @Id, @ComplexId, 'individual', @Name, @Phone, @Email, TRUE,
                            @Now, @UserId, @Now, @UserId
                        );";

                    await connection.ExecuteAsync(new CommandDefinition(
                        insertCustomerSql,
                        new
                        {
                            Id = newCustomerId,
                            ComplexId = complexId,
                            Name = booking.CustomerName,
                            Phone = booking.CustomerPhone,
                            Email = booking.CustomerEmail,
                            Now = now,
                            UserId = userId
                        },
                        transaction,
                        cancellationToken: ct));

                    resolvedCustomerId = newCustomerId;
                }
            }

            var redemption = await _couponRepository.RedeemInTransactionAsync(
                connection,
                transaction,
                complexId,
                couponCode,
                booking.Id,
                resolvedCustomerId.Value,
                booking.SportId,
                booking.TotalPrice,
                userId,
                now,
                ct);

            if (!redemption.Success || !redemption.CouponId.HasValue)
            {
                await transaction.RollbackAsync(ct);
                return new BookingWriteResult(
                    BookingWriteStatus.CouponInvalid,
                    ErrorMessage: redemption.ErrorMessage ?? "El cupón no pudo aplicarse al turno.");
            }

            if (booking.DepositAmount > redemption.FinalPrice)
            {
                await transaction.RollbackAsync(ct);
                return new BookingWriteResult(
                    BookingWriteStatus.CouponInvalid,
                    ErrorMessage: $"No se puede aplicar el cupón porque el valor final (${redemption.FinalPrice:N0}) resultaría menor a lo ya abonado (${booking.DepositAmount:N0}).");
            }

            var nextStatus = booking.DepositAmount >= redemption.FinalPrice ? "confirmed" : booking.Status;

            const string updateBookingSql = @"
                UPDATE bookings
                SET customer_id = @CustomerId,
                    original_price = COALESCE(original_price, total_price),
                    coupon_id = @CouponId,
                    coupon_code_snapshot = @CouponCodeSnapshot,
                    coupon_discount_amount = @CouponDiscountAmount,
                    total_price = @FinalPrice,
                    status = @NextStatus,
                    updated_at = @Now,
                    updated_by = @UserId
                WHERE id = @BookingId;";

            await connection.ExecuteAsync(new CommandDefinition(
                updateBookingSql,
                new
                {
                    BookingId = booking.Id,
                    CustomerId = resolvedCustomerId.Value,
                    CouponId = redemption.CouponId.Value,
                    CouponCodeSnapshot = redemption.CouponCode,
                    CouponDiscountAmount = redemption.DiscountApplied,
                    redemption.FinalPrice,
                    NextStatus = nextStatus,
                    Now = now,
                    UserId = userId
                },
                transaction,
                cancellationToken: ct));

            await transaction.CommitAsync(ct);
            return new BookingWriteResult(BookingWriteStatus.Success);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }
}
