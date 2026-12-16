namespace MultiSport.Api.Features.Coupons.Models.Entities;

public class Coupon
{
    public Guid Id { get; set; }
    public Guid ComplexId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string DiscountType { get; set; } = "percentage";
    public decimal DiscountValue { get; set; }
    public DateTimeOffset ValidFrom { get; set; }
    public DateTimeOffset? ValidUntil { get; set; }
    public bool HasTimeWindow { get; set; }
    public bool IsSportRestricted { get; set; }
    public bool IsCustomerRestricted { get; set; }
    public int? MaxUsesTotal { get; set; }
    public int? MaxUsesPerCustomer { get; set; }
    public DateTimeOffset? ExhaustedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public Guid? CancelledBy { get; set; }
    public string? CancellationReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
}

public class CouponRedemption
{
    public Guid Id { get; set; }
    public Guid ComplexId { get; set; }
    public Guid CouponId { get; set; }
    public Guid BookingId { get; set; }
    public Guid CustomerId { get; set; }
    public decimal BasePriceBeforeCoupon { get; set; }
    public decimal DiscountApplied { get; set; }
    public decimal FinalPrice { get; set; }
    public string Status { get; set; } = "applied";
    public DateTimeOffset RedeemedAt { get; set; }
    public Guid? RedeemedBy { get; set; }
    public DateTimeOffset? ReleasedAt { get; set; }
    public Guid? ReleasedBy { get; set; }
    public string? ReleaseReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
}
