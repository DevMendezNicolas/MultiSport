using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MultiSport.Api.Features.Coupons.Models.Dtos;

namespace MultiSport.Api.Features.Coupons.Services;

public interface ICouponService
{
    Task<Ok<PagedCouponsResponse>> GetPagedAsync(
        Guid complexId,
        string? query,
        string? statusFilter,
        int page,
        int pageSize,
        CancellationToken ct);

    Task<Results<Ok<CouponDetailResponse>, NotFound>> GetByIdAsync(
        Guid couponId,
        Guid complexId,
        CancellationToken ct);

    Task<Results<Created<CouponDetailResponse>, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> CreateAsync(
        Guid complexId,
        Guid userId,
        CreateCouponRequest request,
        CancellationToken ct);

    Task<Results<Ok<CouponDetailResponse>, NotFound, BadRequest<ProblemDetails>, Conflict<ProblemDetails>>> UpdateAsync(
        Guid couponId,
        Guid complexId,
        Guid userId,
        UpdateCouponRequest request,
        CancellationToken ct);

    Task<Results<NoContent, NotFound, Conflict<ProblemDetails>>> CancelAsync(
        Guid couponId,
        Guid complexId,
        Guid userId,
        CancelCouponRequest request,
        CancellationToken ct);

    Task<Ok<IReadOnlyList<EligibleCouponDto>>> GetEligibleAsync(
        Guid complexId,
        Guid sportId,
        Guid? customerId,
        string? customerPhone,
        CancellationToken ct);

    Task<Results<Ok<ValidateCouponResponse>, BadRequest<ProblemDetails>>> ValidateAsync(
        Guid complexId,
        ValidateCouponRequest request,
        CancellationToken ct);
}
