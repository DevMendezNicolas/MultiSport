using Dapper;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Auth.Repositories;
using MultiSport.Api.Features.Auth.Services;
using MultiSport.Api.Features.Bookings.Models.Dtos;
using MultiSport.Api.Features.Bookings.Repositories;
using MultiSport.Api.Features.Bookings.Services;
using MultiSport.Api.Features.Complexes.Repositories;
using MultiSport.Api.Features.Complexes.Services;
using MultiSport.Api.Features.Coupons.Repositories;
using MultiSport.Api.Features.Coupons.Services;
using MultiSport.Api.Features.Courts.Repositories;
using MultiSport.Api.Features.Courts.Services;
using MultiSport.Api.Features.Customers.Repositories;
using MultiSport.Api.Features.Customers.Services;
using MultiSport.Api.Features.Events.Repositories;
using MultiSport.Api.Features.Events.Services;
using MultiSport.Api.Features.Sports.Repositories;
using MultiSport.Api.Features.Sports.Services;
using MultiSport.Api.Features.Statistics.Models.Dtos;
using MultiSport.Api.Features.Statistics.Repositories;
using MultiSport.Api.Features.Statistics.Services;
using MultiSport.Api.Features.System.Seed.Models;
using MultiSport.Api.Features.System.Seed.Repositories;
using MultiSport.Api.Features.System.Seed.Services;
using MultiSport.Api.Features.Tournaments.Models.Dtos;
using MultiSport.Api.Features.Tournaments.Repositories;
using MultiSport.Api.Features.Tournaments.Services;
using MultiSport.Tests.Infrastructure;
using Xunit;

namespace MultiSport.Tests.System;

public sealed class DemoSeedRunnerIntegrationTests
{
    private readonly IDbConnectionFactory _factory = PostgresTestEnvironment.CreateConnectionFactory();

    private (
        DemoSeedRunner Runner,
        DemoSeedRepository SeedRepo,
        ICourtService CourtService,
        ISportService SportService,
        ICustomerService CustomerService,
        ICouponService CouponService,
        IBookingService BookingService,
        IEventService EventService,
        ITournamentService TournamentService,
        IStatisticsService StatisticsService
    ) BuildPipeline()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = "SuperSecretKeyForMultiSportTestsAtLeast32BytesLong!",
                ["Jwt:Issuer"] = "MultiSport.Tests",
                ["Jwt:Audience"] = "MultiSport.Tests.Client",
                ["ClientBaseUrl"] = "http://localhost:5173"
            })
            .Build();

        var authRepo = new AuthRepository(_factory);
        var emailService = new DevelopmentEmailService(NullLogger<DevelopmentEmailService>.Instance, configuration);
        var authService = new AuthService(authRepo, configuration, emailService, NullLogger<AuthService>.Instance);

        var complexRepo = new ComplexRepository(_factory);
        var complexService = new ComplexService(complexRepo, NullLogger<ComplexService>.Instance);

        var sportRepo = new SportRepository(_factory);
        var sportService = new SportService(sportRepo, NullLogger<SportService>.Instance);

        var courtRepo = new CourtRepository(_factory);
        var courtService = new CourtService(courtRepo, NullLogger<CourtService>.Instance);

        var customerRepo = new CustomerRepository(_factory);
        var customerService = new CustomerService(customerRepo, NullLogger<CustomerService>.Instance);

        var couponRepo = new CouponRepository(_factory);
        var couponService = new CouponService(couponRepo, NullLogger<CouponService>.Instance);

        var bookingRepo = new BookingRepository(_factory, couponRepo);
        var bookingService = new BookingService(bookingRepo, NullLogger<BookingService>.Instance);

        var eventRepo = new EventRepository(_factory);
        var eventService = new EventService(eventRepo, NullLogger<EventService>.Instance);

        var tournamentRepo = new TournamentRepository(_factory);
        var tournamentService = new TournamentService(tournamentRepo, NullLogger<TournamentService>.Instance);

        var statsRepo = new StatisticsRepository(_factory);
        var statsService = new StatisticsService(statsRepo);

        var seedRepo = new DemoSeedRepository(_factory);
        var catalogSeeder = new DemoCatalogSeeder(seedRepo, authService, complexService, sportService, courtService, customerService, couponService);
        var evTourSeeder = new DemoEventsAndTournamentsSeeder(eventService, tournamentService);
        var bookingsSeeder = new DemoBookingsSeeder(bookingService, couponService);
        var runner = new DemoSeedRunner(seedRepo, catalogSeeder, evTourSeeder, bookingsSeeder, NullLogger<DemoSeedRunner>.Instance);

        return (runner, seedRepo, courtService, sportService, customerService, couponService, bookingService, eventService, tournamentService, statsService);
    }

    [Fact]
    public async Task SeedAsync_PopulatesCompleteTwoMonthShowcaseScenarioAndMatchesAllDomainInvariants()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var options = new DemoSeedOptions("Demo Test Predio", $"demo-test-{suffix}@elpredio.test", "DemoTest2026!");
        var (runner, seedRepo, courtService, sportService, customerService, couponService, bookingService, eventService, tournamentService, statsService) = BuildPipeline();

        Guid createdComplexId = Guid.Empty;
        try
        {
            var summary = await runner.SeedAsync(resetExisting: false, options, CancellationToken.None);
            createdComplexId = summary.ComplexId;

            Assert.True(summary.CreatedOrRebuilt);
            Assert.False(summary.AlreadyExisted);
            Assert.False(summary.WasReset);
            Assert.Equal(6, summary.CourtsCount);
            Assert.Equal(42, summary.CustomersCount);
            Assert.Equal(8, summary.CouponsCount);
            Assert.Equal(5, summary.EventsCount);
            Assert.Equal(3, summary.TournamentsCount);
            Assert.True(summary.BookingsCount >= 60);

            // 1. Deportes: 1 propio creado + 1 base deshabilitado
            var catalog = (await sportService.GetCatalogAsync(createdComplexId, CancellationToken.None)).Value!;
            Assert.Contains(catalog.EnabledSports, s => s.IsCustom && s.Name == DemoCatalogSeeder.CustomSportPadelSingle);
            Assert.Contains(catalog.DisabledBaseSports, s => !s.IsCustom && s.Name.Equals("Natacion", StringComparison.OrdinalIgnoreCase));

            // 2. Canchas: 6 creadas
            var courts = await courtService.GetCourtsAsync(createdComplexId, CancellationToken.None);
            Assert.Equal(6, courts.Count);

            // 3. Clientes: 42 totales (41 activos + 1 inactivo, incluye particulares y empresas)
            var pagedCustomers = ((Ok<MultiSport.Api.Features.Customers.Models.Dtos.PagedCustomersResponse>)(
                await customerService.GetPagedAsync(createdComplexId, null, null, null, 1, 50, null, null, CancellationToken.None)).Result!).Value!;
            Assert.Equal(42, pagedCustomers.TotalCount);
            Assert.Equal(1, pagedCustomers.Items.Count(c => !c.IsActive));
            Assert.Equal(6, pagedCustomers.Items.Count(c => c.CustomerType == "organization"));

            // 4. Cupones: 8 cupones cubriendo los 5 estados efectivos + redención liberada
            var pagedCoupons = (await couponService.GetPagedAsync(createdComplexId, null, "all", 1, 20, CancellationToken.None)).Value!;
            Assert.Equal(8, pagedCoupons.TotalCount);
            Assert.Contains(pagedCoupons.Items, c => c.EffectiveStatus == "active");
            Assert.Contains(pagedCoupons.Items, c => c.EffectiveStatus == "scheduled");
            Assert.Contains(pagedCoupons.Items, c => c.EffectiveStatus == "exhausted");
            Assert.Contains(pagedCoupons.Items, c => c.EffectiveStatus == "expired");
            Assert.Contains(pagedCoupons.Items, c => c.EffectiveStatus == "cancelled");

            var padelCoupon = pagedCoupons.Items.First(c => c.Code == "PADEL5000");
            var padelDetail = ((Ok<MultiSport.Api.Features.Coupons.Models.Dtos.CouponDetailResponse>)(
                await couponService.GetByIdAsync(padelCoupon.Id, createdComplexId, CancellationToken.None)).Result!).Value!;
            Assert.Contains(padelDetail.Redemptions, r => r.Status == "applied");
            Assert.Contains(padelDetail.Redemptions, r => r.Status == "released");

            // 5. Eventos: 5 totales (2 completed, 1 cancelled, 2 confirmed)
            var events = (await eventService.GetListAsync(createdComplexId, null, null, null, null, null, CancellationToken.None)).Value!;
            Assert.Equal(5, events.Count);
            Assert.Equal(2, events.Count(e => e.Status == "completed"));
            Assert.Equal(1, events.Count(e => e.Status == "cancelled"));
            Assert.Equal(2, events.Count(e => e.Status == "confirmed"));

            // 6. Torneos: 3 totales (1 completed con campeón, 1 in_progress con Final propagada lista, 1 draft)
            var tournaments = (await tournamentService.GetAllAsync(createdComplexId, null, null, CancellationToken.None)).Value!;
            Assert.Equal(3, tournaments.Count);
            var completedSummary = Assert.Single(tournaments, t => t.Status == "completed");
            var completedDetail = ((Ok<TournamentDetailResponse>)(
                await tournamentService.GetByIdAsync(completedSummary.Id, createdComplexId, CancellationToken.None)).Result!).Value!;
            Assert.NotNull(completedDetail.ChampionTeamId);

            var inProgressSummary = Assert.Single(tournaments, t => t.Status == "in_progress");
            var inProgressFixture = ((Ok<TournamentFixtureResponse>)(
                await tournamentService.GetFixtureAsync(inProgressSummary.Id, createdComplexId, CancellationToken.None)).Result!).Value!;
            var inProgressKoStage = Assert.Single(inProgressFixture.Stages, s => s.StageType == "knockout");
            var koFinal = Assert.Single(inProgressFixture.Matches,
                m => m.StageId == inProgressKoStage.Id && m.RoundNumber == 2 && m.HomeTeamId.HasValue && m.AwayTeamId.HasValue);
            Assert.Equal("scheduled", koFinal.Status);

            var draftSummary = Assert.Single(tournaments, t => t.Status == "draft");
            Assert.Equal(8, draftSummary.TeamsCount);
            Assert.Equal(0, draftSummary.MatchesTotal);

            // 7. Turnos HOY (D+0) y MAÑANA (D+1): ambos días con agenda activa y tanda semanal 4/4 con IsLastInSeries = true
            var today = ComplexTimeHelper.GetCurrentComplexLocalDate();
            var gridToday = ((Ok<DailyGridResponse>)(await bookingService.GetDailyGridAsync(createdComplexId, today, CancellationToken.None)).Result!).Value!;
            var gridTomorrow = ((Ok<DailyGridResponse>)(await bookingService.GetDailyGridAsync(createdComplexId, today.AddDays(1), CancellationToken.None)).Result!).Value!;

            Assert.Contains(gridToday.Courts.SelectMany(c => c.Bookings), b => b.IsRecurring && b.SeriesTotal == 4 && b.IsLastInSeries);
            Assert.Contains(gridTomorrow.Courts.SelectMany(c => c.Bookings), b => b.IsRecurring && b.SeriesTotal == 4 && b.IsLastInSeries);

            // 8. Estadísticas de últimos 60 días coherentes
            var statsOverview = ((Ok<StatisticsOverviewResponse>)(await statsService.GetOverviewAsync(
                createdComplexId,
                new StatisticsQueryRequest(today.AddDays(-60), today, null, null, null),
                CancellationToken.None)).Result!).Value!;

            Assert.True(statsOverview.Kpis.ValidValueAmount > 0m);
            Assert.True(statsOverview.Kpis.ValidNetCollectedAmount > 0m);
            Assert.True(statsOverview.Kpis.CancelledRefundsAmount > 0m);
            Assert.True(statsOverview.Kpis.CancelledNetRetainedAmount > 0m);
            Assert.True(statsOverview.Kpis.ActiveActivitiesCount >= 40);
        }
        finally
        {
            if (createdComplexId != Guid.Empty)
            {
                await seedRepo.DeleteDemoComplexOnlyAsync(createdComplexId, CancellationToken.None);
            }
        }
    }

    [Fact]
    public async Task SeedAsync_SecondRunWithoutReset_IsIdempotentAndDoesNotDuplicateData()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var options = new DemoSeedOptions("Demo Idempotent", $"demo-idemp-{suffix}@elpredio.test", "DemoTest2026!");
        var (runner, seedRepo, _, _, _, _, _, _, _, _) = BuildPipeline();

        Guid createdComplexId = Guid.Empty;
        try
        {
            var first = await runner.SeedAsync(resetExisting: false, options, CancellationToken.None);
            createdComplexId = first.ComplexId;

            await using var conn = await _factory.CreateConnectionAsync();
            var bookingsAfterFirst = await conn.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM bookings WHERE complex_id = @ComplexId;",
                new { ComplexId = createdComplexId });

            var second = await runner.SeedAsync(resetExisting: false, options, CancellationToken.None);

            Assert.False(second.CreatedOrRebuilt);
            Assert.True(second.AlreadyExisted);
            Assert.Equal(createdComplexId, second.ComplexId);

            var bookingsAfterSecond = await conn.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM bookings WHERE complex_id = @ComplexId;",
                new { ComplexId = createdComplexId });

            Assert.Equal(bookingsAfterFirst, bookingsAfterSecond);
        }
        finally
        {
            if (createdComplexId != Guid.Empty)
            {
                await seedRepo.DeleteDemoComplexOnlyAsync(createdComplexId, CancellationToken.None);
            }
        }
    }

    [Fact]
    public async Task SeedAsync_WithResetExisting_RebuildsOnlyTargetComplexAndPreservesOtherComplexes()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var options = new DemoSeedOptions("Demo Reset Target", $"demo-reset-{suffix}@elpredio.test", "DemoTest2026!");
        var (runner, seedRepo, _, _, _, _, _, _, _, _) = BuildPipeline();

        var unrelatedComplexId = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, $"Keep-{suffix}");
        Guid firstComplexId = Guid.Empty;
        Guid secondComplexId = Guid.Empty;

        try
        {
            var first = await runner.SeedAsync(resetExisting: false, options, CancellationToken.None);
            firstComplexId = first.ComplexId;

            var resetSummary = await runner.SeedAsync(resetExisting: true, options, CancellationToken.None);
            secondComplexId = resetSummary.ComplexId;

            Assert.True(resetSummary.CreatedOrRebuilt);
            Assert.True(resetSummary.WasReset);
            Assert.NotEqual(firstComplexId, secondComplexId);

            await using var conn = await _factory.CreateConnectionAsync();
            var oldExists = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM complexes WHERE id = @Id;", new { Id = firstComplexId });
            var newExists = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM complexes WHERE id = @Id;", new { Id = secondComplexId });
            var unrelatedExists = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM complexes WHERE id = @Id;", new { Id = unrelatedComplexId });

            Assert.Equal(0, oldExists);
            Assert.Equal(1, newExists);
            Assert.Equal(1, unrelatedExists);
        }
        finally
        {
            if (secondComplexId != Guid.Empty) await seedRepo.DeleteDemoComplexOnlyAsync(secondComplexId, CancellationToken.None);
            else if (firstComplexId != Guid.Empty) await seedRepo.DeleteDemoComplexOnlyAsync(firstComplexId, CancellationToken.None);

            await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, unrelatedComplexId);
        }
    }
}
