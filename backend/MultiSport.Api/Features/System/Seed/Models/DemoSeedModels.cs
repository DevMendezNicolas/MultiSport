using MultiSport.Api.Features.Coupons.Models.Dtos;
using MultiSport.Api.Features.Courts.Models.Dtos;
using MultiSport.Api.Features.Customers.Models.Dtos;

namespace MultiSport.Api.Features.System.Seed.Models;

/// <summary>
/// Credenciales y metadatos del complejo demo utilizado para demostraciones y tests aislados.
/// </summary>
public sealed record DemoSeedOptions(
    string ComplexName,
    string Email,
    string Password
)
{
    public static DemoSeedOptions Default { get; } = new(
        ComplexName: "Complejo Deportivo El Predio",
        Email: "demo@elpredio.com",
        Password: "DemoElPredio2026!");
}

/// <summary>
/// Proyección mínima del usuario y complejo demo para validar idempotencia y limpieza acotada.
/// </summary>
public sealed record DemoSeedComplexLookup(
    Guid UserId,
    Guid ComplexId,
    string ComplexName,
    bool IsEmailVerified
);

/// <summary>
/// Resultado consolidado de la siembra de catálogo (deportes, canchas, clientes y cupones).
/// </summary>
public sealed record DemoSeedCatalogResult(
    Guid ComplexId,
    Guid UserId,
    IReadOnlyDictionary<string, Guid> SportsByName,
    IReadOnlyDictionary<string, CourtResponse> CourtsByKey,
    IReadOnlyList<CustomerDetailResponse> ActiveIndividualCustomers,
    IReadOnlyList<CustomerDetailResponse> OrganizationCustomers,
    IReadOnlyList<CustomerDetailResponse> VipCustomers,
    IReadOnlyDictionary<string, CouponDetailResponse> CouponsByCode
);

/// <summary>
/// Resumen estructurado retornado por el ejecutor del seeder demo.
/// </summary>
public sealed record DemoSeedExecutionSummary(
    bool CreatedOrRebuilt,
    bool AlreadyExisted,
    bool WasReset,
    Guid ComplexId,
    Guid UserId,
    string ComplexName,
    string LoginEmail,
    int CourtsCount,
    int CustomersCount,
    int CouponsCount,
    int BookingsCount,
    int EventsCount,
    int TournamentsCount
);
