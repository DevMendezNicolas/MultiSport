using Microsoft.AspNetCore.Http.HttpResults;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Auth.Models.Dtos;
using MultiSport.Api.Features.Auth.Services;
using MultiSport.Api.Features.Complexes.Models.Dtos;
using MultiSport.Api.Features.Complexes.Services;
using MultiSport.Api.Features.Coupons.Models.Dtos;
using MultiSport.Api.Features.Coupons.Services;
using MultiSport.Api.Features.Courts.Models.Dtos;
using MultiSport.Api.Features.Courts.Services;
using MultiSport.Api.Features.Customers.Models.Dtos;
using MultiSport.Api.Features.Customers.Services;
using MultiSport.Api.Features.Sports.Models.Dtos;
using MultiSport.Api.Features.Sports.Services;
using MultiSport.Api.Features.System.Seed.Models;
using MultiSport.Api.Features.System.Seed.Repositories;
using ComplexProfileUpdateRequest = MultiSport.Api.Features.Complexes.Models.Dtos.UpdateComplexProfileRequest;

namespace MultiSport.Api.Features.System.Seed.Services;

/// <summary>
/// Crea la identidad base del complejo demo, horarios, catálogo híbrido de deportes,
/// canchas con reglas tarifarias diferenciadas, directorio de 42 clientes y cupones.
/// </summary>
public sealed class DemoCatalogSeeder
{
    public const string CustomSportPadelSingle = "Pádel Single";

    private readonly IDemoSeedRepository _seedRepository;
    private readonly IAuthService _authService;
    private readonly IComplexService _complexService;
    private readonly ISportService _sportService;
    private readonly ICourtService _courtService;
    private readonly ICustomerService _customerService;
    private readonly ICouponService _couponService;

    public DemoCatalogSeeder(
        IDemoSeedRepository seedRepository,
        IAuthService authService,
        IComplexService complexService,
        ISportService sportService,
        ICourtService courtService,
        ICustomerService customerService,
        ICouponService couponService)
    {
        _seedRepository = seedRepository;
        _authService = authService;
        _complexService = complexService;
        _sportService = sportService;
        _courtService = courtService;
        _customerService = customerService;
        _couponService = couponService;
    }

    public async Task<DemoSeedCatalogResult> SeedAsync(
        DemoSeedOptions options,
        DateOnly today,
        CancellationToken ct)
    {
        // 1. Registrar cuenta y complejo mediante flujo oficial de Auth
        var regResult = await _authService.RegisterComplexAsync(
            new RegisterComplexRequest(
                Name: options.ComplexName,
                Email: options.Email,
                Password: options.Password,
                ConfirmPassword: options.Password,
                AcceptedTerms: true),
            ct);

        if (regResult.Result is not Ok<RegisterSuccessResponse>)
        {
            throw new InvalidOperationException($"No se pudo registrar el complejo demo '{options.Email}'.");
        }

        var lookup = await _seedRepository.GetComplexAndUserByEmailAsync(options.Email, ct)
            ?? throw new InvalidOperationException("El complejo demo no pudo recuperarse tras el registro.");

        await _seedRepository.MarkUserEmailVerifiedAsync(lookup.UserId, ct);

        // 2. Perfil completo y horarios de atención 08:00 - 23:00 los 7 días
        await _complexService.UpdateProfileAsync(
            lookup.ComplexId,
            new ComplexProfileUpdateRequest(
                Name: options.ComplexName,
                TaxId: "30-71845920-4",
                CbuAlias: "ELPREDIO.DEPORTES.MP",
                Address: "Av. del Libertador 4820",
                Phone: "+54 11 4789-3210",
                City: "Palermo, Buenos Aires",
                LogoUrl: null),
            ct);

        var schedules = Enumerable.Range(0, 7)
            .Select(day => new ComplexScheduleItemDto(
                DayOfWeek: day,
                OpeningTime: new TimeOnly(8, 0),
                ClosingTime: new TimeOnly(23, 0),
                IsClosed: false))
            .ToList();

        await _complexService.UpdateSchedulesAsync(lookup.ComplexId, new UpdateComplexSchedulesRequest(schedules), ct);

        // 3. Catálogo híbrido de deportes (1 base deshabilitado + 1 custom del complejo)
        var sportsByName = await SeedSportsCatalogAsync(lookup.ComplexId, lookup.UserId, ct);

        // 4. 6 Canchas con imágenes mixtas y tarifas diurnas / nocturnas
        var courtsByKey = await SeedCourtsAsync(lookup.ComplexId, lookup.UserId, sportsByName, ct);

        // 5. Directorio de 42 clientes (36 individuales, 1 inactivo, 6 organizaciones)
        var (individuals, organizations, vipCustomers) = await SeedCustomersAsync(lookup.ComplexId, lookup.UserId, ct);

        // 6. Cupones iniciales en distintos estados (Vigentes, Programado, Agotado en curso, Caducado en preparación, Cancelado)
        var couponsByCode = await SeedCouponsAsync(lookup.ComplexId, lookup.UserId, today, sportsByName, vipCustomers, ct);

        return new DemoSeedCatalogResult(
            ComplexId: lookup.ComplexId,
            UserId: lookup.UserId,
            SportsByName: sportsByName,
            CourtsByKey: courtsByKey,
            ActiveIndividualCustomers: individuals,
            OrganizationCustomers: organizations,
            VipCustomers: vipCustomers,
            CouponsByCode: couponsByCode);
    }

    private async Task<IReadOnlyDictionary<string, Guid>> SeedSportsCatalogAsync(
        Guid complexId,
        Guid userId,
        CancellationToken ct)
    {
        var initialCatalog = await _sportService.GetCatalogAsync(complexId, ct);
        var natacion = initialCatalog.Value!.EnabledSports.FirstOrDefault(s => s.Name.Equals("Natacion", StringComparison.OrdinalIgnoreCase));
        if (natacion is not null)
        {
            await _sportService.DisableBaseSportAsync(complexId, natacion.Id, userId, ct);
        }

        await _sportService.CreateCustomSportAsync(
            complexId,
            userId,
            new CreateCustomSportRequest(Name: CustomSportPadelSingle, MaxPlayers: 2, IconUrl: null),
            ct);

        var refreshed = await _sportService.GetCatalogAsync(complexId, ct);
        return refreshed.Value!.EnabledSports.ToDictionary(s => s.Name, s => s.Id, StringComparer.OrdinalIgnoreCase);
    }

    private async Task<IReadOnlyDictionary<string, CourtResponse>> SeedCourtsAsync(
        Guid complexId,
        Guid userId,
        IReadOnlyDictionary<string, Guid> sports,
        CancellationToken ct)
    {
        var courts = new Dictionary<string, CourtResponse>(StringComparer.Ordinal);

        courts["padel1"] = await CreateCourtAsync(
            complexId, userId,
            name: "Cancha 1 — Pádel Cristal",
            surfaceType: "Césped Sintético",
            isCovered: true,
            hasLighting: true,
            imageKey: "photo-padel-cristal",
            sportConfigs:
            [
                (sports["Padel"], 28000m, 34000m, 60),
                (sports[CustomSportPadelSingle], 20000m, 24000m, 60)
            ],
            ct);

        courts["padel2"] = await CreateCourtAsync(
            complexId, userId,
            name: "Cancha 2 — Pádel Panorámica",
            surfaceType: "Césped Sintético",
            isCovered: false,
            hasLighting: true,
            imageKey: "sticker-raquetas",
            sportConfigs: [(sports["Padel"], 26000m, 32000m, 60)],
            ct);

        courts["futbolCentral"] = await CreateCourtAsync(
            complexId, userId,
            name: "Cancha Central — Fútbol 5/6",
            surfaceType: "Césped Sintético",
            isCovered: false,
            hasLighting: true,
            imageKey: "photo-futbol-cesped",
            sportConfigs:
            [
                (sports["Futbol 5"], 42000m, 52000m, 60),
                (sports["Futbol 6"], 48000m, 58000m, 60)
            ],
            ct);

        courts["arenaSur"] = await CreateCourtAsync(
            complexId, userId,
            name: "Arena Sur — Fútbol 7 / Futsal",
            surfaceType: "Piso Sintético",
            isCovered: true,
            hasLighting: true,
            imageKey: "photo-futsal-cemento",
            sportConfigs:
            [
                (sports["Futbol 7"], 56000m, 66000m, 60),
                (sports["Futsal"], 44000m, 52000m, 60)
            ],
            ct);

        courts["tenis3"] = await CreateCourtAsync(
            complexId, userId,
            name: "Cancha 3 — Tenis Polvo",
            surfaceType: "Polvo de Ladrillo",
            isCovered: false,
            hasLighting: true,
            imageKey: "photo-tenis-polvo",
            sportConfigs: [(sports["Tenis"], 24000m, 30000m, 60)],
            ct);

        courts["estadio"] = await CreateCourtAsync(
            complexId, userId,
            name: "Estadio — Básquet y Vóley",
            surfaceType: "Parquet / Madera",
            isCovered: true,
            hasLighting: true,
            imageKey: "photo-basket-madera",
            sportConfigs:
            [
                (sports["Basket"], 36000m, 44000m, 60),
                (sports["Voley"], 32000m, 38000m, 60)
            ],
            ct);

        return courts;
    }

    private async Task<CourtResponse> CreateCourtAsync(
        Guid complexId,
        Guid userId,
        string name,
        string surfaceType,
        bool isCovered,
        bool hasLighting,
        string imageKey,
        IReadOnlyList<(Guid SportId, decimal DayPrice, decimal NightPrice, int DurationMinutes)> sportConfigs,
        CancellationToken ct)
    {
        var tiers = new List<CourtPricingTierDto>();
        var customConfigs = new List<CourtSportConfigDto>();

        foreach (var (sportId, dayPrice, nightPrice, duration) in sportConfigs)
        {
            customConfigs.Add(new CourtSportConfigDto(sportId, dayPrice, duration));
            for (var day = 0; day <= 6; day++)
            {
                tiers.Add(new CourtPricingTierDto(day, new TimeOnly(8, 0), new TimeOnly(18, 0), dayPrice, duration, sportId));
                tiers.Add(new CourtPricingTierDto(day, new TimeOnly(18, 0), new TimeOnly(23, 0), nightPrice, duration, sportId));
            }
        }

        var response = await _courtService.CreateCourtAsync(
            complexId,
            userId,
            new CreateCourtRequest(
                Name: name,
                SurfaceType: surfaceType,
                IsCovered: isCovered,
                HasLighting: hasLighting,
                BasePrice: sportConfigs[0].DayPrice,
                DurationMinutes: sportConfigs[0].DurationMinutes,
                SportIds: sportConfigs.Select(s => s.SportId).ToList(),
                PricingTiers: tiers,
                CustomSportPrices: customConfigs,
                ImageKey: imageKey),
            ct);

        if (response.Result is not Created<CourtResponse> created || created.Value is null)
        {
            throw new InvalidOperationException($"No se pudo crear la cancha '{name}': {response.Result}");
        }

        return created.Value;
    }

    private async Task<(IReadOnlyList<CustomerDetailResponse> ActiveIndividuals, IReadOnlyList<CustomerDetailResponse> Organizations, IReadOnlyList<CustomerDetailResponse> VipCustomers)>
        SeedCustomersAsync(Guid complexId, Guid userId, CancellationToken ct)
    {
        (string Name, string Dni, string Phone, string Email, string Notes)[] individualDefs =
        [
            ("Martín Rodríguez", "35842190", "+541155000101", "martin.rodriguez@ejemplos.com", "Socio VIP — jugador habitual de pádel nocturno"),
            ("Camila Fernández", "37119482", "+541155000102", "camila.fernandez@ejemplos.com", "Socia VIP — titular de tanda semanal en Cancha 1"),
            ("Lucas Pereyra", "34901223", "+541155000103", "lucas.pereyra@ejemplos.com", "Socio VIP — capitán equipo Atlético Palermo"),
            ("Sofía Gómez", "38451209", "+541155000104", "sofia.gomez@ejemplos.com", "Socia VIP — alumna frecuente de tenis y vóley"),
            ("Diego Morales", "33610877", "+541155000105", "diego.morales@ejemplos.com", "Organizador de cumpleaños infantiles deportivos"),
            ("Valentina Díaz", "39104512", "+541155000106", "valentina.diaz@ejemplos.com", "Pádel doble femenino tarde"),
            ("Tomás Herrera", "36221840", "+541155000107", "tomas.herrera@ejemplos.com", "Grupo fijo Fútbol 5 de los jueves"),
            ("Luciana Romero", "40112980", "+541155000108", "luciana.romero@ejemplos.com", "Torneos mixtos de pádel"),
            ("Joaquín Paz", "35449102", "+541155000109", "joaquin.paz@ejemplos.com", "Turno matutino tenis polvo"),
            ("Agustina Vega", "38770415", "+541155000110", "agustina.vega@ejemplos.com", "Prácticas de vóley nocturno"),
            ("Nicolás Castro", "34118956", "+541155000111", "nicolas.castro@ejemplos.com", "Capitán Los Pumas FC"),
            ("Santiago Navarro", "36998234", "+541155000112", "santiago.navarro@ejemplos.com", "Capitán Deportivo Belgrano"),
            ("Mariano Torres", "32887410", "+541155000113", "mariano.torres@ejemplos.com", "Capitán Real Cañitas"),
            ("Pablo Medina", "35112094", "+541155000114", "pablo.medina@ejemplos.com", "Capitán Inter Colegiales"),
            ("Andrés Morales", "33904561", "+541155000115", "andres.morales@ejemplos.com", "Capitán San Telmo United"),
            ("Juan Cruz Quiroga", "37556129", "+541155000116", "juancruz.quiroga@ejemplos.com", "Capitán La Banda del 5"),
            ("Gastón Figueroa", "34667012", "+541155000117", "gaston.figueroa@ejemplos.com", "Capitán Racing del Parque"),
            ("Carolina Méndez", "39445210", "+541155000118", "carolina.mendez@ejemplos.com", "Reserva pádel fin de semana"),
            ("Federico Ruiz", "36119023", "+541155000119", "federico.ruiz@ejemplos.com", "Fútbol 7 en Arena Sur"),
            ("Florencia Silva", "40881234", "+541155000120", "florencia.silva@ejemplos.com", "Clases individuales de tenis"),
            ("Matías Sosa", "35998712", "+541155000121", "matias.sosa@ejemplos.com", "Goleador histórico Copa Primavera"),
            ("Emilia Cabrera", "38123990", "+541155000122", "emilia.cabrera@ejemplos.com", "Pádel cristal 19:00 hs"),
            ("Ramiro López", "33774125", "+541155000123", "ramiro.lopez@ejemplos.com", "Futsal de los martes"),
            ("Julieta Álvarez", "41002938", "+541155000124", "julieta.alvarez@ejemplos.com", "Básquet 3x3 en Estadio"),
            ("Bruno Giménez", "36789012", "+541155000125", "bruno.gimenez@ejemplos.com", "Fútbol 6 nocturno"),
            ("Micaela Ortiz", "39556781", "+541155000126", "micaela.ortiz@ejemplos.com", "Pádel single por la mañana"),
            ("Lautaro Benítez", "37890123", "+541155000127", "lautaro.benitez@ejemplos.com", "Fútbol 5 fines de semana"),
            ("Antonella Ríos", "40223491", "+541155000128", "antonella.rios@ejemplos.com", "Vóley recreativo"),
            ("Franco Acuña", "35224819", "+541155000129", "franco.acuña@ejemplos.com", "Grupo Futsal Palermo"),
            ("Natalia Ponce", "38331940", "+541155000130", "natalia.ponce@ejemplos.com", "Tenis dobles domingo"),
            ("Ezequiel Luna", "34556218", "+541155000131", "ezequiel.luna@ejemplos.com", "Básquet liga amateur"),
            ("Rocío Peralta", "39887123", "+541155000132", "rocio.peralta@ejemplos.com", "Pádel nocturno"),
            ("Sebastián Rojas", "33112045", "+541155000133", "sebastian.rojas@ejemplos.com", "Fútbol 7 jueves a la noche"),
            ("Camila Domínguez", "41559021", "+541155000134", "camila.dominguez@ejemplos.com", "Tenis polvo vespertino"),
            ("Gonzalo Molina", "36443198", "+541155000135", "gonzalo.molina@ejemplos.com", "Fútbol 5 y Pádel"),
            ("Hernán Quiroga (Inactivo)", "31009988", "+541155000136", "hernan.inactivo@ejemplos.com", "Dado de baja por cambio de ciudad")
        ];

        (string Name, string Cuit, string Phone, string Email, string Notes)[] orgDefs =
        [
            ("TechCorp Argentina S.A.", "30715000001", "+541148901100", "eventos@techcorp.ejemplos.com", "After office corporativo mensual"),
            ("Estudio Sur Consultores", "30715000002", "+541148902200", "rrhh@estudiosur.ejemplos.com", "Jornadas de integración de equipos"),
            ("Banco del Plata RRHH", "30715000003", "+541148903300", "bienestar@bancodelplata.ejemplos.com", "Torneos anuales inter-sucursales"),
            ("Agencia Impulso Digital", "30715000004", "+541148904400", "personas@impulsodigital.ejemplos.com", "Clínicas deportivas de pádel"),
            ("Colegio San Martín Deportes", "30715000005", "+541148905500", "deportes@sanmartin.ejemplos.com", "Alquiler de Estadio para intercolegiales"),
            ("Clínica Norte Bienestar", "30715000006", "+541148906600", "salud@clinicanorte.ejemplos.com", "Beneficio saludable para personal médico")
        ];

        var activeIndividuals = new List<CustomerDetailResponse>();
        for (var i = 0; i < individualDefs.Length; i++)
        {
            var def = individualDefs[i];
            // Normalizar email ASCII limpio
            var safeEmail = def.Email.Replace("ñ", "n", StringComparison.OrdinalIgnoreCase);
            var created = await CreateCustomerAsync(complexId, userId, "individual", def.Name, def.Dni, def.Phone, safeEmail, def.Notes, ct);

            if (i == individualDefs.Length - 1)
            {
                await _customerService.UpdateStatusAsync(complexId, userId, created.Id, new UpdateCustomerStatusRequest(false), ct);
            }
            else
            {
                activeIndividuals.Add(created);
            }
        }

        var organizations = new List<CustomerDetailResponse>();
        foreach (var def in orgDefs)
        {
            var created = await CreateCustomerAsync(complexId, userId, "organization", def.Name, def.Cuit, def.Phone, def.Email, def.Notes, ct);
            organizations.Add(created);
        }

        return (activeIndividuals, organizations, activeIndividuals.Take(4).ToList());
    }

    private async Task<CustomerDetailResponse> CreateCustomerAsync(
        Guid complexId,
        Guid userId,
        string type,
        string name,
        string doc,
        string phone,
        string email,
        string notes,
        CancellationToken ct)
    {
        var res = await _customerService.CreateAsync(
            complexId,
            userId,
            new CreateCustomerRequest(type, name, doc, phone, email, notes),
            ct);

        if (res.Result is not Created<CustomerDetailResponse> created || created.Value is null)
        {
            throw new InvalidOperationException($"No se pudo crear el cliente '{name}': {res.Result}");
        }

        return created.Value;
    }

    private async Task<IReadOnlyDictionary<string, CouponDetailResponse>> SeedCouponsAsync(
        Guid complexId,
        Guid userId,
        DateOnly today,
        IReadOnlyDictionary<string, Guid> sports,
        IReadOnlyList<CustomerDetailResponse> vipCustomers,
        CancellationToken ct)
    {
        DateTimeOffset At(DateOnly date, int hour, int minute = 0) =>
            ComplexTimeHelper.CombineComplexLocalToUtc(date, new TimeSpan(hour, minute, 0));

        var result = new Dictionary<string, CouponDetailResponse>(StringComparer.OrdinalIgnoreCase);

        async Task<CouponDetailResponse> AddAsync(CreateCouponRequest req)
        {
            var res = await _couponService.CreateAsync(complexId, userId, req, ct);
            if (res.Result is not Created<CouponDetailResponse> created || created.Value is null)
            {
                throw new InvalidOperationException($"No se pudo crear cupón '{req.Code}': {res.Result}");
            }
            return created.Value;
        }

        result["VERANO15"] = await AddAsync(new CreateCouponRequest(
            Code: "VERANO15",
            Name: "Temporada Verano 15% OFF",
            Description: "Descuento general aplicable en cualquier disciplina del complejo.",
            DiscountType: "percentage",
            DiscountValue: 15m,
            ValidFrom: At(today.AddDays(-35), 0),
            ValidUntil: At(today.AddDays(30), 23, 59),
            HasTimeWindow: false,
            IsSportRestricted: false,
            SportIds: null,
            IsCustomerRestricted: false,
            CustomerIds: null,
            MaxUsesTotal: 50,
            MaxUsesPerCustomer: 3));

        result["PADEL5000"] = await AddAsync(new CreateCouponRequest(
            Code: "PADEL5000",
            Name: "Promo Raquetas $5.000",
            Description: "Descuento fijo exclusivo para Pádel, Pádel Single y Tenis.",
            DiscountType: "fixed_amount",
            DiscountValue: 5000m,
            ValidFrom: At(today.AddDays(-25), 0),
            ValidUntil: At(today.AddDays(20), 23, 59),
            HasTimeWindow: false,
            IsSportRestricted: true,
            SportIds: [sports["Padel"], sports[CustomSportPadelSingle], sports["Tenis"]],
            IsCustomerRestricted: false,
            CustomerIds: null,
            MaxUsesTotal: 30,
            MaxUsesPerCustomer: 2));

        result["VIPELPREDIO"] = await AddAsync(new CreateCouponRequest(
            Code: "VIPELPREDIO",
            Name: "Beneficio Socios VIP 20%",
            Description: "Cupón nominado exclusivo para clientes frecuentes seleccionados.",
            DiscountType: "percentage",
            DiscountValue: 20m,
            ValidFrom: At(today.AddDays(-15), 0),
            ValidUntil: At(today.AddDays(45), 23, 59),
            HasTimeWindow: false,
            IsSportRestricted: false,
            SportIds: null,
            IsCustomerRestricted: true,
            CustomerIds: vipCustomers.Select(v => v.Id).ToList(),
            MaxUsesTotal: null,
            MaxUsesPerCustomer: 4));

        result["NOCTURNO10"] = await AddAsync(new CreateCouponRequest(
            Code: "NOCTURNO10",
            Name: "Promoción Turnos Nocturnos 10%",
            Description: "Ahorro de bienvenida para nuevas reservas en cualquier deporte.",
            DiscountType: "percentage",
            DiscountValue: 10m,
            ValidFrom: At(today.AddDays(-20), 0),
            ValidUntil: At(today.AddDays(25), 23, 59),
            HasTimeWindow: false,
            IsSportRestricted: false,
            SportIds: null,
            IsCustomerRestricted: false,
            CustomerIds: null,
            MaxUsesTotal: 40,
            MaxUsesPerCustomer: 2));

        result["OTONO2026"] = await AddAsync(new CreateCouponRequest(
            Code: "OTONO2026",
            Name: "Lanzamiento Otoño — 12% OFF",
            Description: "Campaña promocional programada para el próximo mes.",
            DiscountType: "percentage",
            DiscountValue: 12m,
            ValidFrom: At(today.AddDays(10), 0),
            ValidUntil: At(today.AddDays(45), 23, 59),
            HasTimeWindow: false,
            IsSportRestricted: false,
            SportIds: null,
            IsCustomerRestricted: false,
            CustomerIds: null,
            MaxUsesTotal: 100,
            MaxUsesPerCustomer: 2));

        // Cupón con tope bajo (3 usos) que se agotará al aplicar 3 turnos en DemoBookingsSeeder
        result["FLASHF5"] = await AddAsync(new CreateCouponRequest(
            Code: "FLASHF5",
            Name: "Relámpago Fútbol 5 -$4.000",
            Description: "Promoción limitada a los primeros 3 equipos de Fútbol 5.",
            DiscountType: "fixed_amount",
            DiscountValue: 4000m,
            ValidFrom: At(today.AddDays(-12), 0),
            ValidUntil: At(today.AddDays(10), 23, 59),
            HasTimeWindow: false,
            IsSportRestricted: true,
            SportIds: [sports["Futbol 5"]],
            IsCustomerRestricted: false,
            CustomerIds: null,
            MaxUsesTotal: 3,
            MaxUsesPerCustomer: 1));

        // Se crea con vigencia temporal extendida para permitir redenciones históricas en DemoBookingsSeeder
        // y luego se cierra su ValidUntil a (today - 15) quedando como 'expired' (Caducado) con historial real.
        result["PRIMAVERA20"] = await AddAsync(new CreateCouponRequest(
            Code: "PRIMAVERA20",
            Name: "Especial Primavera 20% OFF",
            Description: "Campaña del mes pasado ya finalizada por vencimiento.",
            DiscountType: "percentage",
            DiscountValue: 20m,
            ValidFrom: At(today.AddDays(-58), 0),
            ValidUntil: At(today.AddDays(5), 23, 59),
            HasTimeWindow: false,
            IsSportRestricted: false,
            SportIds: null,
            IsCustomerRestricted: false,
            CustomerIds: null,
            MaxUsesTotal: 25,
            MaxUsesPerCustomer: 2));

        var apertura = await AddAsync(new CreateCouponRequest(
            Code: "APERTURA25",
            Name: "Inauguración El Predio 25%",
            Description: "Beneficio inicial dado de baja al iniciar la temporada de verano.",
            DiscountType: "percentage",
            DiscountValue: 25m,
            ValidFrom: At(today.AddDays(-55), 0),
            ValidUntil: At(today.AddDays(5), 23, 59),
            HasTimeWindow: false,
            IsSportRestricted: false,
            SportIds: null,
            IsCustomerRestricted: false,
            CustomerIds: null,
            MaxUsesTotal: 20,
            MaxUsesPerCustomer: 1));

        await _couponService.CancelAsync(
            apertura.Coupon.Id,
            complexId,
            userId,
            new CancelCouponRequest("Campaña reemplazada por promociones de Temporada Verano"),
            ct);

        result["APERTURA25"] = apertura;
        return result;
    }
}
