using MultiSport.Api.Features.System.Seed.Models;

namespace MultiSport.Api.Features.System.Seed.Repositories;

/// <summary>
/// Repositorio acotado para verificar existencia, confirmar verificación de correo
/// y limpiar de forma segura únicamente el complejo demo objetivo.
/// </summary>
public interface IDemoSeedRepository
{
    Task<DemoSeedComplexLookup?> GetComplexAndUserByEmailAsync(string email, CancellationToken ct);

    Task MarkUserEmailVerifiedAsync(Guid userId, CancellationToken ct);

    Task DeleteDemoComplexOnlyAsync(Guid complexId, CancellationToken ct);
}
