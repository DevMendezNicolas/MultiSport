# Torneos, Fixtures, Agendamiento, Tablas y Suspensiones (`Tournaments`)

## 1. Propósito, Actores y Alcance

- **Objetivo funcional:** Gestionar múltiples torneos en paralelo por complejo en formatos **Liga**, **Playoffs (Copa)** o **Liga + Playoffs (Grupos + Eliminatorias)**, cubriendo inscripción y reutilización de equipos/jugadores maestros, sorteo o armado manual de fixture, agendamiento en canchas compatibles sin solapamiento, carga de resultados por set/evento, cálculo de posiciones, control automático de suspensiones y caja del torneo.
- **Actores:** Administrador u organizador del complejo (`complex_admin`).
- **Aislamiento multi-tenant:** Torneos, catálogos maestros (`teams`, `players`), partidos y pagos pertenecen al `complex_id`.

---

## 2. Diagrama de Flujo y Actividad

```mermaid
flowchart TD
    CRT["CreateTournamentPage (/admin/tournaments/new)\nIdentidad -> Formato -> Reglas -> Cupos y Tarifas"] -->|"POST /api/v1/tournaments"| DET["TournamentDetailPage (/admin/tournaments/:id)"]
    DET -->|"Equipos"| TEAMS["TeamsTab + TeamRosterSheet\nAlta nueva o reutilización catalog teams/players"]
    DET -->|"Fixture"| FIX["FixtureTab\nSorteo algorítmico (FixtureGeneratorEngine) o ManualMatchSheet"]
    FIX -->|"Agendar partido / ronda"| SCH["ScheduleMatchSheet / BatchScheduleRoundSheet\nValida cancha compatible y GiST en bookings"]
    SCH -->|"Cargar resultado"| RES["RecordMatchResultSheet\nActualiza marcador, sets, eventos y SuspensionEngine"]
    RES -->|"Recalcula"| ST["StandingsAndBracketTab (StandingsCalculator)\n+ StatsAndSuspensionsTab + GeneratePlayoffs"]
    DET -->|"Caja"| CASH["TournamentCashTab + TournamentPaymentSheet\nInscripciones y derechos de partido (tournament_payments)"]
```

---

## 3. Flujo Frontend ↔ Backend

### Frontend (`frontend/src/features/tournaments/`)
- **Rutas dedicadas:**
  - `/admin/tournaments` → `TournamentsListPage.tsx` (buscador, filtros por deporte y estado, resumen de equipos y avance de partidos).
  - `/admin/tournaments/new` → `CreateTournamentPage.tsx` (wizard de 4 pasos).
  - `/admin/tournaments/:id` → `TournamentDetailPage.tsx` (pestañas: Equipos, Fixture, Tablas y Llaves, Estadísticas/Sanciones, Caja, Configuración).
- **Sheets operativos:** `TeamRosterSheet`, `ManualMatchSheet`, `ScheduleMatchSheet`, `BatchScheduleRoundSheet`, `RecordMatchResultSheet`, `PublishPlayoffsSheet`, `TournamentPaymentSheet`.
- **Hooks y API:** `tournamentsApi.ts`, `useTournaments.ts`, `utils/tournamentLabels.ts`.

### Endpoints API (`/api/v1/tournaments`)

| Grupo Funcional | Endpoints Principales |
| :--- | :--- |
| **Torneos** | `GET /`, `GET /{id}`, `POST /`, `PUT /{id}`, `POST /{id}/cancel` |
| **Equipos y Catálogo Maestro** | `GET /{id}/teams`, `GET /{id}/reusable-teams`, `GET /catalog/teams/{masterTeamId}`, `GET /catalog/players/lookup`, `POST /{id}/teams`, `PUT /{id}/teams/{teamId}`, `POST /{id}/teams/{teamId}/replace`, `POST /{id}/teams/{teamId}/withdraw` |
| **Fixture y Playoffs** | `GET /{id}/fixture`, `POST /{id}/fixture/generate`, `POST /{id}/fixture/manual-matches`, `DELETE /{id}/fixture/manual-matches/{matchId}`, `GET /{id}/stages/{stageId}/playoffs-preview`, `POST /{id}/stages/{stageId}/generate-playoffs` |
| **Agenda y Resultados** | `GET /{id}/compatible-courts`, `POST /{id}/matches/{matchId}/schedule`, `POST /{id}/stages/{stageId}/rounds/{roundNumber}/schedule-batch`, `POST /{id}/matches/{matchId}/unschedule`, `POST /{id}/matches/{matchId}/result` |
| **Tablas, Sanciones y Caja** | `GET /{id}/standings`, `GET /{id}/stats`, `PUT /{id}/suspensions/{suspensionId}`, `GET /{id}/payments`, `POST /{id}/teams/{teamId}/payments` |

---

## 4. Persistencia, Tablas y Restricciones (PostgreSQL)

- **Tablas del torneo:** `tournaments`, `tournament_stages`, `tournament_groups`, `tournament_teams`, `tournament_players`, `tournament_matches`, `tournament_match_sets`, `tournament_match_events`, `tournament_suspensions`, `tournament_payments`.
- **Catálogo maestro reutilizable:** `teams`, `players`, `team_players` (vinculados mediante `master_team_id` y `player_id` en los equipos/jugadores del torneo).
- **Vínculo con agenda:** `bookings.tournament_match_id` sincroniza cada partido programado dentro del esquema GiST anti-solapamiento.
- **Migraciones (`MultiSport.Database.Migrations/Features/Tournaments/`):**
  - `202612091501` a `202612091512` (esquema completo de torneos, etapas, grupos, partidos, sets, eventos, sanciones, pagos y FK a `bookings`).
  - `202612111601` a `202612111607` (catálogo maestro `teams`, `players`, `team_players` y backfill).
  - `202612142103_AddCreatedAtIndexOnTournamentPayments.cs`.

---

## 5. Reglas de Negocio e Invariantes Críticos

- **Compatibilidad deportiva y sin solapamientos:** Un partido solo puede agendarse en una cancha que tenga habilitado el `sport_id` del torneo (`compatible-courts`), creando su reserva en `bookings` sujeta a `exc_bookings_no_overlap`.
- **Motores de dominio dedicados:**
  - `FixtureGeneratorEngine`: algoritmos Round-Robin (ida o ida/vuelta) y llaves eliminatorias con byes automáticos.
  - `StandingsCalculator`: cómputo de puntos, diferencia de gol/sets, criterios de desempate según disciplina y clasificación a playoffs.
  - `SuspensionEngine`: acumulación de tarjetas/rojas directas con cumplimiento por fechas o edición manual de sanción.
- **Reemplazo y baja de equipos:** Permite dar de baja (`withdraw`) o reemplazar (`replace`) un equipo sin destruir partidos históricos ya disputados.

---

## 6. Manejo de Errores y Cobertura de Pruebas

- `400 Bad Request`: formato/reglas inválidas, cantidad de jugadores fuera de rango o resultado inconsistente con las reglas de puntuación del deporte.
- `409 Conflict`: choque horario al agendar partido (`23P01`), equipo duplicado o estado del torneo incompatible con la operación.
- **Pruebas:** [FixtureGeneratorEngineTests.cs](../../backend/MultiSport.Tests/Tournaments/FixtureGeneratorEngineTests.cs), [MatchSchedulingValidationTests.cs](../../backend/MultiSport.Tests/Tournaments/MatchSchedulingValidationTests.cs), [SportStatisticsRulesTests.cs](../../backend/MultiSport.Tests/Tournaments/SportStatisticsRulesTests.cs), [StandingsCalculatorTests.cs](../../backend/MultiSport.Tests/Tournaments/StandingsCalculatorTests.cs), [SuspensionEngineTests.cs](../../backend/MultiSport.Tests/Tournaments/SuspensionEngineTests.cs), [TeamAndPlayerReuseTests.cs](../../backend/MultiSport.Tests/Tournaments/TeamAndPlayerReuseTests.cs).
