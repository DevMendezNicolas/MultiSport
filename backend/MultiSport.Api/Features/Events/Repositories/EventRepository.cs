using System.Data.Common;
using System.Text.Json;
using Dapper;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Bookings.Models.Entities;
using MultiSport.Api.Features.Events.Models.Dtos;
using MultiSport.Api.Features.Events.Models.Entities;
using MultiSport.Api.Features.Events.Services;

namespace MultiSport.Api.Features.Events.Repositories;

public sealed class EventRepository : IEventRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly IDbConnectionFactory _connectionFactory;

    private sealed record CourtBasicRow(Guid Id, string Name);
    private sealed record CustomerBasicRow(Guid Id, string Name, string Phone, string? Email);
    private sealed record CourtSportRow(Guid CourtId, Guid SportId, string SportName, decimal BasePrice, int DurationMinutes);
    private sealed record CourtRuleRow(Guid CourtId, Guid SportId, string SportName, int DayOfWeek, TimeOnly StartTime, TimeOnly EndTime, decimal Price, int DurationMinutes);
    private sealed class BookingConflictRow
    {
        public Guid Id { get; set; }
        public Guid CourtId { get; set; }
        public string CourtName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public DateTimeOffset StartTimeUtc { get; set; }
        public DateTimeOffset EndTimeUtc { get; set; }
        public Guid? TournamentMatchId { get; set; }
        public Guid? EventId { get; set; }
        public string? EventTitle { get; set; }
        public bool IsRecurring { get; set; }
        public string? Notes { get; set; }
    }

    private sealed record EventCourtRawRow(
        Guid Id,
        Guid CourtId,
        string CourtName,
        decimal CalculatedBaseCost,
        string PricingBreakdownJson
    );

    public EventRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public async Task<IReadOnlyList<EventSummaryDto>> GetListAsync(
        Guid complexId,
        string? status,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        Guid? customerId,
        string? search,
        CancellationToken ct)
    {
        var normalizedStatus = string.IsNullOrWhiteSpace(status) ? null : status.Trim().ToLowerInvariant();
        var searchPattern = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";

        const string sql = @"
            SELECT
                e.id AS Id,
                e.customer_id AS CustomerId,
                c.name AS CustomerName,
                c.phone AS CustomerPhone,
                e.title AS Title,
                e.event_type AS EventType,
                e.status AS Status,
                e.start_time_utc AS StartTimeUtc,
                e.end_time_utc AS EndTimeUtc,
                e.estimated_attendees AS EstimatedAttendees,
                COALESCE(ec_agg.courts_count, 0)::int AS CourtsCount,
                COALESCE(ec_agg.court_names, '') AS CourtNames,
                e.base_cost AS BaseCost,
                e.pricing_mode AS PricingMode,
                e.reference_base_cost AS ReferenceBaseCost,
                e.final_price AS FinalPrice,
                e.paid_amount AS PaidAmount,
                (e.final_price - e.paid_amount) AS Balance,
                e.created_at AS CreatedAt
            FROM events e
            JOIN customers c ON c.id = e.customer_id
            LEFT JOIN (
                SELECT
                    ec.event_id,
                    COUNT(*) AS courts_count,
                    STRING_AGG(co.name, ', ' ORDER BY co.name) AS court_names
                FROM event_courts ec
                JOIN courts co ON co.id = ec.court_id
                GROUP BY ec.event_id
            ) ec_agg ON ec_agg.event_id = e.id
            WHERE e.complex_id = @ComplexId
              AND e.deleted_at IS NULL
              AND (@Status IS NULL OR e.status = @Status)
              AND (@CustomerId IS NULL OR e.customer_id = @CustomerId)
              AND (@FromUtc IS NULL OR e.end_time_utc > @FromUtc)
              AND (@ToUtc IS NULL OR e.start_time_utc < @ToUtc)
              AND (
                  @SearchPattern IS NULL
                  OR e.title ILIKE @SearchPattern
                  OR c.name ILIKE @SearchPattern
                  OR c.phone ILIKE @SearchPattern
              )
            ORDER BY e.start_time_utc DESC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<EventSummaryDto>(new CommandDefinition(
            sql,
            new
            {
                ComplexId = complexId,
                Status = normalizedStatus,
                FromUtc = fromUtc,
                ToUtc = toUtc,
                CustomerId = customerId,
                SearchPattern = searchPattern
            },
            cancellationToken: ct));

        return rows.AsList();
    }

    public async Task<EventDetailResponse?> GetDetailByIdAsync(Guid complexId, Guid eventId, CancellationToken ct)
    {
        const string eventSql = @"
            SELECT
                e.id AS Id,
                e.complex_id AS ComplexId,
                e.customer_id AS CustomerId,
                c.name AS CustomerName,
                c.phone AS CustomerPhone,
                c.email AS CustomerEmail,
                c.customer_type AS CustomerType,
                e.title AS Title,
                e.event_type AS EventType,
                e.status AS Status,
                e.start_time_utc AS StartTimeUtc,
                e.end_time_utc AS EndTimeUtc,
                e.estimated_attendees AS EstimatedAttendees,
                e.allow_outside_operating_hours AS AllowOutsideOperatingHours,
                e.pricing_mode AS PricingMode,
                e.reference_base_cost AS ReferenceBaseCost,
                e.base_cost AS BaseCost,
                e.surcharge_percentage AS SurchargePercentage,
                e.surcharge_amount AS SurchargeAmount,
                e.discount_type AS DiscountType,
                e.discount_value AS DiscountValue,
                e.discount_amount AS DiscountAmount,
                e.final_price AS FinalPrice,
                e.paid_amount AS PaidAmount,
                (e.final_price - e.paid_amount) AS Balance,
                e.notes AS Notes,
                e.cancellation_reason AS CancellationReason,
                e.created_at AS CreatedAt,
                e.updated_at AS UpdatedAt
            FROM events e
            JOIN customers c ON c.id = e.customer_id
            WHERE e.id = @EventId
              AND e.complex_id = @ComplexId
              AND e.deleted_at IS NULL;";

        const string courtsSql = @"
            SELECT
                ec.id AS Id,
                ec.court_id AS CourtId,
                co.name AS CourtName,
                ec.calculated_base_cost AS CalculatedBaseCost,
                ec.pricing_breakdown_json::text AS PricingBreakdownJson
            FROM event_courts ec
            JOIN courts co ON co.id = ec.court_id
            WHERE ec.event_id = @EventId
            ORDER BY co.name ASC;";

        const string paymentsSql = @"
            SELECT
                id AS Id,
                event_id AS EventId,
                amount AS Amount,
                payment_method AS PaymentMethod,
                payment_type AS PaymentType,
                status AS Status,
                receipt_url AS ReceiptUrl,
                notes AS Notes,
                created_at AS CreatedAt
            FROM event_payments
            WHERE event_id = @EventId
            ORDER BY created_at ASC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var row = await connection.QuerySingleOrDefaultAsync<dynamic>(new CommandDefinition(
            eventSql,
            new { ComplexId = complexId, EventId = eventId },
            cancellationToken: ct));

        if (row is null)
        {
            return null;
        }

        var courtRows = (await connection.QueryAsync<EventCourtRawRow>(new CommandDefinition(
            courtsSql,
            new { EventId = eventId },
            cancellationToken: ct))).AsList();

        var courts = courtRows.Select(cr =>
        {
            IReadOnlyList<EventPricingSegmentDto> segments = Array.Empty<EventPricingSegmentDto>();
            if (!string.IsNullOrWhiteSpace(cr.PricingBreakdownJson))
            {
                segments = JsonSerializer.Deserialize<List<EventPricingSegmentDto>>(cr.PricingBreakdownJson, JsonOptions)
                           ?? new List<EventPricingSegmentDto>();
            }

            return new EventCourtDetailDto(
                cr.Id,
                cr.CourtId,
                cr.CourtName,
                cr.CalculatedBaseCost,
                segments);
        }).ToList();

        var payments = (await connection.QueryAsync<EventPaymentResponse>(new CommandDefinition(
            paymentsSql,
            new { EventId = eventId },
            cancellationToken: ct))).AsList();

        return new EventDetailResponse(
            Id: (Guid)row.id,
            ComplexId: (Guid)row.complexid,
            CustomerId: (Guid)row.customerid,
            CustomerName: (string)row.customername,
            CustomerPhone: (string)row.customerphone,
            CustomerEmail: (string?)row.customeremail,
            CustomerType: (string)row.customertype,
            Title: (string)row.title,
            EventType: (string)row.eventtype,
            Status: (string)row.status,
            StartTimeUtc: (DateTimeOffset)row.starttimeutc,
            EndTimeUtc: (DateTimeOffset)row.endtimeutc,
            EstimatedAttendees: (int?)row.estimatedattendees,
            AllowOutsideOperatingHours: (bool)row.allowoutsideoperatinghours,
            BaseCost: (decimal)row.basecost,
            SurchargePercentage: (decimal)row.surchargepercentage,
            SurchargeAmount: (decimal)row.surchargeamount,
            DiscountType: (string?)row.discounttype,
            DiscountValue: (decimal)row.discountvalue,
            DiscountAmount: (decimal)row.discountamount,
            FinalPrice: (decimal)row.finalprice,
            PaidAmount: (decimal)row.paidamount,
            Balance: (decimal)row.balance,
            Notes: (string?)row.notes,
            CancellationReason: (string?)row.cancellationreason,
            CreatedAt: (DateTimeOffset)row.createdat,
            UpdatedAt: (DateTimeOffset)row.updatedat,
            Courts: courts,
            Payments: payments,
            PricingMode: (string)row.pricingmode,
            ReferenceBaseCost: (decimal?)row.referencebasecost
        );
    }

    public async Task<EventEntity?> GetEntityByIdAsync(Guid complexId, Guid eventId, CancellationToken ct)
    {
        const string sql = @"
            SELECT
                id AS Id,
                complex_id AS ComplexId,
                customer_id AS CustomerId,
                title AS Title,
                event_type AS EventType,
                status AS Status,
                start_time_utc AS StartTimeUtc,
                end_time_utc AS EndTimeUtc,
                estimated_attendees AS EstimatedAttendees,
                allow_outside_operating_hours AS AllowOutsideOperatingHours,
                pricing_mode AS PricingMode,
                reference_base_cost AS ReferenceBaseCost,
                base_cost AS BaseCost,
                surcharge_percentage AS SurchargePercentage,
                surcharge_amount AS SurchargeAmount,
                discount_type AS DiscountType,
                discount_value AS DiscountValue,
                discount_amount AS DiscountAmount,
                final_price AS FinalPrice,
                paid_amount AS PaidAmount,
                notes AS Notes,
                cancellation_reason AS CancellationReason,
                created_at AS CreatedAt,
                created_by AS CreatedBy,
                updated_at AS UpdatedAt,
                updated_by AS UpdatedBy,
                deleted_at AS DeletedAt,
                deleted_by AS DeletedBy
            FROM events
            WHERE id = @EventId
              AND complex_id = @ComplexId
              AND deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<EventEntity>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, EventId = eventId },
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<CourtPricingInput>> GetCourtPricingInputsAsync(
        Guid complexId,
        IReadOnlyList<Guid> courtIds,
        CancellationToken ct)
    {
        var ids = courtIds.Distinct().ToArray();
        if (ids.Length == 0)
        {
            return Array.Empty<CourtPricingInput>();
        }

        const string courtsSql = @"
            SELECT id AS Id, name AS Name
            FROM courts
            WHERE complex_id = @ComplexId
              AND id = ANY(@CourtIds)
              AND deleted_at IS NULL
              AND is_active = TRUE
            ORDER BY name ASC;";

        const string sportsSql = @"
            SELECT
                cs.court_id AS CourtId,
                cs.sport_id AS SportId,
                s.name AS SportName,
                cs.base_price AS BasePrice,
                cs.duration_minutes AS DurationMinutes
            FROM courts_sports cs
            JOIN courts c ON c.id = cs.court_id
            JOIN sports s ON s.id = cs.sport_id
            WHERE c.complex_id = @ComplexId
              AND cs.court_id = ANY(@CourtIds)
              AND c.deleted_at IS NULL
              AND s.deleted_at IS NULL;";

        const string rulesSql = @"
            SELECT
                cs.court_id AS CourtId,
                cs.sport_id AS SportId,
                s.name AS SportName,
                cpr.day_of_week AS DayOfWeek,
                cpr.start_time AS StartTime,
                cpr.end_time AS EndTime,
                cpr.price AS Price,
                cpr.duration_minutes AS DurationMinutes
            FROM court_pricing_rules cpr
            JOIN courts_sports cs ON cs.id = cpr.court_sport_id
            JOIN courts c ON c.id = cs.court_id
            JOIN sports s ON s.id = cs.sport_id
            WHERE c.complex_id = @ComplexId
              AND cs.court_id = ANY(@CourtIds)
              AND c.deleted_at IS NULL
              AND s.deleted_at IS NULL
            ORDER BY cpr.day_of_week ASC, cpr.start_time ASC;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);

        var courts = (await connection.QueryAsync<CourtBasicRow>(new CommandDefinition(
            courtsSql,
            new { ComplexId = complexId, CourtIds = ids },
            cancellationToken: ct))).AsList();

        var sports = (await connection.QueryAsync<CourtSportRow>(new CommandDefinition(
            sportsSql,
            new { ComplexId = complexId, CourtIds = ids },
            cancellationToken: ct))).AsList();

        var rules = (await connection.QueryAsync<CourtRuleRow>(new CommandDefinition(
            rulesSql,
            new { ComplexId = complexId, CourtIds = ids },
            cancellationToken: ct))).AsList();

        var sportsByCourt = sports
            .GroupBy(s => s.CourtId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<CourtSportFallbackRate>)g.Select(s =>
                    new CourtSportFallbackRate(s.SportId, s.SportName, s.BasePrice, s.DurationMinutes)).ToList());

        var rulesByCourt = rules
            .GroupBy(r => r.CourtId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<CourtPricingRuleInput>)g.Select(r =>
                    new CourtPricingRuleInput(r.SportId, r.SportName, r.DayOfWeek, r.StartTime, r.EndTime, r.Price, r.DurationMinutes)).ToList());

        return courts.Select(c => new CourtPricingInput(
            CourtId: c.Id,
            CourtName: c.Name,
            FallbackRates: sportsByCourt.TryGetValue(c.Id, out var fb) ? fb : Array.Empty<CourtSportFallbackRate>(),
            Rules: rulesByCourt.TryGetValue(c.Id, out var rl) ? rl : Array.Empty<CourtPricingRuleInput>()
        )).ToList();
    }

    public async Task<IReadOnlyList<EventConflictDto>> FindConflictsAsync(
        Guid complexId,
        IReadOnlyList<Guid> courtIds,
        DateTimeOffset startTimeUtc,
        DateTimeOffset endTimeUtc,
        Guid? excludeEventId,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await FindConflictsInternalAsync(connection, null, complexId, courtIds, startTimeUtc, endTimeUtc, excludeEventId, ct);
    }

    public async Task<EventWriteResult> CreateEventAtomicallyAsync(
        EventEntity ev,
        IReadOnlyList<EventCourtEntity> eventCourts,
        EventPaymentEntity? initialPayment,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            var customer = await GetCustomerBasicInternalAsync(connection, transaction, ev.ComplexId, ev.CustomerId, ct);
            if (customer is null)
            {
                await transaction.RollbackAsync(ct);
                return new EventWriteResult(EventWriteStatus.CustomerNotFound, "El cliente seleccionado no existe en el complejo.");
            }

            var requestedCourtIds = eventCourts.Select(c => c.CourtId).Distinct().ToArray();
            var lockedCourts = await LockCourtsInDeterministicOrderAsync(connection, transaction, ev.ComplexId, requestedCourtIds, ct);
            if (lockedCourts.Count != requestedCourtIds.Length)
            {
                await transaction.RollbackAsync(ct);
                return new EventWriteResult(EventWriteStatus.CourtNotFound, "Una o más canchas seleccionadas no existen o no se encuentran activas en el complejo.");
            }

            var firstSportByCourt = await GetFirstSportPerCourtInternalAsync(connection, transaction, requestedCourtIds, ct);
            if (firstSportByCourt.Count != requestedCourtIds.Length)
            {
                await transaction.RollbackAsync(ct);
                return new EventWriteResult(EventWriteStatus.CourtWithoutSports, "Todas las canchas seleccionadas deben tener al menos una disciplina configurada.");
            }

            // Verificar conflictos bajo bloqueo transaccional (reservas, bloqueos, torneos, otros eventos y turnos fijos)
            var conflicts = await FindConflictsInternalAsync(
                connection,
                transaction,
                ev.ComplexId,
                requestedCourtIds,
                ev.StartTimeUtc,
                ev.EndTimeUtc,
                excludeEventId: null,
                ct);

            if (conflicts.Count > 0)
            {
                await transaction.RollbackAsync(ct);
                return new EventWriteResult(
                    EventWriteStatus.Conflict,
                    BuildConflictSummaryMessage(conflicts),
                    conflicts);
            }

            const string insertEventSql = @"
                INSERT INTO events (
                    id, complex_id, customer_id, title, event_type, status,
                    start_time_utc, end_time_utc, estimated_attendees, allow_outside_operating_hours,
                    pricing_mode, reference_base_cost,
                    base_cost, surcharge_percentage, surcharge_amount,
                    discount_type, discount_value, discount_amount, final_price, paid_amount,
                    notes, cancellation_reason, created_at, created_by, updated_at, updated_by
                ) VALUES (
                    @Id, @ComplexId, @CustomerId, @Title, @EventType, @Status,
                    @StartTimeUtc, @EndTimeUtc, @EstimatedAttendees, @AllowOutsideOperatingHours,
                    @PricingMode, @ReferenceBaseCost,
                    @BaseCost, @SurchargePercentage, @SurchargeAmount,
                    @DiscountType, @DiscountValue, @DiscountAmount, @FinalPrice, @PaidAmount,
                    @Notes, @CancellationReason, @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy
                );";

            await connection.ExecuteAsync(new CommandDefinition(insertEventSql, ev, transaction, cancellationToken: ct));

            await InsertEventCourtsAndTechnicalBookingsAsync(
                connection,
                transaction,
                ev,
                customer,
                eventCourts,
                firstSportByCourt,
                ct);

            if (initialPayment is not null)
            {
                const string insertPaymentSql = @"
                    INSERT INTO event_payments (
                        id, event_id, amount, payment_method, payment_type, status, receipt_url, notes, created_at, created_by
                    ) VALUES (
                        @Id, @EventId, @Amount, @PaymentMethod, @PaymentType, @Status, @ReceiptUrl, @Notes, @CreatedAt, @CreatedBy
                    );";

                await connection.ExecuteAsync(new CommandDefinition(insertPaymentSql, initialPayment, transaction, cancellationToken: ct));
            }

            await transaction.CommitAsync(ct);
            return new EventWriteResult(EventWriteStatus.Success);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<EventWriteResult> UpdateEventAtomicallyAsync(
        EventEntity ev,
        IReadOnlyList<EventCourtEntity> newEventCourts,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            const string existingStatusSql = @"
                SELECT status
                FROM events
                WHERE id = @EventId
                  AND complex_id = @ComplexId
                  AND deleted_at IS NULL
                FOR UPDATE;";

            var existingStatus = await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
                existingStatusSql,
                new { EventId = ev.Id, ev.ComplexId },
                transaction,
                cancellationToken: ct));

            if (existingStatus is null)
            {
                await transaction.RollbackAsync(ct);
                return new EventWriteResult(EventWriteStatus.NotFound, "El evento no fue encontrado.");
            }

            if (existingStatus == EventConstants.StatusCancelled || existingStatus == EventConstants.StatusCompleted)
            {
                await transaction.RollbackAsync(ct);
                return new EventWriteResult(
                    EventWriteStatus.InvalidState,
                    "No se puede editar un evento que ya fue cancelado o completado.");
            }

            var customer = await GetCustomerBasicInternalAsync(connection, transaction, ev.ComplexId, ev.CustomerId, ct);
            if (customer is null)
            {
                await transaction.RollbackAsync(ct);
                return new EventWriteResult(EventWriteStatus.CustomerNotFound, "El cliente seleccionado no existe en el complejo.");
            }

            const string oldCourtsSql = "SELECT court_id FROM event_courts WHERE event_id = @EventId;";
            var oldCourtIds = (await connection.QueryAsync<Guid>(new CommandDefinition(
                oldCourtsSql,
                new { EventId = ev.Id },
                transaction,
                cancellationToken: ct))).AsList();

            var newCourtIds = newEventCourts.Select(c => c.CourtId).Distinct().ToArray();
            var allCourtIdsToLock = oldCourtIds.Concat(newCourtIds).Distinct().ToArray();

            // Bloquear TODAS las canchas involucradas (anteriores + nuevas) en orden determinístico ascendente
            await LockCourtsInDeterministicOrderAsync(connection, transaction, ev.ComplexId, allCourtIdsToLock, ct);

            // Verificar que todas las canchas nuevas existan y estén activas
            const string verifyActiveCourtsSql = @"
                SELECT id
                FROM courts
                WHERE id = ANY(@CourtIds)
                  AND complex_id = @ComplexId
                  AND deleted_at IS NULL
                  AND is_active = TRUE;";

            var activeNewCourtIds = (await connection.QueryAsync<Guid>(new CommandDefinition(
                verifyActiveCourtsSql,
                new { CourtIds = newCourtIds, ev.ComplexId },
                transaction,
                cancellationToken: ct))).AsList();

            if (activeNewCourtIds.Count != newCourtIds.Length)
            {
                await transaction.RollbackAsync(ct);
                return new EventWriteResult(EventWriteStatus.CourtNotFound, "Una o más canchas seleccionadas no existen o no se encuentran activas en el complejo.");
            }

            var firstSportByCourt = await GetFirstSportPerCourtInternalAsync(connection, transaction, newCourtIds, ct);
            if (firstSportByCourt.Count != newCourtIds.Length)
            {
                await transaction.RollbackAsync(ct);
                return new EventWriteResult(EventWriteStatus.CourtWithoutSports, "Todas las canchas seleccionadas deben tener al menos una disciplina configurada.");
            }

            // Verificar conflictos excluyendo las reservas técnicas actuales de este mismo evento
            var conflicts = await FindConflictsInternalAsync(
                connection,
                transaction,
                ev.ComplexId,
                newCourtIds,
                ev.StartTimeUtc,
                ev.EndTimeUtc,
                excludeEventId: ev.Id,
                ct);

            if (conflicts.Count > 0)
            {
                await transaction.RollbackAsync(ct);
                return new EventWriteResult(
                    EventWriteStatus.Conflict,
                    BuildConflictSummaryMessage(conflicts),
                    conflicts);
            }

            // Liberar reservas técnicas anteriores de este evento dentro de la misma transacción (rollback seguro si algo falla)
            const string releaseOldBookingsSql = @"
                UPDATE bookings
                SET status = 'cancelled',
                    deleted_at = @UpdatedAt,
                    deleted_by = @UpdatedBy,
                    updated_at = @UpdatedAt,
                    updated_by = @UpdatedBy
                WHERE event_id = @EventId
                  AND complex_id = @ComplexId
                  AND deleted_at IS NULL;";

            await connection.ExecuteAsync(new CommandDefinition(
                releaseOldBookingsSql,
                new { EventId = ev.Id, ev.ComplexId, ev.UpdatedAt, ev.UpdatedBy },
                transaction,
                cancellationToken: ct));

            const string updateEventSql = @"
                UPDATE events
                SET customer_id = @CustomerId,
                    title = @Title,
                    event_type = @EventType,
                    start_time_utc = @StartTimeUtc,
                    end_time_utc = @EndTimeUtc,
                    estimated_attendees = @EstimatedAttendees,
                    pricing_mode = @PricingMode,
                    reference_base_cost = @ReferenceBaseCost,
                    base_cost = @BaseCost,
                    surcharge_percentage = @SurchargePercentage,
                    surcharge_amount = @SurchargeAmount,
                    discount_type = @DiscountType,
                    discount_value = @DiscountValue,
                    discount_amount = @DiscountAmount,
                    final_price = @FinalPrice,
                    notes = @Notes,
                    updated_at = @UpdatedAt,
                    updated_by = @UpdatedBy
                WHERE id = @Id
                  AND complex_id = @ComplexId
                  AND deleted_at IS NULL;";

            await connection.ExecuteAsync(new CommandDefinition(updateEventSql, ev, transaction, cancellationToken: ct));

            const string deleteEventCourtsSql = "DELETE FROM event_courts WHERE event_id = @EventId;";
            await connection.ExecuteAsync(new CommandDefinition(
                deleteEventCourtsSql,
                new { EventId = ev.Id },
                transaction,
                cancellationToken: ct));

            await InsertEventCourtsAndTechnicalBookingsAsync(
                connection,
                transaction,
                ev,
                customer,
                newEventCourts,
                firstSportByCourt,
                ct);

            await transaction.CommitAsync(ct);
            return new EventWriteResult(EventWriteStatus.Success);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<EventPaymentResponse?> RecordPaymentAsync(
        Guid complexId,
        EventPaymentEntity payment,
        decimal newPaidAmount,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            const string updateEventSql = @"
                UPDATE events
                SET paid_amount = @NewPaidAmount,
                    updated_at = @Now,
                    updated_by = @UserId
                WHERE id = @EventId
                  AND complex_id = @ComplexId
                  AND deleted_at IS NULL;";

            var affected = await connection.ExecuteAsync(new CommandDefinition(
                updateEventSql,
                new
                {
                    NewPaidAmount = newPaidAmount,
                    Now = now,
                    UserId = userId,
                    payment.EventId,
                    ComplexId = complexId
                },
                transaction,
                cancellationToken: ct));

            if (affected == 0)
            {
                await transaction.RollbackAsync(ct);
                return null;
            }

            const string insertPaymentSql = @"
                INSERT INTO event_payments (
                    id, event_id, amount, payment_method, payment_type, status, receipt_url, notes, created_at, created_by
                ) VALUES (
                    @Id, @EventId, @Amount, @PaymentMethod, @PaymentType, @Status, @ReceiptUrl, @Notes, @CreatedAt, @CreatedBy
                );";

            await connection.ExecuteAsync(new CommandDefinition(insertPaymentSql, payment, transaction, cancellationToken: ct));
            await transaction.CommitAsync(ct);

            return new EventPaymentResponse(
                payment.Id,
                payment.EventId,
                payment.Amount,
                payment.PaymentMethod,
                payment.PaymentType,
                payment.Status,
                payment.ReceiptUrl,
                payment.Notes,
                payment.CreatedAt);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<bool> CancelEventAtomicallyAsync(
        Guid complexId,
        Guid eventId,
        string reason,
        EventPaymentEntity? refundPayment,
        decimal newPaidAmount,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            const string cancelEventSql = @"
                UPDATE events
                SET status = 'cancelled',
                    cancellation_reason = @Reason,
                    paid_amount = @NewPaidAmount,
                    updated_at = @Now,
                    updated_by = @UserId
                WHERE id = @EventId
                  AND complex_id = @ComplexId
                  AND deleted_at IS NULL
                  AND status = 'confirmed';";

            var affected = await connection.ExecuteAsync(new CommandDefinition(
                cancelEventSql,
                new
                {
                    EventId = eventId,
                    ComplexId = complexId,
                    Reason = reason.Trim(),
                    NewPaidAmount = newPaidAmount,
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

            // Cancelar todas las reservas técnicas vinculadas para liberar las canchas inmediatamente
            const string cancelBookingsSql = @"
                UPDATE bookings
                SET status = 'cancelled',
                    notes = CASE
                        WHEN notes IS NULL OR notes = '' THEN @CancelNote
                        ELSE notes || ' | ' || @CancelNote
                    END,
                    updated_at = @Now,
                    updated_by = @UserId
                WHERE event_id = @EventId
                  AND complex_id = @ComplexId
                  AND deleted_at IS NULL
                  AND status NOT IN ('cancelled', 'expired');";

            await connection.ExecuteAsync(new CommandDefinition(
                cancelBookingsSql,
                new
                {
                    EventId = eventId,
                    ComplexId = complexId,
                    CancelNote = $"Evento cancelado: {reason.Trim()}",
                    Now = now,
                    UserId = userId
                },
                transaction,
                cancellationToken: ct));

            if (refundPayment is not null)
            {
                const string insertRefundSql = @"
                    INSERT INTO event_payments (
                        id, event_id, amount, payment_method, payment_type, status, receipt_url, notes, created_at, created_by
                    ) VALUES (
                        @Id, @EventId, @Amount, @PaymentMethod, @PaymentType, @Status, @ReceiptUrl, @Notes, @CreatedAt, @CreatedBy
                    );";

                await connection.ExecuteAsync(new CommandDefinition(insertRefundSql, refundPayment, transaction, cancellationToken: ct));
            }

            await transaction.CommitAsync(ct);
            return true;
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<int> CompleteExpiredConfirmedEventsAsync(
        DateTimeOffset utcNow,
        CancellationToken ct)
    {
        const string sql = @"
            UPDATE events
            SET status = 'completed',
                updated_at = @UtcNow
            WHERE status = 'confirmed'
              AND deleted_at IS NULL
              AND end_time_utc <= @UtcNow;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new { UtcNow = utcNow },
            cancellationToken: ct));
    }

    private static async Task<CustomerBasicRow?> GetCustomerBasicInternalAsync(
        DbConnection connection,
        DbTransaction transaction,
        Guid complexId,
        Guid customerId,
        CancellationToken ct)
    {
        const string sql = @"
            SELECT id AS Id, name AS Name, phone AS Phone, email AS Email
            FROM customers
            WHERE id = @CustomerId
              AND complex_id = @ComplexId
              AND deleted_at IS NULL;";

        return await connection.QuerySingleOrDefaultAsync<CustomerBasicRow>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, CustomerId = customerId },
            transaction,
            cancellationToken: ct));
    }

    private static async Task<List<Guid>> LockCourtsInDeterministicOrderAsync(
        DbConnection connection,
        DbTransaction transaction,
        Guid complexId,
        IEnumerable<Guid> courtIds,
        CancellationToken ct)
    {
        var orderedIds = courtIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .OrderBy(id => id)
            .ToArray();

        if (orderedIds.Length == 0)
        {
            return new List<Guid>();
        }

        const string sql = @"
            SELECT id
            FROM courts
            WHERE id = ANY(@CourtIds)
              AND complex_id = @ComplexId
              AND deleted_at IS NULL
              AND is_active = TRUE
            ORDER BY id ASC
            FOR UPDATE;";

        var locked = await connection.QueryAsync<Guid>(new CommandDefinition(
            sql,
            new { CourtIds = orderedIds, ComplexId = complexId },
            transaction,
            cancellationToken: ct));

        return locked.AsList();
    }

    private static async Task<Dictionary<Guid, Guid>> GetFirstSportPerCourtInternalAsync(
        DbConnection connection,
        DbTransaction transaction,
        Guid[] courtIds,
        CancellationToken ct)
    {
        const string sql = @"
            SELECT DISTINCT ON (cs.court_id)
                cs.court_id AS CourtId,
                cs.sport_id AS SportId
            FROM courts_sports cs
            JOIN sports s ON s.id = cs.sport_id
            WHERE cs.court_id = ANY(@CourtIds)
              AND s.deleted_at IS NULL
            ORDER BY cs.court_id ASC, cs.created_at ASC;";

        var rows = await connection.QueryAsync<(Guid CourtId, Guid SportId)>(new CommandDefinition(
            sql,
            new { CourtIds = courtIds },
            transaction,
            cancellationToken: ct));

        return rows.ToDictionary(r => r.CourtId, r => r.SportId);
    }

    private static async Task InsertEventCourtsAndTechnicalBookingsAsync(
        DbConnection connection,
        DbTransaction transaction,
        EventEntity ev,
        CustomerBasicRow customer,
        IReadOnlyList<EventCourtEntity> eventCourts,
        Dictionary<Guid, Guid> firstSportByCourt,
        CancellationToken ct)
    {
        const string insertEventCourtSql = @"
            INSERT INTO event_courts (
                id, event_id, court_id, calculated_base_cost, pricing_breakdown_json, created_at
            ) VALUES (
                @Id, @EventId, @CourtId, @CalculatedBaseCost, CAST(@PricingBreakdownJson AS jsonb), @CreatedAt
            );";

        const string insertBookingSql = @"
            INSERT INTO bookings (
                id, complex_id, court_id, sport_id, customer_id, customer_name, customer_phone,
                customer_email, start_time_utc, end_time_utc, total_price, deposit_amount,
                status, expires_at_utc, is_recurring, recurring_group_id, tournament_match_id, event_id, notes,
                created_at, created_by, updated_at, updated_by
            ) VALUES (
                @Id, @ComplexId, @CourtId, @SportId, @CustomerId, @CustomerName, @CustomerPhone,
                @CustomerEmail, @StartTimeUtc, @EndTimeUtc, 0, 0,
                'confirmed', NULL, FALSE, NULL, NULL, @EventId, @Notes,
                @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy
            );";

        var bookingCustomerName = ev.Title.Length > 150 ? ev.Title[..150] : ev.Title;

        foreach (var ec in eventCourts.OrderBy(c => c.CourtId))
        {
            await connection.ExecuteAsync(new CommandDefinition(insertEventCourtSql, ec, transaction, cancellationToken: ct));

            await connection.ExecuteAsync(new CommandDefinition(
                insertBookingSql,
                new
                {
                    Id = Guid.NewGuid(),
                    ev.ComplexId,
                    ec.CourtId,
                    SportId = firstSportByCourt[ec.CourtId],
                    ev.CustomerId,
                    CustomerName = bookingCustomerName,
                    CustomerPhone = customer.Phone,
                    CustomerEmail = customer.Email,
                    ev.StartTimeUtc,
                    ev.EndTimeUtc,
                    EventId = ev.Id,
                    Notes = $"Evento: {ev.Title}",
                    CreatedAt = ev.UpdatedAt,
                    CreatedBy = ev.UpdatedBy ?? ev.CreatedBy,
                    ev.UpdatedAt,
                    ev.UpdatedBy
                },
                transaction,
                cancellationToken: ct));
        }
    }

    private static async Task<IReadOnlyList<EventConflictDto>> FindConflictsInternalAsync(
        DbConnection connection,
        DbTransaction? transaction,
        Guid complexId,
        IReadOnlyList<Guid> courtIds,
        DateTimeOffset startTimeUtc,
        DateTimeOffset endTimeUtc,
        Guid? excludeEventId,
        CancellationToken ct)
    {
        var ids = courtIds.Distinct().ToArray();
        if (ids.Length == 0)
        {
            return Array.Empty<EventConflictDto>();
        }

        var conflicts = new List<EventConflictDto>();

        // 1. Verificar superposición con reservas existentes, bloqueos operativos, partidos de torneo y otros eventos
        const string bookingConflictsSql = @"
            SELECT
                b.id AS Id,
                b.court_id AS CourtId,
                c.name AS CourtName,
                b.status AS Status,
                b.customer_name AS CustomerName,
                b.start_time_utc AS StartTimeUtc,
                b.end_time_utc AS EndTimeUtc,
                b.tournament_match_id AS TournamentMatchId,
                b.event_id AS EventId,
                ev.title AS EventTitle,
                b.is_recurring AS IsRecurring,
                b.notes AS Notes
            FROM bookings b
            JOIN courts c ON c.id = b.court_id
            LEFT JOIN events ev ON ev.id = b.event_id AND ev.deleted_at IS NULL
            WHERE b.complex_id = @ComplexId
              AND b.court_id = ANY(@CourtIds)
              AND b.deleted_at IS NULL
              AND b.status NOT IN ('cancelled', 'expired')
              AND b.start_time_utc < @EndUtc
              AND b.end_time_utc > @StartUtc
              AND (@ExcludeEventId IS NULL OR b.event_id IS DISTINCT FROM @ExcludeEventId)
            ORDER BY c.name ASC, b.start_time_utc ASC;";

        var bookingConflicts = await connection.QueryAsync<BookingConflictRow>(new CommandDefinition(
            bookingConflictsSql,
            new
            {
                ComplexId = complexId,
                CourtIds = ids,
                StartUtc = startTimeUtc,
                EndUtc = endTimeUtc,
                ExcludeEventId = excludeEventId
            },
            transaction,
            cancellationToken: ct));

        foreach (var row in bookingConflicts)
        {
            var localStart = ComplexTimeHelper.ToComplexLocal(row.StartTimeUtc);
            var localEnd = ComplexTimeHelper.ToComplexLocal(row.EndTimeUtc);
            var rangeLabel = $"{localStart:HH:mm} a {localEnd:HH:mm} hs";

            var (conflictType, description) = row switch
            {
                { EventId: not null } => (
                    "event",
                    $"La cancha {row.CourtName} ya está reservada para el evento '{row.EventTitle ?? row.CustomerName}' ({rangeLabel})."),
                { TournamentMatchId: not null } => (
                    "tournament_match",
                    $"La cancha {row.CourtName} tiene un partido de torneo programado ({rangeLabel})."),
                { Status: "blocked" } => (
                    "operational_block",
                    $"La cancha {row.CourtName} posee un bloqueo operativo ({row.Notes ?? "Mantenimiento"}) de {rangeLabel}."),
                { IsRecurring: true } => (
                    "recurring_booking",
                    $"La cancha {row.CourtName} ya tiene un turno fijo reservado a nombre de {row.CustomerName} ({rangeLabel})."),
                _ => (
                    "booking",
                    $"La cancha {row.CourtName} ya tiene un turno reservado a nombre de {row.CustomerName} ({rangeLabel}).")
            };

            conflicts.Add(new EventConflictDto(
                row.CourtId,
                row.CourtName,
                conflictType,
                description,
                row.StartTimeUtc,
                row.EndTimeUtc));
        }

        // 2. Verificar superposición con turnos fijos activos (recurring_booking_rules), incluyendo derrames nocturnos
        const string courtsLookupSql = "SELECT id AS Id, name AS Name FROM courts WHERE id = ANY(@CourtIds) AND complex_id = @ComplexId;";
        var courtNameMap = (await connection.QueryAsync<CourtBasicRow>(new CommandDefinition(
            courtsLookupSql,
            new { CourtIds = ids, ComplexId = complexId },
            transaction,
            cancellationToken: ct))).ToDictionary(c => c.Id, c => c.Name);

        const string recurringSql = @"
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
                notes AS Notes
            FROM recurring_booking_rules
            WHERE complex_id = @ComplexId
              AND court_id = ANY(@CourtIds)
              AND is_active = TRUE
              AND generation_mode = 'legacy_infinite'
              AND deleted_at IS NULL;";

        var recurringRules = (await connection.QueryAsync<RecurringBookingRule>(new CommandDefinition(
            recurringSql,
            new { ComplexId = complexId, CourtIds = ids },
            transaction,
            cancellationToken: ct))).AsList();

        if (recurringRules.Count > 0)
        {
            var slices = ComplexTimeHelper.SplitIntoComplexLocalDaySlices(startTimeUtc, endTimeUtc);

            foreach (var slice in slices)
            {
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
                            var courtName = courtNameMap.TryGetValue(rule.CourtId, out var name) ? name : "Cancha";
                            var dayName = ComplexTimeHelper.GetDayOfWeekName(slice.DayOfWeek);
                            var pStart = FormatTimeSpan(projected.Start);
                            var pEnd = FormatTimeSpan(projected.End);
                            var conflictStartUtc = ComplexTimeHelper.CombineComplexLocalToUtc(slice.LocalDate, projected.Start);
                            var conflictEndUtc = ComplexTimeHelper.CombineComplexLocalToUtc(slice.LocalDate, projected.End);

                            conflicts.Add(new EventConflictDto(
                                rule.CourtId,
                                courtName,
                                "recurring_booking",
                                $"La cancha {courtName} tiene un turno fijo activo el día {dayName} a nombre de {rule.CustomerName} ({pStart} a {pEnd} hs).",
                                conflictStartUtc,
                                conflictEndUtc));
                        }
                    }
                }
            }
        }

        return conflicts;
    }

    private static string BuildConflictSummaryMessage(IReadOnlyList<EventConflictDto> conflicts)
    {
        if (conflicts.Count == 1)
        {
            return conflicts[0].Description;
        }

        var distinctCourts = conflicts.Select(c => c.CourtName).Distinct().ToList();
        return $"Se detectaron {conflicts.Count} conflictos de disponibilidad en: {string.Join(", ", distinctCourts)}. {conflicts[0].Description}";
    }

    private static string FormatTimeSpan(TimeSpan ts) =>
        ts >= ComplexTimeHelper.EndOfDayTimeSpan
            ? "24:00"
            : $"{(int)ts.TotalHours:D2}:{ts.Minutes:D2}";
}
