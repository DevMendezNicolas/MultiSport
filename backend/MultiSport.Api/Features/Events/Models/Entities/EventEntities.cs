namespace MultiSport.Api.Features.Events.Models.Entities;

public class EventEntity
{
    public Guid Id { get; set; }
    public Guid ComplexId { get; set; }
    public Guid CustomerId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string EventType { get; set; } = EventConstants.TypeOther;
    public string Status { get; set; } = EventConstants.StatusConfirmed;
    public DateTimeOffset StartTimeUtc { get; set; }
    public DateTimeOffset EndTimeUtc { get; set; }
    public int? EstimatedAttendees { get; set; }
    public bool AllowOutsideOperatingHours { get; set; } = true;
    public string PricingMode { get; set; } = EventConstants.PricingModeManual;
    public decimal? ReferenceBaseCost { get; set; }
    public decimal BaseCost { get; set; }
    public decimal SurchargePercentage { get; set; }
    public decimal SurchargeAmount { get; set; }
    public string? DiscountType { get; set; }
    public decimal DiscountValue { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal FinalPrice { get; set; }
    public decimal PaidAmount { get; set; }
    public string? Notes { get; set; }
    public string? CancellationReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
}

public class EventCourtEntity
{
    public Guid Id { get; set; }
    public Guid EventId { get; set; }
    public Guid CourtId { get; set; }
    public decimal CalculatedBaseCost { get; set; }
    public string PricingBreakdownJson { get; set; } = "[]";
    public DateTimeOffset CreatedAt { get; set; }
}

public class EventPaymentEntity
{
    public Guid Id { get; set; }
    public Guid EventId { get; set; }
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public string PaymentType { get; set; } = string.Empty;
    public string Status { get; set; } = "approved";
    public string? ReceiptUrl { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
}

public static class EventConstants
{
    public const string TypeBirthday = "birthday";
    public const string TypeCorporate = "corporate";
    public const string TypePrivateSports = "private_sports";
    public const string TypeFullDayRental = "full_day_rental";
    public const string TypeOther = "other";

    public const string StatusConfirmed = "confirmed";
    public const string StatusCompleted = "completed";
    public const string StatusCancelled = "cancelled";

    public const string PricingModeAutomatic = "automatic_calculated";
    public const string PricingModeManual = "manual_custom";

    public const string DiscountPercentage = "percentage";
    public const string DiscountFixed = "fixed";

    public const string PaymentDeposit = "deposit";
    public const string PaymentPartial = "partial";
    public const string PaymentFull = "full";
    public const string PaymentRefund = "refund";

    public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(24);

    public static readonly IReadOnlySet<string> ValidEventTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        TypeBirthday,
        TypeCorporate,
        TypePrivateSports,
        TypeFullDayRental,
        TypeOther
    };

    public static readonly IReadOnlySet<string> ValidStatuses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        StatusConfirmed,
        StatusCompleted,
        StatusCancelled
    };

    public static readonly IReadOnlySet<string> ValidDiscountTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        DiscountPercentage,
        DiscountFixed
    };

    public static readonly IReadOnlySet<string> ValidPaymentMethods = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "cash",
        "transfer",
        "card",
        "mercadopago"
    };

    public static readonly IReadOnlySet<string> ValidInboundPaymentTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        PaymentDeposit,
        PaymentPartial,
        PaymentFull
    };

    public static string? NormalizeDiscountType(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return raw.Trim().ToLowerInvariant();
    }
}
