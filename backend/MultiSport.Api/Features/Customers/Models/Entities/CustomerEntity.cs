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
