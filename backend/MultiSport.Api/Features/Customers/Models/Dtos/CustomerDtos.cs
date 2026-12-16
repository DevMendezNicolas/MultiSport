namespace MultiSport.Api.Features.Customers.Models.Dtos;

public record CustomerSummaryDto
{
    public Guid Id { get; init; }
    public string CustomerType { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? DocumentNumber { get; init; }
    public string Phone { get; init; } = string.Empty;
    public string? Email { get; init; }
    public string? Notes { get; init; }
    public bool IsActive { get; init; }
    public int TotalBookings { get; init; }
    public int TotalRecurringRules { get; init; }
    public int TotalEvents { get; init; }
    public int TotalActivities { get; init; }
    public decimal TotalPaidAmount { get; init; }
    public DateTimeOffset? LastActivityAt { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }

    public CustomerSummaryDto() { }
}

public record PagedCustomersResponse(
    IReadOnlyList<CustomerSummaryDto> Items,
    int TotalCount,
    int Page,
    int PageSize
);

public record CustomerDetailResponse
{
    public Guid Id { get; init; }
    public Guid ComplexId { get; init; }
    public string CustomerType { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? DocumentNumber { get; init; }
    public string Phone { get; init; } = string.Empty;
    public string? Email { get; init; }
    public string? Notes { get; init; }
    public bool IsActive { get; init; }
    public int TotalBookings { get; init; }
    public int TotalRecurringRules { get; init; }
    public int TotalEvents { get; init; }
    public int TotalActivities { get; init; }
    public decimal TotalPaidAmount { get; init; }
    public DateTimeOffset? LastActivityAt { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }

    public CustomerDetailResponse() { }
}

public record CustomerHistoryItemDto
{
    public Guid Id { get; init; }
    public string ActivityType { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateTimeOffset? StartTimeUtc { get; init; }
    public DateTimeOffset? EndTimeUtc { get; init; }
    public string? CourtSummary { get; init; }
    public decimal Amount { get; init; }
    public decimal PaidAmount { get; init; }
    public string? Notes { get; init; }
    public DateTimeOffset SortTimestampUtc { get; init; }
    public int? DayOfWeek { get; init; }
    public string? RecurringStartTime { get; init; }
    public string? RecurringEndTime { get; init; }

    public CustomerHistoryItemDto() { }
}

public record CustomerHistoryResponse(
    Guid CustomerId,
    IReadOnlyList<CustomerHistoryItemDto> Items
);

public record CreateCustomerRequest(
    string CustomerType,
    string Name,
    string? DocumentNumber,
    string Phone,
    string? Email,
    string? Notes
);

public record UpdateCustomerRequest(
    string CustomerType,
    string Name,
    string? DocumentNumber,
    string Phone,
    string? Email,
    string? Notes
);

public record UpdateCustomerStatusRequest(
    bool IsActive
);
