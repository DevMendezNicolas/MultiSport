using System.Data;
using Dapper;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Coupons.Models.Dtos;
using MultiSport.Api.Features.Coupons.Models.Entities;
using MultiSport.Api.Features.Coupons.Services;

namespace MultiSport.Api.Features.Coupons.Repositories;

public sealed class CouponRepository : ICouponRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public CouponRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public async Task<PagedCouponsResponse> GetPagedAsync(
        Guid complexId,
        string? query,
        string? statusFilter,
        int page,
        int pageSize,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);

        var normalizedQuery = string.IsNullOrWhiteSpace(query) ? null : $"%{query.Trim()}%";
        var normalizedFilter = string.IsNullOrWhiteSpace(statusFilter)
            ? "all"
            : statusFilter.Trim().ToLowerInvariant();

        const string baseWhere = @"
            WHERE c.complex_id = @ComplexId
              AND c.deleted_at IS NULL
              AND (
                    @Query IS NULL
                    OR c.code ILIKE @Query
                    OR c.name ILIKE @Query
                  )
              AND (
                    @StatusFilter = 'all'
                    OR (@StatusFilter = 'active'
                        AND c.cancelled_at IS NULL
                        AND c.exhausted_at IS NULL
                        AND (c.valid_until IS NULL OR @Now <= c.valid_until))
                    OR (@StatusFilter = 'inactive'
                        AND (
                            c.cancelled_at IS NOT NULL
                            OR c.exhausted_at IS NOT NULL
                            OR (c.valid_until IS NOT NULL AND @Now > c.valid_until)
                        ))
                  )";

        var countSql = $"SELECT COUNT(*) FROM coupons c {baseWhere};";

        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            countSql,
            new
            {
                ComplexId = complexId,
                Query = normalizedQuery,
                StatusFilter = normalizedFilter,
                Now = now
            },
            cancellationToken: ct));

        if (totalCount == 0)
        {
            return new PagedCouponsResponse(Array.Empty<CouponSummaryDto>(), 0, page, pageSize);
        }

        var offset = (page - 1) * pageSize;

        var listSql = $@"
            WITH ranked AS (
                SELECT
                    c.id,
                    c.code,
                    c.name,
                    c.description,
                    c.discount_type,
                    c.discount_value,
                    c.valid_from,
                    c.valid_until,
                    c.has_time_window,
                    c.is_sport_restricted,
                    c.is_customer_restricted,
                    c.max_uses_total,
                    c.max_uses_per_customer,
                    c.exhausted_at,
                    c.cancelled_at,
                    c.cancellation_reason,
                    c.created_at,
                    c.updated_at,
                    COALESCE(r_stats.active_redemptions_count, 0)::int AS active_redemptions_count,
                    COALESCE(r_stats.total_redemptions_count, 0)::int AS total_redemptions_count,
                    CASE
                        WHEN c.cancelled_at IS NOT NULL THEN 'cancelled'
                        WHEN c.exhausted_at IS NOT NULL THEN 'exhausted'
                        WHEN c.valid_until IS NOT NULL AND @Now > c.valid_until THEN 'expired'
                        WHEN @Now < c.valid_from THEN 'scheduled'
                        ELSE 'active'
                    END AS effective_status,
                    CASE
                        WHEN c.cancelled_at IS NOT NULL THEN 2
                        WHEN c.exhausted_at IS NOT NULL THEN 2
                        WHEN c.valid_until IS NOT NULL AND @Now > c.valid_until THEN 2
                        WHEN @Now < c.valid_from THEN 1
                        ELSE 0
                    END AS sort_group,
                    COALESCE(
                        c.cancelled_at,
                        LEAST(
                            COALESCE(c.valid_until, c.exhausted_at),
                            COALESCE(c.exhausted_at, c.valid_until)
                        ),
                        c.updated_at
                    ) AS closed_sort_at
                FROM coupons c
                LEFT JOIN (
                    SELECT
                        coupon_id,
                        COUNT(*) FILTER (WHERE status = 'applied') AS active_redemptions_count,
                        COUNT(*) AS total_redemptions_count
                    FROM coupon_redemptions
                    WHERE deleted_at IS NULL
                    GROUP BY coupon_id
                ) r_stats ON r_stats.coupon_id = c.id
                {baseWhere}
            )
            SELECT
                id,
                code,
                name,
                description,
                discount_type,
                discount_value,
                valid_from,
                valid_until,
                has_time_window,
                is_sport_restricted,
                is_customer_restricted,
                max_uses_total,
                max_uses_per_customer,
                active_redemptions_count,
                total_redemptions_count,
                effective_status,
                exhausted_at,
                cancelled_at,
                cancellation_reason,
                created_at
            FROM ranked
            ORDER BY
                sort_group ASC,
                CASE WHEN sort_group < 2 THEN valid_until END ASC NULLS LAST,
                CASE WHEN sort_group < 2 THEN valid_from END ASC,
                CASE WHEN sort_group = 2 THEN closed_sort_at END DESC,
                created_at DESC
            LIMIT @PageSize OFFSET @Offset;";

        var rows = (await connection.QueryAsync<CouponSummaryRow>(new CommandDefinition(
            listSql,
            new
            {
                ComplexId = complexId,
                Query = normalizedQuery,
                StatusFilter = normalizedFilter,
                Now = now,
                PageSize = pageSize,
                Offset = offset
            },
            cancellationToken: ct))).AsList();

        var couponIds = rows.Select(r => r.Id).ToArray();
        var (sportsByCoupon, customersByCoupon) = await LoadRestrictionsMapAsync(connection, couponIds, ct);

        var items = rows.Select(r => MapSummary(
            r,
            sportsByCoupon.GetValueOrDefault(r.Id) ?? Array.Empty<CouponSportItemDto>(),
            customersByCoupon.GetValueOrDefault(r.Id) ?? Array.Empty<CouponCustomerItemDto>())).ToList();

        return new PagedCouponsResponse(items, totalCount, page, pageSize);
    }

    public async Task<CouponDetailResponse?> GetDetailByIdAsync(
        Guid couponId,
        Guid complexId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);

        const string sql = @"
            SELECT
                c.id,
                c.code,
                c.name,
                c.description,
                c.discount_type,
                c.discount_value,
                c.valid_from,
                c.valid_until,
                c.has_time_window,
                c.is_sport_restricted,
                c.is_customer_restricted,
                c.max_uses_total,
                c.max_uses_per_customer,
                COALESCE(r_stats.active_redemptions_count, 0)::int AS active_redemptions_count,
                COALESCE(r_stats.total_redemptions_count, 0)::int AS total_redemptions_count,
                CASE
                    WHEN c.cancelled_at IS NOT NULL THEN 'cancelled'
                    WHEN c.exhausted_at IS NOT NULL THEN 'exhausted'
                    WHEN c.valid_until IS NOT NULL AND @Now > c.valid_until THEN 'expired'
                    WHEN @Now < c.valid_from THEN 'scheduled'
                    ELSE 'active'
                END AS effective_status,
                c.exhausted_at,
                c.cancelled_at,
                c.cancellation_reason,
                c.created_at
            FROM coupons c
            LEFT JOIN (
                SELECT
                    coupon_id,
                    COUNT(*) FILTER (WHERE status = 'applied') AS active_redemptions_count,
                    COUNT(*) AS total_redemptions_count
                FROM coupon_redemptions
                WHERE deleted_at IS NULL
                GROUP BY coupon_id
            ) r_stats ON r_stats.coupon_id = c.id
            WHERE c.id = @CouponId
              AND c.complex_id = @ComplexId
              AND c.deleted_at IS NULL
            LIMIT 1;";

        var row = await connection.QueryFirstOrDefaultAsync<CouponSummaryRow>(new CommandDefinition(
            sql,
            new { CouponId = couponId, ComplexId = complexId, Now = now },
            cancellationToken: ct));

        if (row is null)
        {
            return null;
        }

        var (sportsByCoupon, customersByCoupon) = await LoadRestrictionsMapAsync(connection, [couponId], ct);

        const string historySql = @"
            SELECT
                cr.id,
                cr.booking_id,
                cr.customer_id,
                COALESCE(cu.name, b.customer_name) AS customer_name,
                COALESCE(cu.phone, b.customer_phone) AS customer_phone,
                ct.name AS court_name,
                s.name AS sport_name,
                b.start_time_utc AS booking_start_time_utc,
                cr.base_price_before_coupon,
                cr.discount_applied,
                cr.final_price,
                cr.status,
                cr.redeemed_at,
                cr.released_at,
                cr.release_reason
            FROM coupon_redemptions cr
            JOIN bookings b ON b.id = cr.booking_id
            JOIN courts ct ON ct.id = b.court_id
            JOIN sports s ON s.id = b.sport_id
            LEFT JOIN customers cu ON cu.id = cr.customer_id
            WHERE cr.coupon_id = @CouponId
              AND cr.complex_id = @ComplexId
              AND cr.deleted_at IS NULL
            ORDER BY cr.redeemed_at DESC;";

        var historyRows = (await connection.QueryAsync<CouponRedemptionHistoryRow>(new CommandDefinition(
            historySql,
            new { CouponId = couponId, ComplexId = complexId },
            cancellationToken: ct))).AsList();

        var summary = MapSummary(
            row,
            sportsByCoupon.GetValueOrDefault(couponId) ?? Array.Empty<CouponSportItemDto>(),
            customersByCoupon.GetValueOrDefault(couponId) ?? Array.Empty<CouponCustomerItemDto>());

        var redemptions = historyRows.Select(h => new CouponRedemptionHistoryDto(
            h.Id,
            h.BookingId,
            h.CustomerId,
            h.CustomerName,
            h.CustomerPhone,
            h.CourtName,
            h.SportName,
            h.BookingStartTimeUtc,
            h.BasePriceBeforeCoupon,
            h.DiscountApplied,
            h.FinalPrice,
            h.Status,
            h.RedeemedAt,
            h.ReleasedAt,
            h.ReleaseReason)).ToList();

        return new CouponDetailResponse(summary, redemptions);
    }

    public async Task<Coupon?> GetEntityByIdAsync(Guid couponId, Guid complexId, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);

        const string sql = @"
            SELECT *
            FROM coupons
            WHERE id = @CouponId
              AND complex_id = @ComplexId
              AND deleted_at IS NULL
            LIMIT 1;";

        return await connection.QueryFirstOrDefaultAsync<Coupon>(new CommandDefinition(
            sql,
            new { CouponId = couponId, ComplexId = complexId },
            cancellationToken: ct));
    }

    public async Task<bool> CodeExistsAsync(
        Guid complexId,
        string normalizedCode,
        Guid? excludeCouponId,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);

        const string sql = @"
            SELECT EXISTS (
                SELECT 1
                FROM coupons
                WHERE complex_id = @ComplexId
                  AND UPPER(code) = UPPER(@Code)
                  AND deleted_at IS NULL
                  AND (@ExcludeCouponId IS NULL OR id <> @ExcludeCouponId)
            );";

        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, Code = normalizedCode, ExcludeCouponId = excludeCouponId },
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<Guid>> FilterValidComplexSportsAsync(
        Guid complexId,
        IReadOnlyList<Guid> sportIds,
        CancellationToken ct)
    {
        if (sportIds.Count == 0)
        {
            return Array.Empty<Guid>();
        }

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);

        const string sql = @"
            SELECT s.id
            FROM sports s
            LEFT JOIN complex_sports cs
                ON cs.sport_id = s.id
               AND cs.complex_id = @ComplexId
               AND cs.deleted_at IS NULL
            WHERE s.id = ANY(@SportIds)
              AND s.deleted_at IS NULL
              AND s.is_active = TRUE
              AND (s.complex_id IS NULL OR s.complex_id = @ComplexId)
              AND (
                    (s.complex_id IS NOT NULL AND COALESCE(cs.is_enabled, TRUE) = TRUE)
                    OR (s.complex_id IS NULL AND COALESCE(cs.is_enabled, FALSE) = TRUE)
                  );";

        var ids = await connection.QueryAsync<Guid>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, SportIds = sportIds.Distinct().ToArray() },
            cancellationToken: ct));

        return ids.AsList();
    }

    public async Task<IReadOnlyList<Guid>> FilterValidComplexCustomersAsync(
        Guid complexId,
        IReadOnlyList<Guid> customerIds,
        CancellationToken ct)
    {
        if (customerIds.Count == 0)
        {
            return Array.Empty<Guid>();
        }

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);

        const string sql = @"
            SELECT id
            FROM customers
            WHERE complex_id = @ComplexId
              AND id = ANY(@CustomerIds)
              AND deleted_at IS NULL;";

        var ids = await connection.QueryAsync<Guid>(new CommandDefinition(
            sql,
            new { ComplexId = complexId, CustomerIds = customerIds.Distinct().ToArray() },
            cancellationToken: ct));

        return ids.AsList();
    }

    public async Task<Guid> CreateAsync(
        Coupon coupon,
        IReadOnlyList<Guid> sportIds,
        IReadOnlyList<Guid> customerIds,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            const string insertCouponSql = @"
                INSERT INTO coupons (
                    id, complex_id, code, name, description,
                    discount_type, discount_value, valid_from, valid_until, has_time_window,
                    is_sport_restricted, is_customer_restricted,
                    max_uses_total, max_uses_per_customer,
                    exhausted_at, cancelled_at, cancelled_by, cancellation_reason,
                    created_at, created_by, updated_at, updated_by
                ) VALUES (
                    @Id, @ComplexId, @Code, @Name, @Description,
                    @DiscountType, @DiscountValue, @ValidFrom, @ValidUntil, @HasTimeWindow,
                    @IsSportRestricted, @IsCustomerRestricted,
                    @MaxUsesTotal, @MaxUsesPerCustomer,
                    @ExhaustedAt, @CancelledAt, @CancelledBy, @CancellationReason,
                    @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy
                );";

            await connection.ExecuteAsync(new CommandDefinition(
                insertCouponSql,
                coupon,
                transaction,
                cancellationToken: ct));

            if (coupon.IsSportRestricted && sportIds.Count > 0)
            {
                const string insertSportSql = @"
                    INSERT INTO coupon_sports (
                        id, coupon_id, sport_id, created_at, created_by, updated_at, updated_by
                    ) VALUES (
                        @Id, @CouponId, @SportId, @Now, @UserId, @Now, @UserId
                    );";

                foreach (var sportId in sportIds.Distinct())
                {
                    await connection.ExecuteAsync(new CommandDefinition(
                        insertSportSql,
                        new
                        {
                            Id = Guid.NewGuid(),
                            CouponId = coupon.Id,
                            SportId = sportId,
                            Now = coupon.CreatedAt,
                            UserId = coupon.CreatedBy
                        },
                        transaction,
                        cancellationToken: ct));
                }
            }

            if (coupon.IsCustomerRestricted && customerIds.Count > 0)
            {
                const string insertCustomerSql = @"
                    INSERT INTO coupon_customers (
                        id, coupon_id, customer_id, created_at, created_by, updated_at, updated_by
                    ) VALUES (
                        @Id, @CouponId, @CustomerId, @Now, @UserId, @Now, @UserId
                    );";

                foreach (var customerId in customerIds.Distinct())
                {
                    await connection.ExecuteAsync(new CommandDefinition(
                        insertCustomerSql,
                        new
                        {
                            Id = Guid.NewGuid(),
                            CouponId = coupon.Id,
                            CustomerId = customerId,
                            Now = coupon.CreatedAt,
                            UserId = coupon.CreatedBy
                        },
                        transaction,
                        cancellationToken: ct));
                }
            }

            await transaction.CommitAsync(ct);
            return coupon.Id;
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<CouponUpdateResult> UpdateAsync(
        Guid couponId,
        Guid complexId,
        UpdateCouponRequest request,
        string normalizedCode,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            const string lockSql = @"
                SELECT *
                FROM coupons
                WHERE id = @CouponId
                  AND complex_id = @ComplexId
                  AND deleted_at IS NULL
                FOR UPDATE;";

            var existing = await connection.QueryFirstOrDefaultAsync<Coupon>(new CommandDefinition(
                lockSql,
                new { CouponId = couponId, ComplexId = complexId },
                transaction,
                cancellationToken: ct));

            if (existing is null)
            {
                await transaction.RollbackAsync(ct);
                return new CouponUpdateResult(CouponUpdateStatus.NotFound);
            }

            if (existing.CancelledAt.HasValue)
            {
                await transaction.RollbackAsync(ct);
                return new CouponUpdateResult(
                    CouponUpdateStatus.CancelledCannotEdit,
                    "No se puede editar un cupón que ya fue dado de baja.");
            }

            const string duplicateSql = @"
                SELECT EXISTS (
                    SELECT 1
                    FROM coupons
                    WHERE complex_id = @ComplexId
                      AND UPPER(code) = UPPER(@Code)
                      AND id <> @CouponId
                      AND deleted_at IS NULL
                );";

            var duplicate = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
                duplicateSql,
                new { ComplexId = complexId, Code = normalizedCode, CouponId = couponId },
                transaction,
                cancellationToken: ct));

            if (duplicate)
            {
                await transaction.RollbackAsync(ct);
                return new CouponUpdateResult(
                    CouponUpdateStatus.DuplicateCode,
                    $"Ya existe otro cupón con el código '{normalizedCode}' en este complejo.");
            }

            const string statsSql = @"
                SELECT
                    COUNT(*) FILTER (WHERE status = 'applied')::int AS active_redemptions_count,
                    COUNT(*)::int AS total_redemptions_count,
                    COALESCE((
                        SELECT MAX(cnt)::int
                        FROM (
                            SELECT COUNT(*) AS cnt
                            FROM coupon_redemptions
                            WHERE coupon_id = @CouponId
                              AND status = 'applied'
                              AND deleted_at IS NULL
                            GROUP BY customer_id
                        ) per_c
                    ), 0)::int AS max_used_by_single_customer
                FROM coupon_redemptions
                WHERE coupon_id = @CouponId
                  AND deleted_at IS NULL;";

            var stats = await connection.QuerySingleAsync<RedemptionUsageStatsRow>(new CommandDefinition(
                statsSql,
                new { CouponId = couponId },
                transaction,
                cancellationToken: ct));

            var normalizedDiscountType = request.DiscountType.Trim().ToLowerInvariant();

            // Q11-A: una vez que el cupón tuvo al menos 1 canje registrado, bloquear código, tipo y valor
            if (stats.TotalRedemptionsCount > 0)
            {
                var codeChanged = !string.Equals(existing.Code, normalizedCode, StringComparison.OrdinalIgnoreCase);
                var typeChanged = !string.Equals(existing.DiscountType, normalizedDiscountType, StringComparison.OrdinalIgnoreCase);
                var valueChanged = existing.DiscountValue != request.DiscountValue;

                if (codeChanged || typeChanged || valueChanged)
                {
                    await transaction.RollbackAsync(ct);
                    return new CouponUpdateResult(
                        CouponUpdateStatus.LockedFieldsModified,
                        "Este cupón ya registra canjes: no se puede modificar su código, tipo ni valor de descuento para preservar el historial contable.");
                }
            }

            if (request.MaxUsesTotal.HasValue && request.MaxUsesTotal.Value < stats.ActiveRedemptionsCount)
            {
                await transaction.RollbackAsync(ct);
                return new CouponUpdateResult(
                    CouponUpdateStatus.LimitBelowConsumed,
                    $"El límite global ({request.MaxUsesTotal.Value}) no puede ser menor a los usos activos ya consumidos ({stats.ActiveRedemptionsCount}).");
            }

            if (request.MaxUsesPerCustomer.HasValue && request.MaxUsesPerCustomer.Value < stats.MaxUsedBySingleCustomer)
            {
                await transaction.RollbackAsync(ct);
                return new CouponUpdateResult(
                    CouponUpdateStatus.LimitBelowConsumed,
                    $"El límite por cliente ({request.MaxUsesPerCustomer.Value}) no puede ser menor al máximo ya utilizado por un cliente ({stats.MaxUsedBySingleCustomer}).");
            }

            const string updateCouponSql = @"
                UPDATE coupons
                SET code = @Code,
                    name = @Name,
                    description = @Description,
                    discount_type = @DiscountType,
                    discount_value = @DiscountValue,
                    valid_from = @ValidFrom,
                    valid_until = @ValidUntil,
                    has_time_window = @HasTimeWindow,
                    is_sport_restricted = @IsSportRestricted,
                    is_customer_restricted = @IsCustomerRestricted,
                    max_uses_total = @MaxUsesTotal,
                    max_uses_per_customer = @MaxUsesPerCustomer,
                    updated_at = @Now,
                    updated_by = @UserId
                WHERE id = @CouponId;";

            await connection.ExecuteAsync(new CommandDefinition(
                updateCouponSql,
                new
                {
                    CouponId = couponId,
                    Code = normalizedCode,
                    Name = request.Name.Trim(),
                    Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                    DiscountType = normalizedDiscountType,
                    request.DiscountValue,
                    request.ValidFrom,
                    request.ValidUntil,
                    request.HasTimeWindow,
                    request.IsSportRestricted,
                    request.IsCustomerRestricted,
                    request.MaxUsesTotal,
                    request.MaxUsesPerCustomer,
                    Now = now,
                    UserId = userId
                },
                transaction,
                cancellationToken: ct));

            // Sincronizar deportes
            const string softDeleteSportsSql = @"
                UPDATE coupon_sports
                SET deleted_at = @Now, deleted_by = @UserId, updated_at = @Now, updated_by = @UserId
                WHERE coupon_id = @CouponId
                  AND deleted_at IS NULL;";

            await connection.ExecuteAsync(new CommandDefinition(
                softDeleteSportsSql,
                new { CouponId = couponId, Now = now, UserId = userId },
                transaction,
                cancellationToken: ct));

            if (request.IsSportRestricted && request.SportIds is { Count: > 0 })
            {
                const string insertSportSql = @"
                    INSERT INTO coupon_sports (
                        id, coupon_id, sport_id, created_at, created_by, updated_at, updated_by
                    ) VALUES (
                        @Id, @CouponId, @SportId, @Now, @UserId, @Now, @UserId
                    );";

                foreach (var sportId in request.SportIds.Distinct())
                {
                    await connection.ExecuteAsync(new CommandDefinition(
                        insertSportSql,
                        new
                        {
                            Id = Guid.NewGuid(),
                            CouponId = couponId,
                            SportId = sportId,
                            Now = now,
                            UserId = userId
                        },
                        transaction,
                        cancellationToken: ct));
                }
            }

            // Sincronizar clientes
            const string softDeleteCustomersSql = @"
                UPDATE coupon_customers
                SET deleted_at = @Now, deleted_by = @UserId, updated_at = @Now, updated_by = @UserId
                WHERE coupon_id = @CouponId
                  AND deleted_at IS NULL;";

            await connection.ExecuteAsync(new CommandDefinition(
                softDeleteCustomersSql,
                new { CouponId = couponId, Now = now, UserId = userId },
                transaction,
                cancellationToken: ct));

            if (request.IsCustomerRestricted && request.CustomerIds is { Count: > 0 })
            {
                const string insertCustomerSql = @"
                    INSERT INTO coupon_customers (
                        id, coupon_id, customer_id, created_at, created_by, updated_at, updated_by
                    ) VALUES (
                        @Id, @CouponId, @CustomerId, @Now, @UserId, @Now, @UserId
                    );";

                foreach (var customerId in request.CustomerIds.Distinct())
                {
                    await connection.ExecuteAsync(new CommandDefinition(
                        insertCustomerSql,
                        new
                        {
                            Id = Guid.NewGuid(),
                            CouponId = couponId,
                            CustomerId = customerId,
                            Now = now,
                            UserId = userId
                        },
                        transaction,
                        cancellationToken: ct));
                }
            }

            // Recalcular estado de agotamiento tras la edición
            await RefreshExhaustionStateInTransactionAsync(connection, transaction, couponId, now, userId, ct);

            await transaction.CommitAsync(ct);
            return new CouponUpdateResult(CouponUpdateStatus.Success);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<CouponCancelResult> CancelAsync(
        Guid couponId,
        Guid complexId,
        string? reason,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);

        const string checkSql = @"
            SELECT cancelled_at
            FROM coupons
            WHERE id = @CouponId
              AND complex_id = @ComplexId
              AND deleted_at IS NULL
            LIMIT 1;";

        var existingRows = (await connection.QueryAsync<DateTimeOffset?>(new CommandDefinition(
            checkSql,
            new { CouponId = couponId, ComplexId = complexId },
            cancellationToken: ct))).AsList();

        if (existingRows.Count == 0)
        {
            return new CouponCancelResult(CouponCancelStatus.NotFound);
        }

        if (existingRows[0].HasValue)
        {
            return new CouponCancelResult(CouponCancelStatus.AlreadyCancelled);
        }

        const string cancelSql = @"
            UPDATE coupons
            SET cancelled_at = @Now,
                cancelled_by = @UserId,
                cancellation_reason = @Reason,
                updated_at = @Now,
                updated_by = @UserId
            WHERE id = @CouponId
              AND complex_id = @ComplexId
              AND cancelled_at IS NULL
              AND deleted_at IS NULL;";

        var affected = await connection.ExecuteAsync(new CommandDefinition(
            cancelSql,
            new
            {
                CouponId = couponId,
                ComplexId = complexId,
                Now = now,
                UserId = userId,
                Reason = string.IsNullOrWhiteSpace(reason) ? "Baja manual desde administración" : reason.Trim()
            },
            cancellationToken: ct));

        return affected > 0
            ? new CouponCancelResult(CouponCancelStatus.Success)
            : new CouponCancelResult(CouponCancelStatus.AlreadyCancelled);
    }

    public async Task<IReadOnlyList<EligibleCouponDto>> GetEligibleCouponsAsync(
        Guid complexId,
        Guid sportId,
        Guid? customerId,
        string? customerPhone,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);

        var resolvedCustomerId = await ResolveCustomerIdAsync(connection, null, complexId, customerId, customerPhone, ct);

        const string sql = @"
            SELECT
                c.id,
                c.code,
                c.name,
                c.discount_type,
                c.discount_value,
                c.valid_from,
                c.valid_until,
                c.is_customer_restricted,
                c.max_uses_total,
                c.max_uses_per_customer,
                COALESCE(rt.active_total, 0)::int AS active_total,
                COALESCE(rc.active_customer, 0)::int AS active_customer
            FROM coupons c
            LEFT JOIN (
                SELECT coupon_id, COUNT(*) AS active_total
                FROM coupon_redemptions
                WHERE status = 'applied' AND deleted_at IS NULL
                GROUP BY coupon_id
            ) rt ON rt.coupon_id = c.id
            LEFT JOIN (
                SELECT coupon_id, COUNT(*) AS active_customer
                FROM coupon_redemptions
                WHERE status = 'applied'
                  AND deleted_at IS NULL
                  AND @ResolvedCustomerId IS NOT NULL
                  AND customer_id = @ResolvedCustomerId
                GROUP BY coupon_id
            ) rc ON rc.coupon_id = c.id
            WHERE c.complex_id = @ComplexId
              AND c.deleted_at IS NULL
              AND c.cancelled_at IS NULL
              AND c.exhausted_at IS NULL
              AND @Now >= c.valid_from
              AND (c.valid_until IS NULL OR @Now <= c.valid_until)
              AND (
                    c.is_sport_restricted = FALSE
                    OR EXISTS (
                        SELECT 1
                        FROM coupon_sports cs
                        WHERE cs.coupon_id = c.id
                          AND cs.sport_id = @SportId
                          AND cs.deleted_at IS NULL
                    )
                  )
              AND (
                    c.is_customer_restricted = FALSE
                    OR (
                        @ResolvedCustomerId IS NOT NULL
                        AND EXISTS (
                            SELECT 1
                            FROM coupon_customers cc
                            WHERE cc.coupon_id = c.id
                              AND cc.customer_id = @ResolvedCustomerId
                              AND cc.deleted_at IS NULL
                        )
                    )
                  )
              AND (
                    c.max_uses_total IS NULL
                    OR COALESCE(rt.active_total, 0) < c.max_uses_total
                  )
              AND (
                    c.max_uses_per_customer IS NULL
                    OR @ResolvedCustomerId IS NULL
                    OR COALESCE(rc.active_customer, 0) < c.max_uses_per_customer
                  )
            ORDER BY c.is_customer_restricted DESC, c.valid_until ASC NULLS LAST, c.name ASC;";

        var rows = await connection.QueryAsync<EligibleCouponRow>(new CommandDefinition(
            sql,
            new
            {
                ComplexId = complexId,
                SportId = sportId,
                ResolvedCustomerId = resolvedCustomerId,
                Now = now
            },
            cancellationToken: ct));

        return rows.Select(r => new EligibleCouponDto(
            r.Id,
            r.Code,
            r.Name,
            r.DiscountType,
            r.DiscountValue,
            r.ValidFrom,
            r.ValidUntil,
            r.IsCustomerRestricted,
            r.MaxUsesTotal.HasValue ? Math.Max(0, r.MaxUsesTotal.Value - r.ActiveTotal) : null,
            r.MaxUsesPerCustomer.HasValue ? Math.Max(0, r.MaxUsesPerCustomer.Value - r.ActiveCustomer) : null
        )).ToList();
    }

    public async Task<CouponRedemptionResult> ValidateForPreviewAsync(
        Guid complexId,
        string code,
        Guid sportId,
        decimal basePriceAfterQuickDiscount,
        Guid? customerId,
        string? customerPhone,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);

        var resolvedCustomerId = await ResolveCustomerIdAsync(connection, null, complexId, customerId, customerPhone, ct);

        return await EvaluateCouponAsync(
            connection,
            transaction: null,
            complexId,
            code,
            sportId,
            resolvedCustomerId,
            basePriceAfterQuickDiscount,
            now,
            lockForUpdate: false,
            ct);
    }

    public async Task<CouponRedemptionResult> RedeemInTransactionAsync(
        IDbConnection connection,
        IDbTransaction transaction,
        Guid complexId,
        string code,
        Guid bookingId,
        Guid customerId,
        Guid sportId,
        decimal basePriceBeforeCoupon,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var evaluation = await EvaluateCouponAsync(
            connection,
            transaction,
            complexId,
            code,
            sportId,
            customerId,
            basePriceBeforeCoupon,
            now,
            lockForUpdate: true,
            ct);

        if (!evaluation.Success || !evaluation.CouponId.HasValue)
        {
            return evaluation;
        }

        const string insertRedemptionSql = @"
            INSERT INTO coupon_redemptions (
                id, complex_id, coupon_id, booking_id, customer_id,
                base_price_before_coupon, discount_applied, final_price,
                status, redeemed_at, redeemed_by,
                created_at, created_by, updated_at, updated_by
            ) VALUES (
                @Id, @ComplexId, @CouponId, @BookingId, @CustomerId,
                @BasePriceBeforeCoupon, @DiscountApplied, @FinalPrice,
                'applied', @Now, @UserId,
                @Now, @UserId, @Now, @UserId
            );";

        await connection.ExecuteAsync(new CommandDefinition(
            insertRedemptionSql,
            new
            {
                Id = Guid.NewGuid(),
                ComplexId = complexId,
                CouponId = evaluation.CouponId.Value,
                BookingId = bookingId,
                CustomerId = customerId,
                BasePriceBeforeCoupon = basePriceBeforeCoupon,
                DiscountApplied = evaluation.DiscountApplied,
                FinalPrice = evaluation.FinalPrice,
                Now = now,
                UserId = userId
            },
            transaction,
            cancellationToken: ct));

        await RefreshExhaustionStateInTransactionAsync(
            connection,
            transaction,
            evaluation.CouponId.Value,
            now,
            userId,
            ct);

        return evaluation;
    }

    public async Task ReleaseByBookingsInTransactionAsync(
        IDbConnection connection,
        IDbTransaction transaction,
        Guid complexId,
        IReadOnlyList<Guid> bookingIds,
        Guid userId,
        DateTimeOffset now,
        string reason,
        CancellationToken ct)
    {
        if (bookingIds.Count == 0)
        {
            return;
        }

        const string releaseSql = @"
            UPDATE coupon_redemptions
            SET status = 'released',
                released_at = @Now,
                released_by = @UserId,
                release_reason = @Reason,
                updated_at = @Now,
                updated_by = @UserId
            WHERE complex_id = @ComplexId
              AND booking_id = ANY(@BookingIds)
              AND status = 'applied'
              AND deleted_at IS NULL
            RETURNING coupon_id;";

        var affectedCouponIds = (await connection.QueryAsync<Guid>(new CommandDefinition(
            releaseSql,
            new
            {
                ComplexId = complexId,
                BookingIds = bookingIds.Distinct().ToArray(),
                Now = now,
                UserId = userId,
                Reason = string.IsNullOrWhiteSpace(reason) ? "Cancelación de turno" : reason.Trim()
            },
            transaction,
            cancellationToken: ct))).Distinct().ToList();

        foreach (var couponId in affectedCouponIds)
        {
            const string lockCouponSql = @"
                SELECT id FROM coupons WHERE id = @CouponId AND deleted_at IS NULL FOR UPDATE;";

            await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
                lockCouponSql,
                new { CouponId = couponId },
                transaction,
                cancellationToken: ct));

            await RefreshExhaustionStateInTransactionAsync(connection, transaction, couponId, now, userId, ct);
        }
    }

    private static async Task<Guid?> ResolveCustomerIdAsync(
        IDbConnection connection,
        IDbTransaction? transaction,
        Guid complexId,
        Guid? customerId,
        string? customerPhone,
        CancellationToken ct)
    {
        if (customerId.HasValue)
        {
            const string verifySql = @"
                SELECT id
                FROM customers
                WHERE id = @CustomerId
                  AND complex_id = @ComplexId
                  AND deleted_at IS NULL
                LIMIT 1;";

            var validId = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
                verifySql,
                new { CustomerId = customerId.Value, ComplexId = complexId },
                transaction,
                cancellationToken: ct));

            if (validId.HasValue)
            {
                return validId.Value;
            }
        }

        if (!string.IsNullOrWhiteSpace(customerPhone))
        {
            const string phoneSql = @"
                SELECT id
                FROM customers
                WHERE complex_id = @ComplexId
                  AND phone = @Phone
                  AND deleted_at IS NULL
                LIMIT 1;";

            return await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
                phoneSql,
                new { ComplexId = complexId, Phone = customerPhone.Trim() },
                transaction,
                cancellationToken: ct));
        }

        return null;
    }

    private static async Task<CouponRedemptionResult> EvaluateCouponAsync(
        IDbConnection connection,
        IDbTransaction? transaction,
        Guid complexId,
        string code,
        Guid sportId,
        Guid? resolvedCustomerId,
        decimal basePriceBeforeCoupon,
        DateTimeOffset now,
        bool lockForUpdate,
        CancellationToken ct)
    {
        var normalizedCode = code.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalizedCode))
        {
            return new CouponRedemptionResult(false, "invalid_code", "Ingresá un código de cupón válido.");
        }

        var selectSql = lockForUpdate
            ? @"
                SELECT *
                FROM coupons
                WHERE complex_id = @ComplexId
                  AND UPPER(code) = @Code
                  AND deleted_at IS NULL
                FOR UPDATE;"
            : @"
                SELECT *
                FROM coupons
                WHERE complex_id = @ComplexId
                  AND UPPER(code) = @Code
                  AND deleted_at IS NULL
                LIMIT 1;";

        var coupon = await connection.QueryFirstOrDefaultAsync<Coupon>(new CommandDefinition(
            selectSql,
            new { ComplexId = complexId, Code = normalizedCode },
            transaction,
            cancellationToken: ct));

        if (coupon is null)
        {
            return new CouponRedemptionResult(false, "not_found", $"No se encontró ningún cupón con el código '{normalizedCode}'.");
        }

        if (coupon.CancelledAt.HasValue)
        {
            return new CouponRedemptionResult(false, "cancelled", $"El cupón '{coupon.Code}' fue dado de baja y ya no puede utilizarse.");
        }

        if (now < coupon.ValidFrom)
        {
            var localStart = ComplexTimeHelper.ToComplexLocal(coupon.ValidFrom);
            return new CouponRedemptionResult(
                false,
                "not_started",
                $"El cupón '{coupon.Code}' aún no está vigente (inicia el {localStart:dd/MM/yyyy HH:mm}).");
        }

        if (coupon.ValidUntil.HasValue && now > coupon.ValidUntil.Value)
        {
            return new CouponRedemptionResult(false, "expired", $"El cupón '{coupon.Code}' se encuentra caducado.");
        }

        if (coupon.IsSportRestricted)
        {
            const string sportCheckSql = @"
                SELECT EXISTS (
                    SELECT 1
                    FROM coupon_sports
                    WHERE coupon_id = @CouponId
                      AND sport_id = @SportId
                      AND deleted_at IS NULL
                );";

            var sportAllowed = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
                sportCheckSql,
                new { CouponId = coupon.Id, SportId = sportId },
                transaction,
                cancellationToken: ct));

            if (!sportAllowed)
            {
                return new CouponRedemptionResult(
                    false,
                    "sport_not_allowed",
                    $"El cupón '{coupon.Code}' no aplica para el deporte seleccionado en este turno.");
            }
        }

        if (coupon.IsCustomerRestricted)
        {
            if (!resolvedCustomerId.HasValue)
            {
                return new CouponRedemptionResult(
                    false,
                    "customer_not_allowed",
                    $"El cupón '{coupon.Code}' es exclusivo para clientes específicos. Seleccioná o registrá un cliente autorizado.");
            }

            const string customerCheckSql = @"
                SELECT EXISTS (
                    SELECT 1
                    FROM coupon_customers
                    WHERE coupon_id = @CouponId
                      AND customer_id = @CustomerId
                      AND deleted_at IS NULL
                );";

            var customerAllowed = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
                customerCheckSql,
                new { CouponId = coupon.Id, CustomerId = resolvedCustomerId.Value },
                transaction,
                cancellationToken: ct));

            if (!customerAllowed)
            {
                return new CouponRedemptionResult(
                    false,
                    "customer_not_allowed",
                    $"El cupón '{coupon.Code}' es exclusivo y no está habilitado para este cliente.");
            }
        }

        const string totalUsedSql = @"
            SELECT COUNT(*)::int
            FROM coupon_redemptions
            WHERE coupon_id = @CouponId
              AND status = 'applied'
              AND deleted_at IS NULL;";

        var activeTotal = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            totalUsedSql,
            new { CouponId = coupon.Id },
            transaction,
            cancellationToken: ct));

        if (coupon.MaxUsesTotal.HasValue && activeTotal >= coupon.MaxUsesTotal.Value)
        {
            return new CouponRedemptionResult(
                false,
                "exhausted_total",
                $"El cupón '{coupon.Code}' alcanzó el máximo global de usos permitidos ({coupon.MaxUsesTotal.Value}).");
        }

        var activeCustomer = 0;
        if (resolvedCustomerId.HasValue)
        {
            const string customerUsedSql = @"
                SELECT COUNT(*)::int
                FROM coupon_redemptions
                WHERE coupon_id = @CouponId
                  AND customer_id = @CustomerId
                  AND status = 'applied'
                  AND deleted_at IS NULL;";

            activeCustomer = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                customerUsedSql,
                new { CouponId = coupon.Id, CustomerId = resolvedCustomerId.Value },
                transaction,
                cancellationToken: ct));
        }

        if (coupon.MaxUsesPerCustomer.HasValue && resolvedCustomerId.HasValue && activeCustomer >= coupon.MaxUsesPerCustomer.Value)
        {
            return new CouponRedemptionResult(
                false,
                "exhausted_customer",
                $"Este cliente ya alcanzó su límite de usos para el cupón '{coupon.Code}' ({coupon.MaxUsesPerCustomer.Value} uso/s).");
        }

        var calc = CouponPricingCalculator.Calculate(basePriceBeforeCoupon, coupon.DiscountType, coupon.DiscountValue);
        if (!calc.IsValidNonNegative)
        {
            return new CouponRedemptionResult(
                false,
                "negative_total",
                $"El descuento del cupón (${calc.DiscountAmount:N0}) supera el importe del turno (${basePriceBeforeCoupon:N0}) y no puede generar un monto final negativo.");
        }

        int? remainingTotal = coupon.MaxUsesTotal.HasValue
            ? Math.Max(0, coupon.MaxUsesTotal.Value - activeTotal)
            : null;
        int? remainingCustomer = coupon.MaxUsesPerCustomer.HasValue
            ? Math.Max(0, coupon.MaxUsesPerCustomer.Value - activeCustomer)
            : null;

        return new CouponRedemptionResult(
            Success: true,
            ErrorCode: null,
            ErrorMessage: null,
            CouponId: coupon.Id,
            CouponCode: coupon.Code,
            CouponName: coupon.Name,
            DiscountType: coupon.DiscountType,
            DiscountValue: coupon.DiscountValue,
            DiscountApplied: calc.DiscountAmount,
            FinalPrice: calc.FinalPrice,
            RemainingTotalUses: remainingTotal,
            RemainingCustomerUses: remainingCustomer);
    }

    private static async Task RefreshExhaustionStateInTransactionAsync(
        IDbConnection connection,
        IDbTransaction transaction,
        Guid couponId,
        DateTimeOffset now,
        Guid userId,
        CancellationToken ct)
    {
        const string checkExhaustedSql = @"
            SELECT
                c.max_uses_total,
                c.max_uses_per_customer,
                c.is_customer_restricted,
                (
                    SELECT COUNT(*)::int
                    FROM coupon_redemptions cr
                    WHERE cr.coupon_id = c.id
                      AND cr.status = 'applied'
                      AND cr.deleted_at IS NULL
                ) AS active_total,
                CASE
                    WHEN c.is_customer_restricted = TRUE AND c.max_uses_per_customer IS NOT NULL THEN
                        EXISTS (
                            SELECT 1
                            FROM coupon_customers cc
                            WHERE cc.coupon_id = c.id
                              AND cc.deleted_at IS NULL
                        )
                        AND NOT EXISTS (
                            SELECT 1
                            FROM coupon_customers cc
                            LEFT JOIN (
                                SELECT customer_id, COUNT(*) AS used_cnt
                                FROM coupon_redemptions
                                WHERE coupon_id = c.id
                                  AND status = 'applied'
                                  AND deleted_at IS NULL
                                GROUP BY customer_id
                            ) r ON r.customer_id = cc.customer_id
                            WHERE cc.coupon_id = c.id
                              AND cc.deleted_at IS NULL
                              AND COALESCE(r.used_cnt, 0) < c.max_uses_per_customer
                        )
                    ELSE FALSE
                END AS all_assigned_customers_exhausted
            FROM coupons c
            WHERE c.id = @CouponId
              AND c.deleted_at IS NULL;";

        var state = await connection.QueryFirstOrDefaultAsync<ExhaustionCheckRow>(new CommandDefinition(
            checkExhaustedSql,
            new { CouponId = couponId },
            transaction,
            cancellationToken: ct));

        if (state is null)
        {
            return;
        }

        var isExhaustedByTotal = state.MaxUsesTotal.HasValue && state.ActiveTotal >= state.MaxUsesTotal.Value;
        var isExhausted = isExhaustedByTotal || state.AllAssignedCustomersExhausted;

        const string updateExhaustedSql = @"
            UPDATE coupons
            SET exhausted_at = CASE
                    WHEN @IsExhausted THEN COALESCE(exhausted_at, @Now)
                    ELSE NULL
                END,
                updated_at = @Now,
                updated_by = @UserId
            WHERE id = @CouponId;";

        await connection.ExecuteAsync(new CommandDefinition(
            updateExhaustedSql,
            new { CouponId = couponId, IsExhausted = isExhausted, Now = now, UserId = userId },
            transaction,
            cancellationToken: ct));
    }

    private static async Task<(
        Dictionary<Guid, IReadOnlyList<CouponSportItemDto>> Sports,
        Dictionary<Guid, IReadOnlyList<CouponCustomerItemDto>> Customers)> LoadRestrictionsMapAsync(
        IDbConnection connection,
        Guid[] couponIds,
        CancellationToken ct)
    {
        if (couponIds.Length == 0)
        {
            return (
                new Dictionary<Guid, IReadOnlyList<CouponSportItemDto>>(),
                new Dictionary<Guid, IReadOnlyList<CouponCustomerItemDto>>());
        }

        const string sportsSql = @"
            SELECT
                cs.coupon_id,
                cs.sport_id,
                s.name AS sport_name
            FROM coupon_sports cs
            JOIN sports s ON s.id = cs.sport_id
            WHERE cs.coupon_id = ANY(@CouponIds)
              AND cs.deleted_at IS NULL
            ORDER BY s.name ASC;";

        var sportRows = await connection.QueryAsync<CouponSportJoinRow>(new CommandDefinition(
            sportsSql,
            new { CouponIds = couponIds },
            cancellationToken: ct));

        var sportsMap = sportRows
            .GroupBy(r => r.CouponId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<CouponSportItemDto>)g.Select(x => new CouponSportItemDto(x.SportId, x.SportName)).ToList());

        const string customersSql = @"
            SELECT
                cc.coupon_id,
                cc.customer_id,
                cu.name,
                cu.phone,
                COALESCE(cr.used_count, 0)::int AS used_count
            FROM coupon_customers cc
            JOIN customers cu ON cu.id = cc.customer_id
            LEFT JOIN (
                SELECT coupon_id, customer_id, COUNT(*) AS used_count
                FROM coupon_redemptions
                WHERE status = 'applied' AND deleted_at IS NULL
                GROUP BY coupon_id, customer_id
            ) cr ON cr.coupon_id = cc.coupon_id AND cr.customer_id = cc.customer_id
            WHERE cc.coupon_id = ANY(@CouponIds)
              AND cc.deleted_at IS NULL
            ORDER BY cu.name ASC;";

        var customerRows = await connection.QueryAsync<CouponCustomerJoinRow>(new CommandDefinition(
            customersSql,
            new { CouponIds = couponIds },
            cancellationToken: ct));

        var customersMap = customerRows
            .GroupBy(r => r.CouponId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<CouponCustomerItemDto>)g.Select(x => new CouponCustomerItemDto(x.CustomerId, x.Name, x.Phone, x.UsedCount)).ToList());

        return (sportsMap, customersMap);
    }

    private static CouponSummaryDto MapSummary(
        CouponSummaryRow r,
        IReadOnlyList<CouponSportItemDto> sports,
        IReadOnlyList<CouponCustomerItemDto> customers) =>
        new(
            r.Id,
            r.Code,
            r.Name,
            r.Description,
            r.DiscountType,
            r.DiscountValue,
            r.ValidFrom,
            r.ValidUntil,
            r.HasTimeWindow,
            r.IsSportRestricted,
            r.IsCustomerRestricted,
            r.MaxUsesTotal,
            r.MaxUsesPerCustomer,
            r.ActiveRedemptionsCount,
            r.TotalRedemptionsCount,
            r.EffectiveStatus,
            r.ExhaustedAt,
            r.CancelledAt,
            r.CancellationReason,
            r.CreatedAt,
            sports,
            customers);

    private sealed class CouponSummaryRow
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string DiscountType { get; set; } = string.Empty;
        public decimal DiscountValue { get; set; }
        public DateTimeOffset ValidFrom { get; set; }
        public DateTimeOffset? ValidUntil { get; set; }
        public bool HasTimeWindow { get; set; }
        public bool IsSportRestricted { get; set; }
        public bool IsCustomerRestricted { get; set; }
        public int? MaxUsesTotal { get; set; }
        public int? MaxUsesPerCustomer { get; set; }
        public int ActiveRedemptionsCount { get; set; }
        public int TotalRedemptionsCount { get; set; }
        public string EffectiveStatus { get; set; } = string.Empty;
        public DateTimeOffset? ExhaustedAt { get; set; }
        public DateTimeOffset? CancelledAt { get; set; }
        public string? CancellationReason { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
    }

    private sealed class CouponSportJoinRow
    {
        public Guid CouponId { get; set; }
        public Guid SportId { get; set; }
        public string SportName { get; set; } = string.Empty;
    }

    private sealed class CouponCustomerJoinRow
    {
        public Guid CouponId { get; set; }
        public Guid CustomerId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public int UsedCount { get; set; }
    }

    private sealed class CouponRedemptionHistoryRow
    {
        public Guid Id { get; set; }
        public Guid BookingId { get; set; }
        public Guid CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;
        public string CourtName { get; set; } = string.Empty;
        public string SportName { get; set; } = string.Empty;
        public DateTimeOffset BookingStartTimeUtc { get; set; }
        public decimal BasePriceBeforeCoupon { get; set; }
        public decimal DiscountApplied { get; set; }
        public decimal FinalPrice { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTimeOffset RedeemedAt { get; set; }
        public DateTimeOffset? ReleasedAt { get; set; }
        public string? ReleaseReason { get; set; }
    }

    private sealed class EligibleCouponRow
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string DiscountType { get; set; } = string.Empty;
        public decimal DiscountValue { get; set; }
        public DateTimeOffset ValidFrom { get; set; }
        public DateTimeOffset? ValidUntil { get; set; }
        public bool IsCustomerRestricted { get; set; }
        public int? MaxUsesTotal { get; set; }
        public int? MaxUsesPerCustomer { get; set; }
        public int ActiveTotal { get; set; }
        public int ActiveCustomer { get; set; }
    }

    private sealed class RedemptionUsageStatsRow
    {
        public int ActiveRedemptionsCount { get; set; }
        public int TotalRedemptionsCount { get; set; }
        public int MaxUsedBySingleCustomer { get; set; }
    }

    private sealed class ExhaustionCheckRow
    {
        public int? MaxUsesTotal { get; set; }
        public int? MaxUsesPerCustomer { get; set; }
        public bool IsCustomerRestricted { get; set; }
        public int ActiveTotal { get; set; }
        public bool AllAssignedCustomersExhausted { get; set; }
    }
}
