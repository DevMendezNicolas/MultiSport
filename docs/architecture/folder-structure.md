# Estructura de Carpetas del Monorepo

Anatomía actual del repositorio **MultiSport**, alineada con **Vertical Slice Architecture** en backend y **Feature-Driven Structure** en frontend.

---

## 1. Vista General de Raíz

```text
MultiSport/
├── .github/
│   ├── pull_request_template.md     # Plantilla obligatoria de PRs (en español)
│   └── workflows/ci.yml             # Pipeline CI (.NET Build/Test + TS typecheck + Oxlint)
├── backend/
│   ├── MultiSport.sln
│   ├── MultiSport.Api/              # Host Web Minimal APIs (.NET 8)
│   ├── MultiSport.Database.Migrations/ # Ensamblado FluentMigrator desacoplado
│   └── MultiSport.Tests/            # Suite xUnit unitaria y de integración PostgreSQL
├── docker/
│   ├── pgadmin/servers.json         # Preconfiguración de conexión local pgAdmin
│   └── postgres/init/01-init.sql    # Bootstrap de btree_gist y rol multisport_app
├── docs/
│   ├── README.md                    # Índice maestro
│   ├── architecture/                # Documentación transversal de sistema
│   ├── adr/                         # Decisiones arquitectónicas (ADRs)
│   ├── features/                    # Flujos técnicos y de actividad por módulo
│   └── *.md                         # Convenciones, diccionario de datos y seguridad
├── frontend/
│   ├── public/                      # Favicons e iconos estáticos
│   └── src/                         # Código fuente SPA React + TypeScript
├── reports/                         # Entregables e informes puntuales por módulo (ej: canchas/)
├── AGENTS.md                        # Reglas vinculantes para agentes de IA
├── CONTRIBUTING.md                  # Flujo GitFlow, commits y revisión
├── docker-compose.yml               # Postgres 16 + pgAdmin
└── README.md                        # Visión general del producto
```

---

## 2. Estructura del Backend (`backend/`)

### 2.1 `MultiSport.Api/`

```text
backend/MultiSport.Api/
├── Common/
│   ├── ComplexTimeHelper.cs         # Conversión UTC <-> Hora local complejo (UTC-3) y cortes de día
│   ├── CorrelationIdMiddleware.cs   # Propagación de X-Correlation-Id a headers y Serilog LogContext
│   ├── DapperTypeHandlers.cs        # Soporte Dapper para TimeOnly y DateOnly
│   ├── GlobalExceptionHandler.cs    # IExceptionHandler -> RFC 7807 ProblemDetails (23P01, 23505, etc.)
│   ├── IDbConnectionFactory.cs      # Abstracción de factoría de conexiones
│   ├── NpgsqlConnectionFactory.cs   # Implementación PostgreSQL (NpgsqlConnection)
│   ├── SecurityHeadersMiddleware.cs # Headers OWASP (nosniff, DENY, Referrer-Policy, CSP)
│   └── TimeOnlyJsonConverter.cs     # Serialización flexible HH:mm / HH:mm:ss
├── Features/                        # Vertical Slices aislados por dominio
│   ├── Auth/
│   ├── Bookings/
│   ├── Complexes/
│   ├── Coupons/
│   ├── Courts/
│   ├── Customers/
│   ├── Events/
│   ├── Sports/
│   ├── Statistics/
│   ├── System/
│   └── Tournaments/
└── Program.cs                       # Composición DI, JWT, CORS, Rate Limiter, Swagger y mapeo /api/v1
```

Cada feature de negocio dentro de `Features/<Domain>/` mantiene aislamiento estricto de responsabilidades:
- `Endpoints/`: Definición de rutas `MapGroup`, validación con `IValidator<T>` y `TypedResults`.
- `Services/`: Interfaz `IService` + orquestación de reglas de negocio (nunca acceden directo a SQL).
- `Repositories/`: Interfaz `IRepository` + consultas SQL parametrizadas con `CommandDefinition`.
- `Models/Entities/` y `Models/Dtos/`: Entidades de dominio y contratos inmutables `record`.
- `Validators/` (cuando no están junto al DTO): Validadores FluentValidation.

### 2.2 `MultiSport.Database.Migrations/`

```text
backend/MultiSport.Database.Migrations/
├── MigrationAssemblyMarker.cs
├── MigrationExtensions.cs           # AddDatabaseMigrations() y ApplyDatabaseMigrations()
└── Features/
    ├── Auth/                        # users, refresh_tokens, password_reset_tokens, email_verification_tokens
    ├── Bookings/                    # bookings, recurring_booking_rules, payments, índices GiST/grupo
    ├── Complexes/                   # complexes, complex_schedules, extensiones iniciales
    ├── Coupons/                     # coupons, coupon_sports, coupon_customers, coupon_redemptions
    ├── Courts/                      # courts, courts_sports, court_pricing_rules, court_blocks
    ├── Customers/                   # customers e índices de métricas
    ├── Events/                      # events, event_courts, event_payments
    ├── Sports/                      # sports, complex_sports, función immutable_unaccent y seeds
    └── Tournaments/                 # tournaments, stages, groups, teams, players, matches, sets, events, suspensions, payments
```

### 2.3 `MultiSport.Tests/`

Organizado espejando los dominios del backend (`Auth/`, `Bookings/`, `Coupons/`, `Courts/`, `Customers/`, `Events/`, `Sports/`, `Statistics/`, `Tournaments/`) más `Infrastructure/PostgresTestFixture.cs` para levantar/migrar y limpiar datos aislados por complejo en PostgreSQL.

---

## 3. Estructura del Frontend (`frontend/src/`)

```text
frontend/src/
├── assets/                          # Recursos estáticos compilados por Vite (logos, fotos de canchas, stickers)
├── components/
│   ├── layout/
│   │   ├── AdminLayout.tsx          # Shell administrativo (header, sidebar colapsable, drawer móvil)
│   │   └── ProtectedRoute.tsx       # Guard de autenticación + renovación proactiva de token
│   └── ui/                          # Primitivas reutilizables (button, numeric-input, sheet, skeleton)
├── features/                        # Módulos feature-driven independientes
│   ├── admin/                       # Panel principal post-login (DashboardOverview)
│   ├── auth/                        # Login, registro, verificación email, onboarding y cambio de clave
│   ├── bookings/                    # Agenda diaria, cotizador, sheets de reserva/detalle y tandas
│   ├── complex/                     # Configuración institucional, CBU/Alias, horarios y seguridad
│   ├── coupons/                     # Administración de cupones vigentes/históricos y baja operativa
│   ├── courts/                      # CRUD de canchas, tarifas por deporte/horario, bloqueos e imágenes
│   ├── customers/                   # Directorio de clientes y vista histórica detallada
│   ├── events/                      # Eventos sociales/corporativos multi-cancha y caja
│   ├── landing/                     # Landing pública editorial, agenda demo y solicitud de demo
│   ├── legal/                       # Páginas legales públicas (/terminos y /privacidad)
│   ├── sports/                      # Gestión híbrida de deportes habilitados por complejo
│   ├── statistics/                  # Tablero estadístico, heatmap horario y conciliación financiera
│   └── tournaments/                 # Creación wizard, equipos, fixture, llaves, suspensiones y caja
├── lib/
│   ├── axios.ts                     # Cliente HTTP único con interceptores JWT + refresh queue
│   ├── queryClient.ts               # Instancia global de TanStack QueryClient
│   └── utils.ts                     # Utilidad cn() (clsx + tailwind-merge)
├── App.tsx                          # Enrutamiento público y protegido bajo AuthProvider y QueryClientProvider
└── main.tsx                         # Punto de entrada React
```
