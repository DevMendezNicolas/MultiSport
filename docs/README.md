# Documentación Técnica de MultiSport

Índice maestro de la arquitectura, convenciones de ingeniería, decisiones arquitectónicas y flujos técnicos por módulo funcional de **MultiSport**.

---

## Mapa de Lectura Recomendado

| Perfil / Necesidad | Punto de Entrada | Documentos Clave |
| :--- | :--- | :--- |
| **Nuevo desarrollador (onboarding)** | Stack y estructura | [Stack Tecnológico](architecture/tech-stack.md), [Estructura de Carpetas](architecture/folder-structure.md), [Ciclo de Petición](architecture/request-lifecycle-and-patterns.md) |
| **Desarrollo Backend (.NET 8 + SQL)** | Convenciones y modelo | [Backend Conventions](BACKEND_CONVENTIONS.md), [Database Conventions](DATABASE_CONVENTIONS.md), [Data Dictionary](DATA_DICTIONARY.md) |
| **Desarrollo Frontend (React + TS)** | Convenciones UI/UX | [Frontend Conventions](FRONTEND_CONVENTIONS.md), [Ciclo de Petición](architecture/request-lifecycle-and-patterns.md) |
| **Seguridad y Secretos** | Políticas y flujo Auth | [Arquitectura de Seguridad](architecture/security-architecture.md), [Security Policies](SECURITY_POLICIES.md), [Security & Secrets](SECURITY_AND_SECRETS.md) |
| **Infraestructura y CI/CD** | Entorno y pipeline | [Infraestructura y CI](architecture/infrastructure-and-ci.md), [Testing Strategy](TESTING_STRATEGY.md) |
| **Comprender un módulo funcional** | Flujos por feature | [Índice de Features](#documentacion-por-feature-docsfeatures) |

---

## Convenciones y Estándares Normativos (`docs/`)

Documentos de cumplimiento obligatorio referenciados por [AGENTS.md](../AGENTS.md) y [CONTRIBUTING.md](../CONTRIBUTING.md):

- [BACKEND_CONVENTIONS.md](BACKEND_CONVENTIONS.md) — Vertical Slice Architecture, Dapper, FluentValidation, DTOs `record` y `TypedResults`.
- [FRONTEND_CONVENTIONS.md](FRONTEND_CONVENTIONS.md) — Feature-Driven Structure, TanStack Query, Zero-Popup Policy, Fitts's Law y tokens visuales.
- [DATABASE_CONVENTIONS.md](DATABASE_CONVENTIONS.md) — Nomenclatura `snake_case`, restricciones nominales, UTC `TIMESTAMPTZ` y FluentMigrator.
- [DATA_DICTIONARY.md](DATA_DICTIONARY.md) — Diccionario campo por campo de entidades y relaciones en PostgreSQL.
- [SECURITY_POLICIES.md](SECURITY_POLICIES.md) — Hashing BCrypt/Argon2id, JWT, rotación de cookies y endurecimiento HTTP.
- [SECURITY_AND_SECRETS.md](SECURITY_AND_SECRETS.md) — Gestión de variables de entorno, `dotnet user-secrets` y prevención de filtraciones.
- [TESTING_STRATEGY.md](TESTING_STRATEGY.md) — Estrategia de pruebas unitarias y de integración con PostgreSQL real.

---

## Arquitectura Transversal (`docs/architecture/`)

- [tech-stack.md](architecture/tech-stack.md) — Ecosistema tecnológico, versiones de paquetes y responsabilidades por capa.
- [folder-structure.md](architecture/folder-structure.md) — Anatomía completa del monorepo (`backend/`, `frontend/`, `docker/`, `docs/`, `reports/`).
- [infrastructure-and-ci.md](architecture/infrastructure-and-ci.md) — Docker Compose, rol de mínimo privilegio `multisport_app`, migraciones, background services y pipeline CI en GitHub Actions.
- [security-architecture.md](architecture/security-architecture.md) — Flujo de autenticación JWT + refresh tokens HttpOnly, control de inactividad, rate limiting, CORS y multi-tenancy por `complex_id`.
- [request-lifecycle-and-patterns.md](architecture/request-lifecycle-and-patterns.md) — Recorrido técnico completo de un request desde React/Axios hasta PostgreSQL y `GlobalExceptionHandler`.

---

## Decisiones Arquitectónicas (`docs/adr/`)

- [0001-vertical-slice-y-dapper.md](adr/0001-vertical-slice-y-dapper.md) — Adopción de Vertical Slice Architecture y Dapper explícito sin EF Core ni AutoMapper.
- [0002-gist-exclusion-constraints-solapamiento.md](adr/0002-gist-exclusion-constraints-solapamiento.md) — Prevención atómica de solapamientos horarios mediante PostgreSQL `EXCLUDE USING GIST`.
- [0003-modelo-financiero-canonico-inmutable.md](adr/0003-modelo-financiero-canonico-inmutable.md) — Tablas de pago *append-only* sin borrado y conciliación unificada entre turnos, eventos y torneos.

---

## Documentación por Feature (`docs/features/`)

Cada documento describe el flujo de información, diagrama de actividad/secuencia, contratos Frontend-Backend, tablas involucradas, reglas de negocio y pruebas automáticas.

- [Plantilla estándar para nuevas features](features/_template.md)

| Módulo | Documento | Backend Slice | Frontend Feature |
| :--- | :--- | :--- | :--- |
| **Autenticación y Seguridad** | [auth.md](features/auth.md) | `Features/Auth` | `features/auth` |
| **Complejo y Panel Principal** | [complexes.md](features/complexes.md) | `Features/Complexes` | `features/complex`, `features/admin` |
| **Canchas, Tarifas y Bloqueos** | [courts.md](features/courts.md) | `Features/Courts` | `features/courts` |
| **Deportes por Complejo** | [sports.md](features/sports.md) | `Features/Sports` | `features/sports` |
| **Turnos, Agenda y Tandas** | [bookings.md](features/bookings.md) | `Features/Bookings` | `features/bookings` |
| **Clientes y Métricas** | [customers.md](features/customers.md) | `Features/Customers` | `features/customers` |
| **Cupones de Descuento** | [coupons.md](features/coupons.md) | `Features/Coupons` | `features/coupons` |
| **Eventos y Cumpleaños** | [events.md](features/events.md) | `Features/Events` | `features/events` |
| **Torneos y Fixtures** | [tournaments.md](features/tournaments.md) | `Features/Tournaments` | `features/tournaments` |
| **Estadísticas y Conciliación** | [statistics.md](features/statistics.md) | `Features/Statistics` | `features/statistics` |
| **Landing, Sistema y Legal** | [landing-and-legal.md](features/landing-and-legal.md) | `Features/System` | `features/landing`, `features/legal` |

---

## Reglas de Mantenimiento de Documentación

1. **Solo Markdown vivo en `docs/`:** Nunca almacenar archivos `.pdf`, `.html` ni reportes puntuales de hitos dentro de `docs/` (pertenecen a `reports/<modulo>/`).
2. **Al agregar o modificar una feature:** Actualizar su documento en `docs/features/<modulo>.md` reflejando nuevos endpoints, tablas, migraciones o cambios de flujo.
3. **Al tomar una decisión estructural difícil de revertir:** Registrar un nuevo ADR correlativo en `docs/adr/` siguiendo el formato `NNNN-slug.md`.
