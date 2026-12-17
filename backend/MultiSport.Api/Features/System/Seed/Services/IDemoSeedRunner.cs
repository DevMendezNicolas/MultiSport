using MultiSport.Api.Features.System.Seed.Models;

namespace MultiSport.Api.Features.System.Seed.Services;

/// <summary>
/// Contrato de ejecución idempotente del escenario demo de 2 meses.
/// </summary>
public interface IDemoSeedRunner
{
    Task<DemoSeedExecutionSummary> SeedAsync(
        bool resetExisting,
        DemoSeedOptions? options = null,
        CancellationToken ct = default);
}
