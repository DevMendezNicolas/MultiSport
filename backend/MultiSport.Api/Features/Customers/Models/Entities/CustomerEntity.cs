namespace MultiSport.Api.Features.Customers.Models.Entities;

public class CustomerEntity
{
    public Guid Id { get; set; }
    public Guid ComplexId { get; set; }
    public string CustomerType { get; set; } = CustomerConstants.Individual;
    public string Name { get; set; } = string.Empty;
    public string? DocumentNumber { get; set; }
    public string Phone { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
}

public static class CustomerConstants
{
    public const string Individual = "individual";
    public const string Organization = "organization";

    public static readonly IReadOnlySet<string> ValidTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        Individual,
        Organization
    };

    public static string NormalizeType(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return Individual;
        }

        var trimmed = raw.Trim().ToLowerInvariant();
        return ValidTypes.Contains(trimmed) ? trimmed : trimmed;
    }

    public static string? NormalizeDocumentNumber(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var cleaned = raw.Trim()
            .Replace(".", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace("/", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal);

        return string.IsNullOrWhiteSpace(cleaned) ? null : cleaned;
    }

    public static bool IsValidDocumentNumber(string? raw)
    {
        var normalized = NormalizeDocumentNumber(raw);
        if (normalized is null)
        {
            return true;
        }

        if (normalized.Length < 7 || normalized.Length > 15)
        {
            return false;
        }

        foreach (var ch in normalized)
        {
            if (!char.IsAsciiDigit(ch))
            {
                return false;
            }
        }

        return true;
    }
}

public static class CustomerSortConstants
{
    public const string SortByName = "name";
    public const string SortByTotalActivities = "total_activities";
    public const string SortByTotalEvents = "total_events";
    public const string SortByTotalBookings = "total_bookings";
    public const string SortByTotalRecurringRules = "total_recurring_rules";
    public const string SortByLastActivityAt = "last_activity_at";
    public const string SortByCreatedAt = "created_at";
    public const string SortByTotalPaidAmount = "total_paid_amount";

    public const string DirAsc = "asc";
    public const string DirDesc = "desc";

    public static readonly IReadOnlySet<string> ValidSortBy = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        SortByName,
        SortByTotalActivities,
        SortByTotalEvents,
        SortByTotalBookings,
        SortByTotalRecurringRules,
        SortByLastActivityAt,
        SortByCreatedAt,
        SortByTotalPaidAmount
    };

    public static readonly IReadOnlySet<string> ValidSortDir = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        DirAsc,
        DirDesc
    };

    public static bool TryNormalizeSort(
        string? rawSortBy,
        string? rawSortDir,
        out string sortBy,
        out string sortDir,
        out string? errorMessage)
    {
        errorMessage = null;
        sortBy = string.IsNullOrWhiteSpace(rawSortBy) ? SortByName : rawSortBy.Trim().ToLowerInvariant();

        if (!ValidSortBy.Contains(sortBy))
        {
            sortDir = DirAsc;
            errorMessage =
                $"Criterio de ordenamiento inválido '{rawSortBy}'. Valores permitidos: {string.Join(", ", ValidSortBy.OrderBy(v => v))}.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(rawSortDir))
        {
            sortDir = sortBy == SortByName ? DirAsc : DirDesc;
            return true;
        }

        sortDir = rawSortDir.Trim().ToLowerInvariant();
        if (!ValidSortDir.Contains(sortDir))
        {
            errorMessage = $"Dirección de ordenamiento inválida '{rawSortDir}'. Valores permitidos: asc, desc.";
            return false;
        }

        return true;
    }
}
