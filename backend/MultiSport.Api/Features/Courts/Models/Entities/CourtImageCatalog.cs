namespace MultiSport.Api.Features.Courts.Models.Entities;

public static class CourtImageCatalog
{
    public const string DefaultImageKey = "sticker-multidisciplina";

    public static readonly IReadOnlySet<string> AllowedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "sticker-multidisciplina",
        "sticker-futbol",
        "sticker-handball",
        "sticker-basket",
        "sticker-voley",
        "sticker-natacion",
        "sticker-raquetas",
        "sticker-hockey",
        "photo-futbol-cesped",
        "photo-futsal-cemento",
        "photo-padel-cristal",
        "photo-basket-cemento",
        "photo-basket-madera",
        "photo-tenis-cemento",
        "photo-tenis-pasto",
        "photo-tenis-polvo",
        "photo-voley"
    };

    public static string NormalizeOrDefault(string? rawKey) =>
        string.IsNullOrWhiteSpace(rawKey) ? DefaultImageKey : rawKey.Trim().ToLowerInvariant();

    public static bool IsValidOrEmpty(string? rawKey) =>
        string.IsNullOrWhiteSpace(rawKey) || AllowedKeys.Contains(rawKey.Trim());
}
