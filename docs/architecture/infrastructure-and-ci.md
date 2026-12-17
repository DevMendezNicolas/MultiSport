# Infraestructura, Migraciones y CI/CD

Documento técnico de despliegue local, configuración de base de datos, procesos en segundo plano e integración continua.

---

## 1. Entorno Local y Contenedores (`docker-compose.yml`)

El entorno de datos corre mediante Docker Compose sobre la red puente `multisport-network`:

| Servicio | Contenedor | Imagen | Puerto Host → Contenedor | Propósito |
| :--- | :--- | :--- | :--- | :--- |
| `postgres` | `multisport-postgres` | `postgres:16-alpine` | `5432 → 5432` | Base de datos principal (`multisport_dev`) con healthcheck `pg_isready` cada 5s |
| `pgadmin` | `multisport-pgadmin` | `dpage/pgadmin4:latest` | `5050 → 80` | Consola web preconfigurada vía `docker/pgadmin/servers.json` |

### Bootstrap Inicial de PostgreSQL (`docker/postgres/init/01-init.sql`)
Al inicializar un volumen vacío (`postgres_data`), PostgreSQL ejecuta automáticamente `01-init.sql`:
1. Habilita la extensión `btree_gist` requerida para restricciones de exclusión temporal.
2. Crea el rol operativo de mínimo privilegio `multisport_app`.
3. Otorga únicamente permisos DML (`SELECT`, `INSERT`, `UPDATE`, `DELETE`) sobre tablas y secuencias futuras mediante `ALTER DEFAULT PRIVILEGES`, bloqueando comandos DDL destructivos (`ALTER TABLE`, `DROP TABLE`) en tiempo de ejecución.

---

## 2. Ciclo de Migraciones (`FluentMigrator`)

Las migraciones viven desacopladas en el ensamblado `MultiSport.Database.Migrations`:
- **Registro en DI:** `builder.Services.AddDatabaseMigrations(connectionString)` escanea `MigrationAssemblyMarker`.
- **Ejecución en Desarrollo:** `Program.cs` invoca `app.Services.ApplyDatabaseMigrations()` automáticamente al iniciar cuando `app.Environment.IsDevelopment()` es verdadero.
- **Ejecución en Pruebas:** `PostgresTestEnvironment.EnsureInitializedAndMigrated()` aplica `MigrateUp()` una sola vez por proceso (protegido con `lock`) antes de ejecutar la suite de integración.
- **Reglas operativas:** Una tabla o modificación puntual por archivo, atributo `[Migration(YYYYMMDDHHMM)]` estrictamente incremental y método `Down()` obligatorio.

---

## 3. Configuración, Secretos y Variables de Entorno

MultiSport valida en el arranque (`Program.cs`) que no existan placeholders inseguros antes de levantar el servidor:
- `ConnectionStrings:DefaultConnection`: rechaza valores vacíos o que contengan `REPLACE_WITH_`.
- `Jwt:Secret`: exige un secreto no placeholder con **al menos 32 bytes (256 bits)** de longitud UTF-8.
- `Cors:AllowedOrigins`: lista blanca explícita (por defecto `["http://localhost:5173", "https://app.multisport.com"]`).
- **Frontend:** `VITE_API_URL` (por defecto `/api/v1`; en desarrollo Vite proxea `/api` hacia `http://localhost:5000` según `frontend/vite.config.ts`).
- **Tests de Integración:** `MULTISPORT_TEST_CONNECTION` permite sobrescribir la cadena de conexión de `PostgresTestFixture.cs` (útil para apuntar al puerto `5432` local o a una instancia aislada en CI).

### Seeder Demo Idempotente para Demostraciones (`--seed-demo` / `--reset-demo`)
En entorno `Development`, `MultiSport.Api` expone dos flags de línea de comandos ejecutables sin levantar el servidor web (`DemoSeedRunner`):
- `dotnet run --project backend/MultiSport.Api -- --seed-demo`: aplica migraciones pendientes y siembra el complejo demo *"Complejo Deportivo El Predio"* (`demo@elpredio.com` / `DemoElPredio2026!`) con 2 meses continuos de operación realista (6 canchas, 1 deporte propio + 1 base deshabilitado, 42 clientes, 8 cupones en todos los estados, turnos comunes y tandas semanales de 4/8/12 semanas con cierre `4/4` en el día, 5 eventos multi-cancha y 3 torneos en paralelo). Es **100% idempotente**: si la cuenta ya existe, finaliza sin duplicar datos.
- `dotnet run --project backend/MultiSport.Api -- --reset-demo`: elimina de forma segura **únicamente** el complejo asociado a `demo@elpredio.com` (preservando cualquier otro complejo de la base) y reconstruye el escenario desde cero.
- Ambos comandos están bloqueados explícitamente cuando `IHostEnvironment.IsDevelopment()` es `false`.

---

## 4. Procesos en Segundo Plano y Salud Operativa

| Componente | Tipo | Comportamiento |
| :--- | :--- | :--- |
| **`/health`** | Health Check HTTP | Verifica disponibilidad básica del host ASP.NET Core |
| **`GET /api/v1/system/info`** | Endpoint de sistema | Expone nombre de aplicación, versión (`1.0.0`), entorno y `TimestampUtc` |
| **`EventCompletionBackgroundService`** | `IHostedService` | Servicio alojado en segundo plano que transiciona automáticamente eventos finalizados (`confirmed -> completed`) cuando vence su rango horario sin interferir con eventos cancelados |

---

## 5. Pipeline de Integración Continua (`.github/workflows/ci.yml`)

El workflow **Continuous Integration** se dispara en cada `pull_request` hacia `develop` o `main` y en cada `push` a `develop`, ejecutando dos jobs paralelos en `ubuntu-latest`:

```mermaid
flowchart LR
    PR["Pull Request -> develop / main"] --> BE["Job Backend (.NET 8.0.x + Service postgres:16-alpine)\ndotnet restore -> build Release -> unit & integration tests"]
    PR --> FE["Job Frontend (Node 20)\nnpm ci -> npm run typecheck -> npm run lint"]
```

- **Servicio PostgreSQL en CI (`backend`):** El job levanta un contenedor efímero `postgres:16-alpine` (`multisport_dev`, puerto `5433 -> 5432`) con healthcheck `pg_isready` antes de iniciar los pasos. El paso `Run Unit & Integration Tests` inyecta `MULTISPORT_TEST_CONNECTION` apuntando a `127.0.0.1:5433`, aplicando automáticamente todas las migraciones `FluentMigrator` (incluidas `uuid-ossp`, `btree_gist` y `unaccent`) para validar tanto los tests unitarios como los de integración reales.
- En `backend` y `frontend` las advertencias de compilación en `Release` (`TreatWarningsAsErrors`) y errores de tipos/linter bloquean el merge del PR.
- Para convenciones de ramas (`feature/*`, `bugfix/*`, `hotfix/*`) y commits en español, consultar [CONTRIBUTING.md](../../CONTRIBUTING.md).
