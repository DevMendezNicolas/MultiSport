using Microsoft.AspNetCore.Http.HttpResults;
using MultiSport.Api.Common;
using MultiSport.Api.Features.Events.Models.Dtos;
using MultiSport.Api.Features.Events.Services;
using MultiSport.Api.Features.System.Seed.Models;
using MultiSport.Api.Features.Tournaments.Models.Dtos;
using MultiSport.Api.Features.Tournaments.Services;

namespace MultiSport.Api.Features.System.Seed.Services;

/// <summary>
/// Siembra los 5 eventos multi-cancha (completados, cancelado con reembolso y confirmados próximos)
/// y los 3 torneos paralelos (Finalizado con campeón, En Curso con Final lista para resolver en vivo,
/// y En Inscripción con equipos reutilizados).
/// </summary>
public sealed class DemoEventsAndTournamentsSeeder
{
    private readonly IEventService _eventService;
    private readonly ITournamentService _tournamentService;

    public DemoEventsAndTournamentsSeeder(
        IEventService eventService,
        ITournamentService tournamentService)
    {
        _eventService = eventService;
        _tournamentService = tournamentService;
    }

    public async Task<(int EventsCount, int TournamentsCount)> SeedAsync(
        DemoSeedCatalogResult catalog,
        DateOnly today,
        CancellationToken ct)
    {
        var eventsCount = await SeedEventsAsync(catalog, today, ct);
        var tournamentsCount = await SeedTournamentsAsync(catalog, today, ct);
        return (eventsCount, tournamentsCount);
    }

    private static DateTimeOffset At(DateOnly date, int hour, int minute = 0) =>
        ComplexTimeHelper.CombineComplexLocalToUtc(date, new TimeSpan(hour, minute, 0));

    private async Task<int> SeedEventsAsync(DemoSeedCatalogResult catalog, DateOnly today, CancellationToken ct)
    {
        var complexId = catalog.ComplexId;
        var userId = catalog.UserId;
        var courts = catalog.CourtsByKey;
        var orgs = catalog.OrganizationCustomers;
        var birthdayOrganizer = catalog.ActiveIndividualCustomers[4]; // Diego Morales

        async Task<EventDetailResponse> CreateEventAsync(CreateEventRequest req)
        {
            var res = await _eventService.CreateAsync(complexId, userId, req, ct);
            if (res.Result is not Created<EventDetailResponse> created || created.Value is null)
            {
                throw new InvalidOperationException($"No se pudo crear el evento '{req.Title}': {res.Result}");
            }
            return created.Value;
        }

        // 1. Evento histórico completado #1 (Corporativo multi-cancha)
        var ev1 = await CreateEventAsync(new CreateEventRequest(
            CustomerId: orgs[2].Id, // Banco del Plata RRHH
            Title: "Jornada Deportiva Anual Banco del Plata",
            EventType: "corporate",
            StartTimeUtc: At(today.AddDays(-38), 13),
            EndTimeUtc: At(today.AddDays(-38), 16),
            CourtIds: [courts["futbolCentral"].Id, courts["arenaSur"].Id, courts["estadio"].Id],
            CustomBasePrice: 410000m,
            EstimatedAttendees: 65,
            SurchargePercentage: 0m,
            DiscountType: null,
            DiscountValue: 0m,
            InitialPaymentAmount: 205000m,
            InitialPaymentMethod: "transfer",
            Notes: "Alquiler de 3 espacios para olimpíada interna anual.",
            ReferenceBaseCost: 396000m));

        await _eventService.RecordPaymentAsync(complexId, userId, ev1.Id,
            new RecordEventPaymentRequest(205000m, "transfer", "full", null, "Saldo final al cierre de jornada"), ct);

        // 2. Evento histórico completado #2 (Cumpleaños infantil con 10% OFF)
        await CreateEventAsync(new CreateEventRequest(
            CustomerId: birthdayOrganizer.Id,
            Title: "Cumpleaños Deportivo Tomás (10 años)",
            EventType: "birthday",
            StartTimeUtc: At(today.AddDays(-18), 15),
            EndTimeUtc: At(today.AddDays(-18), 18),
            CourtIds: [courts["futbolCentral"].Id, courts["arenaSur"].Id],
            CustomBasePrice: 280000m,
            EstimatedAttendees: 32,
            SurchargePercentage: 0m,
            DiscountType: "percentage",
            DiscountValue: 10m,
            InitialPaymentAmount: 252000m,
            InitialPaymentMethod: "mercadopago",
            Notes: "Incluye animador, pelotas y sector merienda.",
            ReferenceBaseCost: 270000m));

        // 3. Evento histórico cancelado con devolución total de seña
        var ev3 = await CreateEventAsync(new CreateEventRequest(
            CustomerId: orgs[3].Id, // Agencia Impulso Digital
            Title: "Clínica Corporativa Agencia Impulso",
            EventType: "corporate",
            StartTimeUtc: At(today.AddDays(-8), 14),
            EndTimeUtc: At(today.AddDays(-8), 16),
            CourtIds: [courts["padel1"].Id, courts["padel2"].Id],
            CustomBasePrice: 120000m,
            EstimatedAttendees: 16,
            SurchargePercentage: 0m,
            DiscountType: null,
            DiscountValue: 0m,
            InitialPaymentAmount: 60000m,
            InitialPaymentMethod: "transfer",
            Notes: "Clínica con profesor y paletas de prueba.",
            ReferenceBaseCost: 112000m));

        await _eventService.CancelAsync(
            complexId,
            userId,
            ev3.Id,
            new CancelEventRequest("Reprogramación solicitada por tormenta — seña reintegrada por transferencia", RefundPaidAmount: true, RefundMethod: "transfer"),
            ct);

        // Finalizar automáticamente los eventos pasados vigentes (#1 y #2)
        await _eventService.CompleteExpiredEventsAsync(DateTimeOffset.UtcNow, ct);

        // 4. Evento confirmado próximo #1 (visible en agenda semanal)
        await CreateEventAsync(new CreateEventRequest(
            CustomerId: orgs[0].Id, // TechCorp Argentina S.A.
            Title: "After Office Deportivo TechCorp",
            EventType: "corporate",
            StartTimeUtc: At(today.AddDays(3), 18),
            EndTimeUtc: At(today.AddDays(3), 21),
            CourtIds: [courts["padel1"].Id, courts["futbolCentral"].Id],
            CustomBasePrice: 320000m,
            EstimatedAttendees: 42,
            SurchargePercentage: 0m,
            DiscountType: null,
            DiscountValue: 0m,
            InitialPaymentAmount: 160000m,
            InitialPaymentMethod: "transfer",
            Notes: "Seña 50% recibida. Saldo pendiente al ingreso.",
            ReferenceBaseCost: 278000m));

        // 5. Evento confirmado próximo #2 (Cumpleaños infantil en agenda semanal)
        await CreateEventAsync(new CreateEventRequest(
            CustomerId: birthdayOrganizer.Id,
            Title: "Cumpleaños Infantil Mateo (12 años)",
            EventType: "birthday",
            StartTimeUtc: At(today.AddDays(5), 15),
            EndTimeUtc: At(today.AddDays(5), 18),
            CourtIds: [courts["arenaSur"].Id, courts["estadio"].Id],
            CustomBasePrice: 240000m,
            EstimatedAttendees: 28,
            SurchargePercentage: 0m,
            DiscountType: "percentage",
            DiscountValue: 10m,
            InitialPaymentAmount: 108000m,
            InitialPaymentMethod: "mercadopago",
            Notes: "Reserva de canchas techadas con descuento familiar.",
            ReferenceBaseCost: 264000m));

        return 5;
    }

    private async Task<int> SeedTournamentsAsync(DemoSeedCatalogResult catalog, DateOnly today, CancellationToken ct)
    {
        var t1Teams = await SeedCompletedFootballTournamentAsync(catalog, today, ct);
        await SeedInProgressPadelTournamentAsync(catalog, today, ct);
        await SeedDraftFutsalTournamentAsync(catalog, today, t1Teams, ct);
        return 3;
    }

    private async Task<IReadOnlyList<TournamentTeamResponse>> SeedCompletedFootballTournamentAsync(
        DemoSeedCatalogResult catalog,
        DateOnly today,
        CancellationToken ct)
    {
        var complexId = catalog.ComplexId;
        var userId = catalog.UserId;
        var futbol5Id = catalog.SportsByName["Futbol 5"];
        var courtId = catalog.CourtsByKey["futbolCentral"].Id;

        var createRes = await _tournamentService.CreateAsync(complexId, userId, new CreateTournamentRequest(
            SportId: futbol5Id,
            Name: "Copa Primavera Fútbol 5 — Edición 2026",
            Description: "Campeonato completo de 8 equipos dividido en Zona A y Zona B con semifinales, tercer puesto y final.",
            Format: "groups_playoffs",
            StartDate: today.AddDays(-54),
            EndDate: today.AddDays(-20),
            MatchDurationMinutes: 60,
            IsHomeAndAway: false,
            HasThirdPlaceMatch: true,
            GroupCount: 2,
            QualifiersPerGroup: 2,
            BestThirdPlacesCount: 0,
            PlayoffQualifiersCount: null,
            PlayoffHomeAndAway: false,
            PlayoffAdvantageMode: "penalties",
            MinPlayersPerTeam: 5,
            MaxPlayersPerTeam: 10,
            PointsWin: 3,
            PointsDraw: 1,
            PointsLoss: 0,
            SetsToWin: null,
            YellowCardsForSuspension: 2,
            ResetYellowCardsOnPlayoffs: false,
            RegistrationFeePerTeam: 75000m,
            MatchFeePerTeam: 24000m,
            FixtureMode: "random"), ct);

        var t1 = ((Created<TournamentDetailResponse>)createRes.Result).Value!;

        (string Name, string Captain, string Phone, string[] Players)[] teamDefs =
        [
            ("Atlético Palermo", "Lucas Pereyra", "+541155000103", ["Lucas Pereyra", "Matías Sosa", "Federico Ruiz", "Joaquín Paz", "Agustín Vera", "Tomás Herrera"]),
            ("Los Pumas FC", "Nicolás Castro", "+541155000111", ["Nicolás Castro", "Bruno Silva", "Gonzalo Díaz", "Ramiro López", "Emiliano Ortiz", "Ignacio Méndez"]),
            ("Deportivo Belgrano", "Santiago Navarro", "+541155000112", ["Santiago Navarro", "Lautaro Benítez", "Franco Acuña", "Ezequiel Ríos", "Valentín Molina", "Julián Romero"]),
            ("Real Cañitas", "Mariano Torres", "+541155000113", ["Mariano Torres", "Cristian Álvarez", "Damián Flores", "Facundo Giménez", "Leandro Cabrera", "Nahuel Domínguez"]),
            ("Inter Colegiales", "Pablo Medina", "+541155000114", ["Pablo Medina", "Sebastián Rojas", "Maximiliano Vargas", "Rodrigo Castillo", "Gabriel Ibáñez", "Patricio Vega"]),
            ("San Telmo United", "Andrés Morales", "+541155000115", ["Andrés Morales", "Esteban Ponce", "Hernán Aguilar", "Marcos Luna", "Lisandro Núñez", "Iván Córdoba"]),
            ("La Banda del 5", "Juan Cruz Quiroga", "+541155000116", ["Juan Cruz Quiroga", "Bautista Ferreyra", "Thiago Ledesma", "Enzo Villalba", "Alan Peralta", "Kevin Suárez"]),
            ("Racing del Parque", "Gastón Figueroa", "+541155000117", ["Gastón Figueroa", "Luciano Correa", "Alexis Mansilla", "Ciro Ojeda", "Mauro Godoy", "Diego Paredes"])
        ];

        var teams = new List<TournamentTeamResponse>();
        var dniCounter = 40100100;
        for (var i = 0; i < teamDefs.Length; i++)
        {
            var (name, cap, phone, roster) = teamDefs[i];
            var groupId = t1.Groups[i < 4 ? 0 : 1].Id;
            var players = roster.Select((p, idx) => new CreateTournamentPlayerRequest(
                FullName: p,
                DocumentNumber: (dniCounter++).ToString(),
                Phone: idx == 0 ? phone : null,
                JerseyNumber: idx + 1,
                IsCaptain: idx == 0)).ToList();

            var tr = await _tournamentService.CreateTeamAsync(t1.Id, complexId, userId, new CreateTournamentTeamRequest(
                Name: name,
                CaptainName: cap,
                CaptainPhone: phone,
                CaptainEmail: null,
                GroupId: groupId,
                SeedNumber: i + 1,
                RegistrationFeeOverride: null,
                Notes: null,
                Players: players), ct);

            var team = ((Created<TournamentTeamResponse>)tr.Result).Value!;
            teams.Add(team);

            await _tournamentService.RecordPaymentAsync(t1.Id, team.Id, complexId, userId, new RecordTournamentPaymentRequest(
                MatchId: null, ChargeConcept: "registration", PaymentType: "payment",
                PaymentMethod: i % 2 == 0 ? "transfer" : "cash", Amount: 75000m, ReceiptUrl: null, Notes: "Inscripción abonada"), ct);
        }

        var teamLookup = teams.ToDictionary(t => t.Id);
        var fixRes = await _tournamentService.GenerateFixtureAsync(t1.Id, complexId, userId,
            new GenerateFixtureRequest("random", AssignGroupsRandomly: false, ReplaceExistingUnplayed: false), ct);
        var fixture = ((Ok<TournamentFixtureResponse>)fixRes.Result).Value!;

        (int Home, int Away)[] groupScores =
        [
            (4, 2), (3, 1), (2, 2), (3, 0),
            (5, 2), (1, 0), (2, 1), (4, 3),
            (3, 2), (2, 0), (4, 1), (1, 1)
        ];

        // Programar y completar todas las fechas de grupos (D-52, D-47, D-42) en franjas matutinas
        var matchIndex = 0;
        foreach (var m in fixture.Matches.OrderBy(x => x.RoundNumber).ThenBy(x => x.MatchOrder))
        {
            if (m.HomeTeamId is null || m.AwayTeamId is null) continue;

            var matchDate = today.AddDays(-52 + ((m.RoundNumber - 1) * 5));
            var slotHour = 10 + (matchIndex % 4);
            await ScheduleFirstFreeSlotAsync(t1.Id, m.Id, complexId, userId, courtId, matchDate, slotHour, ct);

            var (hScore, aScore) = groupScores[matchIndex % groupScores.Length];
            var home = teamLookup[m.HomeTeamId.Value];
            var away = teamLookup[m.AwayTeamId.Value];

            var events = BuildFootballEvents(home, away, hScore, aScore);

            // Generar acumulación de 2 amarillas en Rondas 1 y 2 al jugador índice 4 de Deportivo Belgrano (equipo índice 2)
            // para que cumpla suspensión en Ronda 3 sin afectar goles (que registran los índices 0..2).
            if (m.RoundNumber <= 2)
            {
                if (home.Id == teams[2].Id)
                    events.Add(new MatchEventInput(home.Id, home.Players[4].Id, "yellow_card", 1, 34, "Falta táctica"));
                else if (away.Id == teams[2].Id)
                    events.Add(new MatchEventInput(away.Id, away.Players[4].Id, "yellow_card", 1, 34, "Falta táctica"));
            }

            // Sumar algunas amarillas aisladas en otros equipos para enriquecer tabla de disciplina
            if (matchIndex % 3 == 0 && home.Id != teams[2].Id)
            {
                events.Add(new MatchEventInput(home.Id, home.Players[3].Id, "yellow_card", 1, 28, "Protesta"));
            }

            var recRes = await _tournamentService.RecordMatchResultAsync(t1.Id, m.Id, complexId, userId,
                new RecordMatchResultRequest(false, null, hScore, aScore, null, null, null, events, ConfirmSuspendedPlayersOverride: false), ct);
            EnsureOk(recRes.Result, $"Grupo T1 partido {m.Id}");

            await RecordBothTeamMatchFeesAsync(t1.Id, m.Id, home.Id, away.Id, complexId, userId, 24000m, m.RoundLabel ?? $"Fecha {m.RoundNumber}", ct);
            matchIndex++;
        }

        // Generar y jugar Playoffs completos (Semis -> 3er Puesto + Final -> Campeón coronado)
        var koStage = t1.Stages.First(s => s.StageType == "knockout");
        var poRes = await _tournamentService.GeneratePlayoffsAsync(t1.Id, koStage.Id, complexId, userId, new GeneratePlayoffsRequest(Publish: true), ct);
        var poFixture = ((Ok<TournamentFixtureResponse>)poRes.Result).Value!;

        var semis = poFixture.Matches.Where(m => m.StageId == koStage.Id && m.RoundNumber == 1).OrderBy(m => m.MatchOrder).ToList();
        for (var i = 0; i < semis.Count; i++)
        {
            var semi = semis[i];
            await ScheduleFirstFreeSlotAsync(t1.Id, semi.Id, complexId, userId, courtId, today.AddDays(-28), 11 + i, ct);

            var home = teamLookup[semi.HomeTeamId!.Value];
            var away = teamLookup[semi.AwayTeamId!.Value];
            var (hScore, aScore) = i == 0 ? (3, 1) : (4, 2);
            var events = BuildFootballEvents(home, away, hScore, aScore);

            // Tarjeta roja al jugador índice 5 del visitante en Semifinal 1 (suspensión para 3er puesto)
            if (i == 0)
            {
                events.Add(new MatchEventInput(away.Id, away.Players[5].Id, "red_card", 1, 44, "Último recurso"));
            }

            var recSemi = await _tournamentService.RecordMatchResultAsync(t1.Id, semi.Id, complexId, userId,
                new RecordMatchResultRequest(false, null, hScore, aScore, null, null, null, events, ConfirmSuspendedPlayersOverride: false), ct);
            EnsureOk(recSemi.Result, $"Semi T1 {i + 1}");

            await RecordBothTeamMatchFeesAsync(t1.Id, semi.Id, home.Id, away.Id, complexId, userId, 24000m, "Semifinal", ct);
        }

        var updatedFixture = ((Ok<TournamentFixtureResponse>)(await _tournamentService.GetFixtureAsync(t1.Id, complexId, ct)).Result).Value!;
        var round2Matches = updatedFixture.Matches
            .Where(m => m.StageId == koStage.Id && m.RoundNumber == 2)
            .OrderByDescending(m => m.MatchOrder) // Jugar 3er Puesto primero y Final último para coronar campeón limpiamente
            .ToList();

        for (var i = 0; i < round2Matches.Count; i++)
        {
            var match = round2Matches[i];
            var isFinal = match.MatchOrder == 1;
            var date = isFinal ? today.AddDays(-20) : today.AddDays(-21);
            await ScheduleFirstFreeSlotAsync(t1.Id, match.Id, complexId, userId, courtId, date, isFinal ? 16 : 12, ct);

            var home = teamLookup[match.HomeTeamId!.Value];
            var away = teamLookup[match.AwayTeamId!.Value];
            var (hScore, aScore) = isFinal ? (3, 2) : (4, 1);
            var events = BuildFootballEvents(home, away, hScore, aScore);

            var recFinal = await _tournamentService.RecordMatchResultAsync(t1.Id, match.Id, complexId, userId,
                new RecordMatchResultRequest(false, null, hScore, aScore, null, null, null, events, ConfirmSuspendedPlayersOverride: false), ct);
            EnsureOk(recFinal.Result, isFinal ? "Final T1" : "3er Puesto T1");

            await RecordBothTeamMatchFeesAsync(t1.Id, match.Id, home.Id, away.Id, complexId, userId, 24000m, isFinal ? "Final" : "Tercer Puesto", ct);
        }

        return teams;
    }

    private async Task SeedInProgressPadelTournamentAsync(
        DemoSeedCatalogResult catalog,
        DateOnly today,
        CancellationToken ct)
    {
        var complexId = catalog.ComplexId;
        var userId = catalog.UserId;
        var padelId = catalog.SportsByName["Padel"];
        var padel1Id = catalog.CourtsByKey["padel1"].Id;
        var padel2Id = catalog.CourtsByKey["padel2"].Id;

        var createRes = await _tournamentService.CreateAsync(complexId, userId, new CreateTournamentRequest(
            SportId: padelId,
            Name: "Copa Verano Pádel — Dobles Caballeros",
            Description: "Torneo por sets en marcha. Fase de grupos y semifinales resueltas; Gran Final programada para definir campeón en vivo.",
            Format: "groups_playoffs",
            StartDate: today.AddDays(-22),
            EndDate: today.AddDays(10),
            MatchDurationMinutes: 60,
            IsHomeAndAway: false,
            HasThirdPlaceMatch: false,
            GroupCount: 2,
            QualifiersPerGroup: 2,
            BestThirdPlacesCount: 0,
            PlayoffQualifiersCount: null,
            PlayoffHomeAndAway: false,
            PlayoffAdvantageMode: "penalties",
            MinPlayersPerTeam: 2,
            MaxPlayersPerTeam: 3,
            PointsWin: 3,
            PointsDraw: 0,
            PointsLoss: 0,
            SetsToWin: 2,
            YellowCardsForSuspension: 0,
            ResetYellowCardsOnPlayoffs: false,
            RegistrationFeePerTeam: 55000m,
            MatchFeePerTeam: 17000m,
            FixtureMode: "random"), ct);

        var t2 = ((Created<TournamentDetailResponse>)createRes.Result).Value!;

        (string Name, string Captain, string Phone, string[] Players)[] pairDefs =
        [
            ("Palermo Cristal", "Martín Rodríguez", "+541155000101", ["Martín Rodríguez", "Tomás Herrera"]),
            ("Doble Smash", "Joaquín Paz", "+541155000109", ["Joaquín Paz", "Lucas Pereyra"]),
            ("Bandeja Dorada", "Nicolás Castro", "+541155000111", ["Nicolás Castro", "Bruno Giménez"]),
            ("Volea y Red", "Pablo Medina", "+541155000114", ["Pablo Medina", "Federico Ruiz"]),
            ("Los Zurdos del Fondo", "Mariano Torres", "+541155000113", ["Mariano Torres", "Sebastián Rojas"]),
            ("Saque Letal", "Gonzalo Molina", "+541155000135", ["Gonzalo Molina", "Franco Acuña"]),
            ("Cañitas Pádel", "Ramiro López", "+541155000123", ["Ramiro López", "Ezequiel Luna"]),
            ("Top Spin Sur", "Lautaro Benítez", "+541155000127", ["Lautaro Benítez", "Diego Morales"])
        ];

        var teams = new List<TournamentTeamResponse>();
        var dniCounter = 42100100;
        for (var i = 0; i < pairDefs.Length; i++)
        {
            var (name, cap, phone, roster) = pairDefs[i];
            var groupId = t2.Groups[i < 4 ? 0 : 1].Id;
            var players = roster.Select((p, idx) => new CreateTournamentPlayerRequest(
                FullName: p,
                DocumentNumber: (dniCounter++).ToString(),
                Phone: idx == 0 ? phone : null,
                JerseyNumber: idx + 1,
                IsCaptain: idx == 0)).ToList();

            var tr = await _tournamentService.CreateTeamAsync(t2.Id, complexId, userId, new CreateTournamentTeamRequest(
                Name: name,
                CaptainName: cap,
                CaptainPhone: phone,
                CaptainEmail: null,
                GroupId: groupId,
                SeedNumber: i + 1,
                RegistrationFeeOverride: null,
                Notes: null,
                Players: players), ct);

            var team = ((Created<TournamentTeamResponse>)tr.Result).Value!;
            teams.Add(team);

            // 6 parejas pagaron inscripción completa, 2 con seña pendiente para mostrar saldos en Caja
            var regPaid = i < 6 ? 55000m : 30000m;
            await _tournamentService.RecordPaymentAsync(t2.Id, team.Id, complexId, userId, new RecordTournamentPaymentRequest(
                MatchId: null, ChargeConcept: "registration", PaymentType: "payment",
                PaymentMethod: "transfer", Amount: regPaid, ReceiptUrl: null, Notes: i < 6 ? "Inscripción pareja completa" : "Seña 50% inscripción"), ct);
        }

        var teamLookup = teams.ToDictionary(t => t.Id);
        var fixRes = await _tournamentService.GenerateFixtureAsync(t2.Id, complexId, userId,
            new GenerateFixtureRequest("random", AssignGroupsRandomly: false, ReplaceExistingUnplayed: false), ct);
        var fixture = ((Ok<TournamentFixtureResponse>)fixRes.Result).Value!;

        IReadOnlyList<MatchSetInput>[] setPresets =
        [
            [new(1, 6, 4, null, null), new(2, 6, 3, null, null)],
            [new(1, 4, 6, null, null), new(2, 6, 2, null, null), new(3, 7, 6, 7, 4)],
            [new(1, 6, 2, null, null), new(2, 6, 4, null, null)],
            [new(1, 3, 6, null, null), new(2, 6, 4, null, null), new(3, 6, 3, null, null)]
        ];

        var idxMatch = 0;
        foreach (var m in fixture.Matches.OrderBy(x => x.RoundNumber).ThenBy(x => x.MatchOrder))
        {
            if (m.HomeTeamId is null || m.AwayTeamId is null) continue;

            var matchDate = today.AddDays(-20 + ((m.RoundNumber - 1) * 4)); // D-20, D-16, D-12 (nunca toca D-8)
            var slotHour = 10 + (idxMatch % 4);
            await ScheduleFirstFreeSlotAsync(t2.Id, m.Id, complexId, userId, padel2Id, matchDate, slotHour, ct);

            var home = teamLookup[m.HomeTeamId.Value];
            var away = teamLookup[m.AwayTeamId.Value];
            var sets = setPresets[idxMatch % setPresets.Length];
            var events = new List<MatchEventInput>
            {
                new(home.Id, home.Players[0].Id, "point", sets.Sum(s => s.HomeGames), null, null),
                new(away.Id, away.Players[0].Id, "point", sets.Sum(s => s.AwayGames), null, null)
            };

            var recRes = await _tournamentService.RecordMatchResultAsync(t2.Id, m.Id, complexId, userId,
                new RecordMatchResultRequest(false, null, null, null, null, null, sets, events), ct);
            EnsureOk(recRes.Result, $"Grupo T2 partido {m.Id}");

            // Dejar los últimos 2 partidos de grupos impagos para mostrar deuda pendiente realista en Caja
            if (idxMatch < 10)
            {
                await RecordBothTeamMatchFeesAsync(t2.Id, m.Id, home.Id, away.Id, complexId, userId, 17000m, m.RoundLabel ?? $"Fecha {m.RoundNumber}", ct);
            }

            idxMatch++;
        }

        // Publicar Playoffs (Semis + Final)
        var koStage = t2.Stages.First(s => s.StageType == "knockout");
        var poRes = await _tournamentService.GeneratePlayoffsAsync(t2.Id, koStage.Id, complexId, userId, new GeneratePlayoffsRequest(Publish: true), ct);
        var poFixture = ((Ok<TournamentFixtureResponse>)poRes.Result).Value!;

        var semis = poFixture.Matches.Where(m => m.StageId == koStage.Id && m.RoundNumber == 1).OrderBy(m => m.MatchOrder).ToList();
        for (var i = 0; i < semis.Count; i++)
        {
            var semi = semis[i];
            await ScheduleFirstFreeSlotAsync(t2.Id, semi.Id, complexId, userId, padel1Id, today.AddDays(-4), 11 + i, ct);

            var home = teamLookup[semi.HomeTeamId!.Value];
            var away = teamLookup[semi.AwayTeamId!.Value];
            var sets = i == 0
                ? new List<MatchSetInput> { new(1, 6, 3, null, null), new(2, 6, 4, null, null) }
                : new List<MatchSetInput> { new(1, 6, 4, null, null), new(2, 4, 6, null, null), new(3, 6, 3, null, null) };

            var recSemi = await _tournamentService.RecordMatchResultAsync(t2.Id, semi.Id, complexId, userId,
                new RecordMatchResultRequest(false, null, null, null, null, null, sets, null), ct);
            EnsureOk(recSemi.Result, $"Semi T2 {i + 1}");

            await RecordBothTeamMatchFeesAsync(t2.Id, semi.Id, home.Id, away.Id, complexId, userId, 17000m, "Semifinal", ct);
        }

        // Programar la GRAN FINAL para D+2 a las 21:00 en Cancha 1 — Pádel Cristal sin cargar resultado
        // para permitir resolver y coronar campeón EN VIVO durante la exposición.
        var refreshed = ((Ok<TournamentFixtureResponse>)(await _tournamentService.GetFixtureAsync(t2.Id, complexId, ct)).Result).Value!;
        var finalMatch = refreshed.Matches.First(m => m.StageId == koStage.Id && m.RoundNumber == 2);
        await ScheduleFirstFreeSlotAsync(t2.Id, finalMatch.Id, complexId, userId, padel1Id, today.AddDays(2), 21, ct);
    }

    private async Task SeedDraftFutsalTournamentAsync(
        DemoSeedCatalogResult catalog,
        DateOnly today,
        IReadOnlyList<TournamentTeamResponse> reusableFootballTeams,
        CancellationToken ct)
    {
        var complexId = catalog.ComplexId;
        var userId = catalog.UserId;
        var futbol5Id = catalog.SportsByName["Futbol 5"];

        var createRes = await _tournamentService.CreateAsync(complexId, userId, new CreateTournamentRequest(
            SportId: futbol5Id,
            Name: "Torneo Relámpago Fútbol 5 Nocturno",
            Description: "Copa de eliminación directa con inscripción abierta. Lista para sortear el fixture en vivo.",
            Format: "knockout",
            StartDate: today.AddDays(12),
            EndDate: today.AddDays(26),
            MatchDurationMinutes: 60,
            IsHomeAndAway: false,
            HasThirdPlaceMatch: true,
            GroupCount: null,
            QualifiersPerGroup: null,
            BestThirdPlacesCount: 0,
            PlayoffQualifiersCount: null,
            PlayoffHomeAndAway: false,
            PlayoffAdvantageMode: "penalties",
            MinPlayersPerTeam: 5,
            MaxPlayersPerTeam: 10,
            PointsWin: 3,
            PointsDraw: 1,
            PointsLoss: 0,
            SetsToWin: null,
            YellowCardsForSuspension: 2,
            ResetYellowCardsOnPlayoffs: false,
            RegistrationFeePerTeam: 65000m,
            MatchFeePerTeam: 22000m,
            FixtureMode: "random"), ct);

        var t3 = ((Created<TournamentDetailResponse>)createRes.Result).Value!;

        // 1. Reutilizar 3 equipos históricos del Torneo 1 mediante MasterTeamId y sus PlayerId existentes
        for (var i = 0; i < 3; i++)
        {
            var src = reusableFootballTeams[i];
            var reusedPlayers = src.Players.Select(p => new CreateTournamentPlayerRequest(
                FullName: p.FullName,
                DocumentNumber: p.DocumentNumber,
                Phone: p.Phone,
                JerseyNumber: p.JerseyNumber,
                IsCaptain: p.IsCaptain,
                PlayerId: p.PlayerId)).ToList();

            var tr = await _tournamentService.CreateTeamAsync(t3.Id, complexId, userId, new CreateTournamentTeamRequest(
                Name: src.Name,
                CaptainName: src.CaptainName,
                CaptainPhone: src.CaptainPhone,
                CaptainEmail: src.CaptainEmail,
                GroupId: null,
                SeedNumber: i + 1,
                RegistrationFeeOverride: null,
                Notes: "Equipo histórico reinscripto desde catálogo",
                Players: reusedPlayers,
                MasterTeamId: src.MasterTeamId), ct);

            var team = ((Created<TournamentTeamResponse>)tr.Result).Value!;
            await _tournamentService.RecordPaymentAsync(t3.Id, team.Id, complexId, userId, new RecordTournamentPaymentRequest(
                null, "registration", "payment", "transfer", 65000m, null, "Inscripción equipo habitual"), ct);
        }

        // 2. Sumar 5 equipos nuevos para completar cuadro de 8 listo para sortear llaves
        (string Name, string Captain, string Phone, string[] Players)[] newTeams =
        [
            ("Palermo Chico FC", "Tomás Herrera", "+541155000107", ["Tomás Herrera", "Damián Flores", "Valentín Molina", "Alan Peralta", "Kevin Suárez"]),
            ("Colegiales City", "Sebastián Rojas", "+541155000133", ["Sebastián Rojas", "Rodrigo Castillo", "Iván Córdoba", "Ciro Ojeda", "Mauro Godoy"]),
            ("Belgrano Unido", "Lautaro Benítez", "+541155000127", ["Lautaro Benítez", "Ezequiel Ríos", "Gabriel Ibáñez", "Enzo Villalba", "Diego Paredes"]),
            ("Villa Crespo 5", "Franco Acuña", "+541155000129", ["Franco Acuña", "Leandro Cabrera", "Patricio Vega", "Marcos Luna", "Bautista Ferreyra"]),
            ("Núñez Juniors", "Bruno Giménez", "+541155000125", ["Bruno Giménez", "Julián Romero", "Hernán Aguilar", "Thiago Ledesma", "Lisandro Núñez"])
        ];

        var dniCounter = 44100100;
        for (var i = 0; i < newTeams.Length; i++)
        {
            var (name, cap, phone, roster) = newTeams[i];
            var players = roster.Select((p, idx) => new CreateTournamentPlayerRequest(
                FullName: p,
                DocumentNumber: (dniCounter++).ToString(),
                Phone: idx == 0 ? phone : null,
                JerseyNumber: idx + 1,
                IsCaptain: idx == 0)).ToList();

            var tr = await _tournamentService.CreateTeamAsync(t3.Id, complexId, userId, new CreateTournamentTeamRequest(
                Name: name,
                CaptainName: cap,
                CaptainPhone: phone,
                CaptainEmail: null,
                GroupId: null,
                SeedNumber: i + 4,
                RegistrationFeeOverride: null,
                Notes: null,
                Players: players), ct);

            var team = ((Created<TournamentTeamResponse>)tr.Result).Value!;
            var paid = i < 2 ? 65000m : 30000m;
            await _tournamentService.RecordPaymentAsync(t3.Id, team.Id, complexId, userId, new RecordTournamentPaymentRequest(
                null, "registration", "payment", "mercadopago", paid, null, i < 2 ? "Inscripción completa" : "Seña inicial"), ct);
        }
    }

    private async Task ScheduleFirstFreeSlotAsync(
        Guid tournamentId,
        Guid matchId,
        Guid complexId,
        Guid userId,
        Guid courtId,
        DateOnly date,
        int preferredHour,
        CancellationToken ct)
    {
        for (var offset = 0; offset < 12; offset++)
        {
            var hour = preferredHour + offset;
            if (hour > 22) hour = 8 + (hour - 23);

            var res = await _tournamentService.ScheduleMatchAsync(
                tournamentId,
                matchId,
                complexId,
                userId,
                new ScheduleTournamentMatchRequest(courtId, At(date, hour)),
                ct);

            if (res.Result is Ok<TournamentMatchResponse>)
            {
                return;
            }
        }

        throw new InvalidOperationException($"No se encontró franja horaria libre para programar partido {matchId} el {date}.");
    }

    private static List<MatchEventInput> BuildFootballEvents(
        TournamentTeamResponse home,
        TournamentTeamResponse away,
        int homeGoals,
        int awayGoals)
    {
        var events = new List<MatchEventInput>();
        var scorersCount = Math.Min(3, Math.Min(home.Players.Count, away.Players.Count));

        for (var g = 0; g < homeGoals; g++)
        {
            events.Add(new MatchEventInput(home.Id, home.Players[g % scorersCount].Id, "goal", 1, 6 + (g * 9), null));
        }

        for (var g = 0; g < awayGoals; g++)
        {
            events.Add(new MatchEventInput(away.Id, away.Players[g % scorersCount].Id, "goal", 1, 11 + (g * 10), null));
        }

        return events;
    }

    private async Task RecordBothTeamMatchFeesAsync(
        Guid tournamentId,
        Guid matchId,
        Guid homeTeamId,
        Guid awayTeamId,
        Guid complexId,
        Guid userId,
        decimal fee,
        string label,
        CancellationToken ct)
    {
        await _tournamentService.RecordPaymentAsync(tournamentId, homeTeamId, complexId, userId,
            new RecordTournamentPaymentRequest(matchId, "match_fee", "payment", "cash", fee, null, $"Cancha {label}"), ct);
        await _tournamentService.RecordPaymentAsync(tournamentId, awayTeamId, complexId, userId,
            new RecordTournamentPaymentRequest(matchId, "match_fee", "payment", "transfer", fee, null, $"Cancha {label}"), ct);
    }

    private static void EnsureOk(Microsoft.AspNetCore.Http.IResult result, string context)
    {
        if (result is not Ok<TournamentMatchResponse>)
        {
            throw new InvalidOperationException($"Fallo al registrar resultado en '{context}': {result}");
        }
    }
}
