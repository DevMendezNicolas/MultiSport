using MultiSport.Api.Common;
using MultiSport.Api.Features.System.Seed.Models;
using MultiSport.Api.Features.System.Seed.Repositories;

namespace MultiSport.Api.Features.System.Seed.Services;

/// <summary>
/// Orquestador del comando CLI de entorno Development (--seed-demo / --reset-demo).
/// </summary>
public sealed class DemoSeedRunner : IDemoSeedRunner
{
    private readonly IDemoSeedRepository _seedRepository;
    private readonly DemoCatalogSeeder _catalogSeeder;
    private readonly DemoEventsAndTournamentsSeeder _eventsAndTournamentsSeeder;
    private readonly DemoBookingsSeeder _bookingsSeeder;
    private readonly ILogger<DemoSeedRunner> _logger;

    public DemoSeedRunner(
        IDemoSeedRepository seedRepository,
        DemoCatalogSeeder catalogSeeder,
        DemoEventsAndTournamentsSeeder eventsAndTournamentsSeeder,
        DemoBookingsSeeder bookingsSeeder,
        ILogger<DemoSeedRunner> logger)
    {
        _seedRepository = seedRepository ?? throw new ArgumentNullException(nameof(seedRepository));
        _catalogSeeder = catalogSeeder ?? throw new ArgumentNullException(nameof(catalogSeeder));
        _eventsAndTournamentsSeeder = eventsAndTournamentsSeeder ?? throw new ArgumentNullException(nameof(eventsAndTournamentsSeeder));
        _bookingsSeeder = bookingsSeeder ?? throw new ArgumentNullException(nameof(bookingsSeeder));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<DemoSeedExecutionSummary> SeedAsync(
        bool resetExisting,
        DemoSeedOptions? options = null,
        CancellationToken ct = default)
    {
        var effectiveOptions = options ?? DemoSeedOptions.Default;
        var existing = await _seedRepository.GetComplexAndUserByEmailAsync(effectiveOptions.Email, ct);
        var wasReset = false;

        if (existing is not null)
        {
            if (!resetExisting)
            {
                _logger.LogInformation(
                    "El complejo demo {ComplexName} ({Email}) ya existe (ComplexId: {ComplexId}). Se omiten duplicados; ejecutá --reset-demo para regenerarlo.",
                    existing.ComplexName,
                    effectiveOptions.Email,
                    existing.ComplexId);

                return new DemoSeedExecutionSummary(
                    CreatedOrRebuilt: false,
                    AlreadyExisted: true,
                    WasReset: false,
                    ComplexId: existing.ComplexId,
                    UserId: existing.UserId,
                    ComplexName: existing.ComplexName,
                    LoginEmail: effectiveOptions.Email,
                    CourtsCount: 0,
                    CustomersCount: 0,
                    CouponsCount: 0,
                    BookingsCount: 0,
                    EventsCount: 0,
                    TournamentsCount: 0);
            }

            _logger.LogInformation(
                "Reiniciando complejo demo {ComplexName} (ComplexId: {ComplexId}) antes de regenerar datos...",
                existing.ComplexName,
                existing.ComplexId);

            await _seedRepository.DeleteDemoComplexOnlyAsync(existing.ComplexId, ct);
            wasReset = true;
        }

        var today = ComplexTimeHelper.GetCurrentComplexLocalDate();

        var catalog = await _catalogSeeder.SeedAsync(effectiveOptions, today, ct);
        var (eventsCount, tournamentsCount) = await _eventsAndTournamentsSeeder.SeedAsync(catalog, today, ct);
        var bookingsCount = await _bookingsSeeder.SeedAsync(catalog, today, ct);

        _logger.LogInformation(
            "Seed demo completado para {ComplexName} ({Email}). Canchas: {Courts}, Clientes: {Customers}, Cupones: {Coupons}, Turnos: {Bookings}, Eventos: {Events}, Torneos: {Tournaments}.",
            effectiveOptions.ComplexName,
            effectiveOptions.Email,
            catalog.CourtsByKey.Count,
            catalog.ActiveIndividualCustomers.Count + catalog.OrganizationCustomers.Count + 1,
            catalog.CouponsByCode.Count,
            bookingsCount,
            eventsCount,
            tournamentsCount);

        return new DemoSeedExecutionSummary(
            CreatedOrRebuilt: true,
            AlreadyExisted: false,
            WasReset: wasReset,
            ComplexId: catalog.ComplexId,
            UserId: catalog.UserId,
            ComplexName: effectiveOptions.ComplexName,
            LoginEmail: effectiveOptions.Email,
            CourtsCount: catalog.CourtsByKey.Count,
            CustomersCount: catalog.ActiveIndividualCustomers.Count + catalog.OrganizationCustomers.Count + 1,
            CouponsCount: catalog.CouponsByCode.Count,
            BookingsCount: bookingsCount,
            EventsCount: eventsCount,
            TournamentsCount: tournamentsCount);
    }
}
