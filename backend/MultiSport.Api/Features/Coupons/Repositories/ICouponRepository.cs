using System.Data;
using MultiSport.Api.Features.Coupons.Models.Dtos;
using MultiSport.Api.Features.Coupons.Models.Entities;

namespace MultiSport.Api.Features.Coupons.Repositories;

public interface ICouponRepository
{
    Task<PagedCouponsResponse> GetPagedAsync(
        Guid complexId,
        string? query,
        string? statusFilter,
        int page,
        int pageSize,
        DateTimeOffset now,
        CancellationToken ct);

    Task<CouponDetailResponse?> GetDetailByIdAsync(
        Guid couponId,
        Guid complexId,
        DateTimeOffset now,
        CancellationToken ct);

    Task<Coupon?> GetEntityByIdAsync(
        Guid couponId,
        Guid complexId,
        CancellationToken ct);

    Task<bool> CodeExistsAsync(
        Guid complexId,
        string normalizedCode,
        Guid? excludeCouponId,
        CancellationToken ct);

    Task<IReadOnlyList<Guid>> FilterValidComplexSportsAsync(
        Guid complexId,
        IReadOnlyList<Guid> sportIds,
        CancellationToken ct);

    Task<IReadOnlyList<Guid>> FilterValidComplexCustomersAsync(
        Guid complexId,
        IReadOnlyList<Guid> customerIds,
        CancellationToken ct);

    Task<Guid> CreateAsync(
        Coupon coupon,
        IReadOnlyList<Guid> sportIds,
        IReadOnlyList<Guid> customerIds,
        CancellationToken ct);

    Task<CouponUpdateResult> UpdateAsync(
        Guid couponId,
        Guid complexId,
        UpdateCouponRequest request,
        string normalizedCode,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);

    Task<CouponCancelResult> CancelAsync(
        Guid couponId,
        Guid complexId,
        string? reason,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct);

    Task<IReadOnlyList<EligibleCouponDto>> GetEligibleCouponsAsync(
        Guid complexId,
        Guid sportId,
        Guid? customerId,
        string? customerPhone,
        DateTimeOffset now,
        CancellationToken ct);

    Task<CouponRedemptionResult> ValidateForPreviewAsync(
        Guid complexId,
        string code,
        Guid sportId,
        decimal basePriceAfterQuickDiscount,
        Guid? customerId,
        string? customerPhone,
        DateTimeOffset now,
        CancellationToken ct);

    Task<CouponRedemptionResult> RedeemInTransactionAsync(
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
        CancellationToken ct);

    Task ReleaseByBookingsInTransactionAsync(
        IDbConnection connection,
        IDbTransaction transaction,
        Guid complexId,
        IReadOnlyList<Guid> bookingIds,
        Guid userId,
        DateTimeOffset now,
        string reason,
        CancellationToken ct);
}

public enum CouponUpdateStatus
{
    Success,
    NotFound,
    CancelledCannotEdit,
    DuplicateCode,
    LockedFieldsModified,
    LimitBelowConsumed
}

public record CouponUpdateResult(
    CouponUpdateStatus Status,
    string? ErrorMessage = null
);

public enum CouponCancelStatus
{
    Success,
    NotFound,
    AlreadyCancelled
}

public record CouponCancelResult(
    CouponCancelStatus Status
);
