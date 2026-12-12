using Dapper;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Customers.Models.Dtos;
using MultiSport.Api.Features.Customers.Models.Entities;

namespace MultiSport.Api.Features.Customers.Repositories;

public sealed class CustomerRepository : ICustomerRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public CustomerRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public async Task<PagedCustomersResponse> GetPagedAsync(
        Guid complexId,
        string? query,
        string? customerType,
        bool? isActive,
        int page,
        int pageSize,
        CancellationToken ct)
    {
        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);
        var offset = (normalizedPage - 1) * normalizedPageSize;
        var searchPattern = string.IsNullOrWhiteSpace(query) ? null : $"%{query.Trim()}%";
        var normalizedType = string.IsNullOrWhiteSpace(customerType) ? null : customerType.Trim().ToLowerInvariant();

        const string countSql = @"
            SELECT COUNT(*)
            FROM customers c
            WHERE c.complex_id = @ComplexId
              AND c.deleted_at IS NULL
              AND (@CustomerType IS NULL OR c.customer_type = @CustomerType)
              AND (@IsActive IS NULL OR c.is_active = @IsActive)
              AND (
                  @SearchPattern IS NULL
                  OR c.name ILIKE @SearchPattern
                  OR c.phone ILIKE @SearchPattern
                  OR COALESCE(c.email, '') ILIKE @SearchPattern
                  OR COALESCE(c.document_number, '') ILIKE @SearchPattern
              );";

        const string itemsSql = @"
            SELECT
                c.id AS Id,
                c.customer_type AS CustomerType,
                c.name AS Name,
                c.document_number AS DocumentNumber,
                c.phone AS Phone,
                c.email AS Email,
                c.notes AS Notes,
                c.is_active AS IsActive,
                COALESCE(b_stats.total_bookings, 0)::int AS TotalBookings,
                COALESCE(e_stats.total_events, 0)::int AS TotalEvents,
                CASE
                    WHEN b_stats.last_booking_at IS NOT NULL AND e_stats.last_event_at IS NOT NULL
                        THEN GREATEST(b_stats.last_booking_at, e_stats.last_event_at)
                    ELSE COALESCE(b_stats.last_booking_at, e_stats.last_event_at)
                END AS LastActivityAt,
                c.created_at AS CreatedAt,
                c.updated_at AS UpdatedAt
            FROM customers c
            LEFT JOIN (
                SELECT
                    customer_id,
                    COUNT(*) AS total_bookings,
                    MAX(start_time_utc) AS last_booking_at
                FROM bookings
                WHERE complex_id = @ComplexId
                  AND deleted_at IS NULL
                  AND event_id IS NULL
                  AND status <> 'blocked'
                  AND customer_id IS NOT NULL
                GROUP BY customer_id
            ) b_stats ON b_stats.customer_id = c.id
            LEFT JOIN (
                SELECT
                    customer_id,
                    COUNT(*) AS total_events,
                    MAX(start_time_utc) AS last_event_at
                FROM events
                WHERE complex_id = @ComplexId
                  AND deleted_at IS NULL
                GROUP BY customer_id
            ) e_stats ON e_stats.customer_id = c.id
            WHERE c.complex_id = @ComplexId
              AND c.deleted_at IS NULL
              AND (@CustomerType IS NULL OR c.customer_type = @CustomerType)
              AND (@IsActive IS NULL OR c.is_active = @IsActive)
              AND (
                  @SearchPattern IS NULL
                  OR c.name ILIKE @SearchPattern
                  OR c.phone ILIKE @SearchPattern
                  OR COALESCE(c.email, '') ILIKE @SearchPattern
                  OR COALESCE(c.document_number, '') ILIKE @SearchPattern
              )
            ORDER BY c.is_active DESC, c.name ASC
            LIMIT @Limit OFFSET @Offset;";

        var parameters = new
        {
            ComplexId = complexId,
            SearchPattern = searchPattern,
            CustomerType = normalizedType,
            IsActive = isActive,
            Limit = normalizedPageSize,
            Offset = offset
        };

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            countSql,
            parameters,
            cancellationToken: ct));

        var items = (await connection.QueryAsync<CustomerSummaryDto>(new CommandDefinition(
            itemsSql,
            parameters,
            cancellationToken: ct))).AsList();

        return new PagedCustomersResponse(items, totalCount, normalizedPage, normalizedPageSize);
    }

    public async Task<CustomerDetailResponse?> GetDetailByIdAsync(Guid complexId, Guid customerId, CancellationToken ct)
    {
        const string sql = @"
            SELECT
                c.id AS Id,
                c.complex_id AS ComplexId,
                c.customer_type AS CustomerType,
                c.name AS Name,
                c.document_number AS DocumentNumber,
                c.phone AS Phone,
                c.email AS Email,
                c.notes AS Notes,
                c.is_active AS IsActive,
                COALESCE(b_stats.total_bookings, 0)::int AS TotalBookings,
                COALESCE(r_stats.total_rules, 0)::int AS TotalRecurringRules,
                COALESCE(e_stats.total_events, 0)::int AS TotalEvents,
                CASE
                    WHEN b_stats.last_booking_at IS NOT NULL AND e_stats.last_event_at IS NOT NULL
                        THEN GREATEST(b_stats.last_booking_at, e_stats.last_event_at)
                    ELSE COALESCE(b_stats.last_booking_at, e_stats.last_event_at)
                END AS LastActivityAt,
                c.created_at AS CreatedAt,
                c.updated_at AS UpdatedAt
            FROM customers c
            LEFT JOIN (
                SELECT
                    customer_id,
                    COUNT(*) AS total_bookings,
                    MAX(start_time_utc) AS last_booking_at
                FROM bookings
                WHERE complex_id = @ComplexId
                  AND customer_id = @CustomerId
                  AND deleted_at IS NULL
                  AND event_id IS NULL
                  AND status <> 'blocked'
                GROUP BY customer_id
            ) b_stats ON b_stats.customer_id = c.id
            LEFT JOIN (
                SELECT
                    customer_id,
                    COUNT(*) AS total_rules
                FROM recurring_booking_rules
                WHERE complex_id = @ComplexId
                  AND customer_id = @CustomerId
                  AND deleted_at IS NULL
                GROUP BY customer_id
            ) r_stats ON r_stats.customer_id = c.id
            LEFT JOIN (
                SELECT
                    customer_id,
                    COUNT(*) AS total_events,
                    MAX(start_time_utc) AS last_event_at
                FROM events
                WHERE complex_id = @ComplexId
                  AND customer_id = @CustomerId
                  AND deleted_at IS NULL
                GROUP BY customer_id
            ) e_stats ON e_stats.customer_id = c.id
            WHERE c.id = @CustomerId
              AND c.complex_id = @ComplexId
              AND c.deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<CustomerDetailResponse>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, CustomerId = customerId },
            cancellationToken: ct));
    }

    public async Task<CustomerEntity?> GetEntityByIdAsync(Guid complexId, Guid customerId, CancellationToken ct)
    {
        const string sql = @"
            SELECT
                id AS Id,
                complex_id AS ComplexId,
                customer_type AS CustomerType,
                name AS Name,
                document_number AS DocumentNumber,
                phone AS Phone,
                email AS Email,
                notes AS Notes,
                is_active AS IsActive,
                created_at AS CreatedAt,
                created_by AS CreatedBy,
                updated_at AS UpdatedAt,
                updated_by AS UpdatedBy,
                deleted_at AS DeletedAt,
                deleted_by AS DeletedBy
            FROM customers
            WHERE id = @CustomerId
              AND complex_id = @ComplexId
              AND deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<CustomerEntity>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, CustomerId = customerId },
            cancellationToken: ct));
    }

    public async Task<bool> ExistsDocumentInComplexAsync(
        Guid complexId,
        string normalizedDocument,
        Guid? excludeCustomerId,
        CancellationToken ct)
    {
        const string sql = @"
            SELECT EXISTS(
                SELECT 1
                FROM customers
                WHERE complex_id = @ComplexId
                  AND document_number = @DocumentNumber
                  AND deleted_at IS NULL
                  AND (@ExcludeId IS NULL OR id <> @ExcludeId)
            );";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, DocumentNumber = normalizedDocument, ExcludeId = excludeCustomerId },
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<CustomerHistoryItemDto>> GetHistoryAsync(
        Guid complexId,
        Guid customerId,
        string? activityType,
        CancellationToken ct)
    {
        var filter = string.IsNullOrWhiteSpace(activityType) ? null : activityType.Trim().ToLowerInvariant();
        var results = new List<CustomerHistoryItemDto>();

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);

        if (filter is null || filter == "booking")
        {
            const string bookingsSql = @"
                SELECT
                    b.id AS Id,
                    'booking' AS ActivityType,
                    CONCAT('Turno de ', s.name) AS Title,
                    b.status AS Status,
                    b.start_time_utc AS StartTimeUtc,
                    b.end_time_utc AS EndTimeUtc,
                    c.name AS CourtSummary,
                    b.total_price AS Amount,
                    b.deposit_amount AS PaidAmount,
                    b.notes AS Notes,
                    b.start_time_utc AS SortTimestampUtc,
                    NULL::int AS DayOfWeek,
                    NULL::text AS RecurringStartTime,
                    NULL::text AS RecurringEndTime
                FROM bookings b
                JOIN courts c ON c.id = b.court_id
                JOIN sports s ON s.id = b.sport_id
                WHERE b.complex_id = @ComplexId
                  AND b.customer_id = @CustomerId
                  AND b.deleted_at IS NULL
                  AND b.event_id IS NULL
                  AND b.status <> 'blocked'
                ORDER BY b.start_time_utc DESC;";

            var bookingItems = await connection.QueryAsync<CustomerHistoryItemDto>(new CommandDefinition(
                bookingsSql,
                new { ComplexId = complexId, CustomerId = customerId },
                cancellationToken: ct));
            results.AddRange(bookingItems);
        }

        if (filter is null || filter == "event")
        {
            const string eventsSql = @"
                SELECT
                    e.id AS Id,
                    'event' AS ActivityType,
                    e.title AS Title,
                    e.status AS Status,
                    e.start_time_utc AS StartTimeUtc,
                    e.end_time_utc AS EndTimeUtc,
                    COALESCE(
                        (
                            SELECT STRING_AGG(co.name, ', ' ORDER BY co.name)
                            FROM event_courts ec
                            JOIN courts co ON co.id = ec.court_id
                            WHERE ec.event_id = e.id
                        ),
                        'Sin canchas'
                    ) AS CourtSummary,
                    e.final_price AS Amount,
                    e.paid_amount AS PaidAmount,
                    e.notes AS Notes,
                    e.start_time_utc AS SortTimestampUtc,
                    NULL::int AS DayOfWeek,
                    NULL::text AS RecurringStartTime,
                    NULL::text AS RecurringEndTime
                FROM events e
                WHERE e.complex_id = @ComplexId
                  AND e.customer_id = @CustomerId
                  AND e.deleted_at IS NULL
                ORDER BY e.start_time_utc DESC;";

            var eventItems = await connection.QueryAsync<CustomerHistoryItemDto>(new CommandDefinition(
                eventsSql,
                new { ComplexId = complexId, CustomerId = customerId },
                cancellationToken: ct));
            results.AddRange(eventItems);
        }

        if (filter is null || filter == "recurring_rule")
        {
            const string recurringSql = @"
                SELECT
                    r.id AS Id,
                    'recurring_rule' AS ActivityType,
                    CASE
                        WHEN r.generation_mode = 'finite_materialized'
                            THEN CONCAT('Tanda semanal (', r.planned_occurrences, ' turnos) de ', s.name)
                        ELSE CONCAT('Turno Fijo de ', s.name)
                    END AS Title,
                    CASE WHEN r.is_active THEN 'active' ELSE 'inactive' END AS Status,
                    NULL::timestamptz AS StartTimeUtc,
                    NULL::timestamptz AS EndTimeUtc,
                    c.name AS CourtSummary,
                    r.price AS Amount,
                    0::decimal AS PaidAmount,
                    r.notes AS Notes,
                    r.created_at AS SortTimestampUtc,
                    r.day_of_week AS DayOfWeek,
                    TO_CHAR(r.start_time, 'HH24:MI') AS RecurringStartTime,
                    CASE
                        WHEN r.end_time = '00:00:00'::time AND r.start_time > '00:00:00'::time THEN '24:00'
                        ELSE TO_CHAR(r.end_time, 'HH24:MI')
                    END AS RecurringEndTime
                FROM recurring_booking_rules r
                JOIN courts c ON c.id = r.court_id
                JOIN sports s ON s.id = r.sport_id
                WHERE r.complex_id = @ComplexId
                  AND r.customer_id = @CustomerId
                  AND r.deleted_at IS NULL
                ORDER BY r.created_at DESC;";

            var recurringItems = await connection.QueryAsync<CustomerHistoryItemDto>(new CommandDefinition(
                recurringSql,
                new { ComplexId = complexId, CustomerId = customerId },
                cancellationToken: ct));
            results.AddRange(recurringItems);
        }

        return results
            .OrderByDescending(i => i.SortTimestampUtc)
            .ToList();
    }

    public async Task CreateAsync(CustomerEntity customer, CancellationToken ct)
    {
        const string sql = @"
            INSERT INTO customers (
                id, complex_id, customer_type, name, document_number, phone, email, notes, is_active,
                created_at, created_by, updated_at, updated_by
            ) VALUES (
                @Id, @ComplexId, @CustomerType, @Name, @DocumentNumber, @Phone, @Email, @Notes, @IsActive,
                @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy
            );";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(sql, customer, cancellationToken: ct));
    }

    public async Task<bool> UpdateAsync(CustomerEntity customer, CancellationToken ct)
    {
        const string sql = @"
            UPDATE customers
            SET customer_type = @CustomerType,
                name = @Name,
                document_number = @DocumentNumber,
                phone = @Phone,
                email = @Email,
                notes = @Notes,
                updated_at = @UpdatedAt,
                updated_by = @UpdatedBy
            WHERE id = @Id
              AND complex_id = @ComplexId
              AND deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var affected = await connection.ExecuteAsync(new CommandDefinition(sql, customer, cancellationToken: ct));
        return affected > 0;
    }

    public async Task<bool> UpdateStatusAsync(
        Guid complexId,
        Guid customerId,
        bool isActive,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        const string sql = @"
            UPDATE customers
            SET is_active = @IsActive,
                updated_at = @Now,
                updated_by = @UserId
            WHERE id = @CustomerId
              AND complex_id = @ComplexId
              AND deleted_at IS NULL;";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var affected = await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                ComplexId = complexId,
                CustomerId = customerId,
                IsActive = isActive,
                Now = now,
                UserId = userId
            },
            cancellationToken: ct));

        return affected > 0;
    }
}
