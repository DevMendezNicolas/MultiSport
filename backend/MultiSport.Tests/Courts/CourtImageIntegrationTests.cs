using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging.Abstractions;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Courts.Models.Dtos;
using MultiSport.Api.Features.Courts.Models.Entities;
using MultiSport.Api.Features.Courts.Repositories;
using MultiSport.Api.Features.Courts.Services;
using MultiSport.Api.Features.Courts.Validators;
using MultiSport.Tests.Infrastructure;
using Xunit;

namespace MultiSport.Tests.Courts;

public sealed class CourtImageIntegrationTests : IAsyncLifetime
{
    private IDbConnectionFactory _factory = null!;
    private ICourtService _courtService = null!;
    private Guid _complexId;
    private Guid _natacionId;
    private Guid _hockeyId;
    private readonly Guid _userId = Guid.NewGuid();

    public async Task InitializeAsync()
    {
        _factory = PostgresTestEnvironment.CreateConnectionFactory();
        _courtService = new CourtService(new CourtRepository(_factory), NullLogger<CourtService>.Instance);

        _natacionId = await PostgresTestEnvironment.EnsureSportAsync(_factory, "Natacion");
        _hockeyId = await PostgresTestEnvironment.EnsureSportAsync(_factory, "Hockey");
        _complexId = await PostgresTestEnvironment.CreateTestComplexAsync(_factory, $"CourtImg-{Guid.NewGuid():N}");
    }

    public async Task DisposeAsync()
    {
        if (_complexId != Guid.Empty)
        {
            await PostgresTestEnvironment.DeleteTestComplexAsync(_factory, _complexId);
        }
    }

    [Fact]
    public void Validators_AcceptAllAllowedCourtImageKeys_AndRejectUnknownKeys()
    {
        var createValidator = new CreateCourtRequestValidator();
        var updateValidator = new UpdateCourtRequestValidator();
        var tiers = new List<CourtPricingTierDto>
        {
            new(1, new TimeOnly(8, 0), new TimeOnly(22, 0), 15000m, 60)
        };

        foreach (var validKey in CourtImageCatalog.AllowedKeys)
        {
            var createReq = new CreateCourtRequest("Cancha Test", "Pileta / Agua", true, true, 15000m, 60, [_natacionId], tiers, null, validKey);
            Assert.True(createValidator.Validate(createReq).IsValid, $"Expected key '{validKey}' to be valid on create.");

            var updateReq = new UpdateCourtRequest("Cancha Test", "Pileta / Agua", true, true, 15000m, 60, [_natacionId], tiers, null, validKey);
            Assert.True(updateValidator.Validate(updateReq).IsValid, $"Expected key '{validKey}' to be valid on update.");
        }

        var invalidCreate = new CreateCourtRequest("Cancha Test", "Arena", false, true, 15000m, 60, [_hockeyId], tiers, null, "not-a-valid-image");
        Assert.False(createValidator.Validate(invalidCreate).IsValid);

        var invalidUpdate = new UpdateCourtRequest("Cancha Test", "Arena", false, true, 15000m, 60, [_hockeyId], tiers, null, "not-a-valid-image");
        Assert.False(updateValidator.Validate(invalidUpdate).IsValid);
    }

    [Fact]
    public async Task CreateAndUpdateCourt_PersistsImageKeyIndependentlyOfSurfaceAndSports_AndDefaultsToMultidisciplina()
    {
        var tiers = new List<CourtPricingTierDto>
        {
            new(1, new TimeOnly(8, 0), new TimeOnly(22, 0), 18000m, 60)
        };

        // 1. Crear sin especificar imageKey -> debe persistir 'sticker-multidisciplina' por defecto
        var defaultRes = await _courtService.CreateCourtAsync(
            _complexId,
            _userId,
            new CreateCourtRequest("Espacio Polideportivo", "Arena", false, true, 18000m, 60, [_hockeyId], tiers),
            CancellationToken.None);
        var defaultCourt = Assert.IsType<Created<CourtResponse>>(defaultRes.Result).Value!;
        Assert.Equal("sticker-multidisciplina", defaultCourt.ImageKey);
        Assert.Equal("Arena", defaultCourt.SurfaceType);

        // 2. Crear con 'sticker-natacion' y superficie escrita 'Pileta / Agua'
        var natacionRes = await _courtService.CreateCourtAsync(
            _complexId,
            _userId,
            new CreateCourtRequest("Pileta Olímpica", "Pileta / Agua", true, true, 12000m, 60, [_natacionId], tiers, null, "sticker-natacion"),
            CancellationToken.None);
        var natacionCourt = Assert.IsType<Created<CourtResponse>>(natacionRes.Result).Value!;
        Assert.Equal("sticker-natacion", natacionCourt.ImageKey);
        Assert.Equal("Pileta / Agua", natacionCourt.SurfaceType);

        // 3. Actualizar imagen a 'sticker-hockey' y luego a fotografía 'photo-padel-cristal'
        var updateHockey = await _courtService.UpdateCourtAsync(
            defaultCourt.Id,
            _complexId,
            _userId,
            new UpdateCourtRequest("Espacio Polideportivo", "Césped Sintético", false, true, 18000m, 60, [_hockeyId, _natacionId], tiers, null, "sticker-hockey"),
            CancellationToken.None);
        var updatedHockey = Assert.IsType<Ok<CourtResponse>>(updateHockey.Result).Value!;
        Assert.Equal("sticker-hockey", updatedHockey.ImageKey);

        var updatePhoto = await _courtService.UpdateCourtAsync(
            defaultCourt.Id,
            _complexId,
            _userId,
            new UpdateCourtRequest("Espacio Polideportivo", "Cristal / Blindex", true, true, 18000m, 60, [_hockeyId], tiers, null, "photo-padel-cristal"),
            CancellationToken.None);
        var updatedPhoto = Assert.IsType<Ok<CourtResponse>>(updatePhoto.Result).Value!;
        Assert.Equal("photo-padel-cristal", updatedPhoto.ImageKey);

        // 4. Confirmar lectura desde GetCourtsAsync
        var listed = await _courtService.GetCourtsAsync(_complexId, CancellationToken.None);
        Assert.Contains(listed, c => c.Id == defaultCourt.Id && c.ImageKey == "photo-padel-cristal");
        Assert.Contains(listed, c => c.Id == natacionCourt.Id && c.ImageKey == "sticker-natacion");
    }
}
