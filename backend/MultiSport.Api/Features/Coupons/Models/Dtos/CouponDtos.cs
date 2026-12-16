namespace MultiSport.Api.Features.Coupons.Models.Dtos;

public record CouponSportItemDto(
    Guid SportId,
    string SportName
);

public record CouponCustomerItemDto(
    Guid CustomerId,
    string Name,
    string Phone,
    int UsedCount
);

public record CouponSummaryDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string DiscountType,
    decimal DiscountValue,
    DateTimeOffset ValidFrom,
    DateTimeOffset? ValidUntil,
    bool HasTimeWindow,
    bool IsSportRestricted,
    bool IsCustomerRestricted,
    int? MaxUsesTotal,
    int? MaxUsesPerCustomer,
    int ActiveRedemptionsCount,
    int TotalRedemptionsCount,
    string EffectiveStatus,
    DateTimeOffset? ExhaustedAt,
    DateTimeOffset? CancelledAt,
    string? CancellationReason,
    DateTimeOffset CreatedAt,
    IReadOnlyList<CouponSportItemDto> Sports,
    IReadOnlyList<CouponCustomerItemDto> Customers
);

public record CouponRedemptionHistoryDto(
    Guid Id,
    Guid BookingId,
    Guid CustomerId,
    string CustomerName,
    string CustomerPhone,
    string CourtName,
    string SportName,
    DateTimeOffset BookingStartTimeUtc,
    decimal BasePriceBeforeCoupon,
    decimal DiscountApplied,
    decimal FinalPrice,
    string Status,
    DateTimeOffset RedeemedAt,
    DateTimeOffset? ReleasedAt,
    string? ReleaseReason
);

public record CouponDetailResponse(
    CouponSummaryDto Coupon,
    IReadOnlyList<CouponRedemptionHistoryDto> Redemptions
);

public record PagedCouponsResponse(
    IReadOnlyList<CouponSummaryDto> Items,
    int TotalCount,
    int Page,
    int PageSize
);

public record CreateCouponRequest(
    string Code,
    string Name,
    string? Description,
    string DiscountType,
    decimal DiscountValue,
    DateTimeOffset ValidFrom,
    DateTimeOffset? ValidUntil,
    bool HasTimeWindow,
    bool IsSportRestricted,
    IReadOnlyList<Guid>? SportIds,
    bool IsCustomerRestricted,
    IReadOnlyList<Guid>? CustomerIds,
    int? MaxUsesTotal,
    int? MaxUsesPerCustomer
);

public record UpdateCouponRequest(
    string Code,
    string Name,
    string? Description,
    string DiscountType,
    decimal DiscountValue,
    DateTimeOffset ValidFrom,
    DateTimeOffset? ValidUntil,
    bool HasTimeWindow,
    bool IsSportRestricted,
    IReadOnlyList<Guid>? SportIds,
    bool IsCustomerRestricted,
    IReadOnlyList<Guid>? CustomerIds,
    int? MaxUsesTotal,
    int? MaxUsesPerCustomer
);

public record CancelCouponRequest(
    string? Reason = null
);

public record EligibleCouponDto(
    Guid Id,
    string Code,
    string Name,
    string DiscountType,
    decimal DiscountValue,
    DateTimeOffset ValidFrom,
    DateTimeOffset? ValidUntil,
    bool IsCustomerRestricted,
    int? RemainingTotalUses,
    int? RemainingCustomerUses
);

public record ValidateCouponRequest(
    string Code,
    Guid SportId,
    decimal BasePriceAfterQuickDiscount,
    Guid? CustomerId = null,
    string? CustomerPhone = null
);

public record ValidateCouponResponse(
    Guid CouponId,
    string Code,
    string Name,
    string DiscountType,
    decimal DiscountValue,
    decimal BasePriceBeforeCoupon,
    decimal DiscountAmount,
    decimal FinalPrice,
    int? RemainingTotalUses,
    int? RemainingCustomerUses
);

public record CouponRedemptionResult(
    bool Success,
    string? ErrorCode,
    string? ErrorMessage,
    Guid? CouponId = null,
    string? CouponCode = null,
    string? CouponName = null,
    string? DiscountType = null,
    decimal DiscountValue = 0,
    decimal DiscountApplied = 0,
    decimal FinalPrice = 0,
    int? RemainingTotalUses = null,
    int? RemainingCustomerUses = null
);
