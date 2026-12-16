# Stack Tecnológico de MultiSport

Documento de referencia sobre el ecosistema de tecnologías, versiones activas en el repositorio y división de responsabilidades entre capas.

---

## 1. Backend (`backend/MultiSport.Api`)

| Categoría | Tecnología / Paquete | Versión | Propósito Principal |
| :--- | :--- | :--- | :--- |
| **Runtime y Framework** | .NET 8 / ASP.NET Core Minimal APIs | `net8.0` | API REST prefijada en `/api/v1` bajo Vertical Slice Architecture |
| **Micro-ORM** | Dapper | `2.1.35` | Mapeo SQL explícito (`CommandDefinition`, `MatchNamesWithUnderscores = true`) sin tracking pesado |
| **Driver PostgreSQL** | Npgsql | `8.0.4` | Conectividad asíncrona, transacciones ACID y manejo de `PostgresException` |
| **Validación** | FluentValidation + DI Extensions | `11.9.2` | Validación declarativa de contratos `record` antes de invocar servicios |
| **Autenticación JWT** | Microsoft.AspNetCore.Authentication.JwtBearer | `8.0.8` | Validación HMAC-SHA256 estricta (`ClockSkew = TimeSpan.Zero`) |
| **Hashing de Claves** | BCrypt.Net-Next | `4.0.3` | Hashing `EnhancedHashPassword` / `EnhancedVerify` con `workFactor: 12` |
| **Logging Estructurado** | Serilog.AspNetCore + Console Sink | `8.0.2` / `6.0.0` | Logs con plantillas semánticas y enriquecimiento `CorrelationId` |
| **OpenAPI / Swagger** | Swashbuckle.AspNetCore + OpenApi | `6.7.3` / `8.0.8` | Especificación v1 y UI interactiva en entorno `Development` |
| **Manejo de Errores** | `IExceptionHandler` (`GlobalExceptionHandler`) | Nativo .NET 8 | Mapeo centralizado de excepciones a RFC 7807 `ProblemDetails` |
| **Rate Limiting** | `Microsoft.AspNetCore.RateLimiting` | Nativo .NET 8 | Política `auth-rate-limit` (Sliding Window por IP en endpoints sensibles) |

---

## 2. Migraciones y Pruebas (`MultiSport.Database.Migrations` y `MultiSport.Tests`)

| Proyecto | Tecnología / Paquete | Versión | Propósito |
| :--- | :--- | :--- | :--- |
| **Migraciones SQL** | FluentMigrator + Runner.Postgres | `6.2.0` | Versionado secuencial por tabla (`[Migration(YYYYMMDDHHMM)]`) con `Up()` y `Down()` |
| **Pruebas** | xUnit + xunit.runner.visualstudio | `2.9.2` / `2.8.2` | Pruebas unitarias de motores puros e integración real contra PostgreSQL |
| **Test SDK** | Microsoft.NET.Test.Sdk | `17.11.1` | Descubrimiento y ejecución vía `dotnet test` |

---

## 3. Base de Datos (`PostgreSQL 16`)

| Elemento | Implementación | Uso en el Sistema |
| :--- | :--- | :--- |
| **Motor** | PostgreSQL (`postgres:16-alpine`) | Persistencia relacional transaccional |
| **Extensión `btree_gist`** | Habilitada en bootstrap Docker y migración `202610011601` | Soporte para `EXCLUDE USING GIST` (`exc_bookings_no_overlap`) sobre `court_id` + `TSTZRANGE` |
| **Extensión `unaccent`** | Función `immutable_unaccent` (`202612141101`) | Unicidad e indexación de deportes insensible a tildes y mayúsculas |
| **Zonas horarias** | `TIMESTAMPTZ` normalizado a UTC + `ComplexTimeHelper` (`UTC-3`) | Almacenamiento UTC universal con cálculos diarios en hora local de Argentina |

---

## 4. Frontend (`frontend/`)

| Categoría | Tecnología / Paquete | Versión | Propósito Principal |
| :--- | :--- | :--- | :--- |
| **UI Core** | React + React DOM | `^19.2.8` | Renderizado declarativo de SPA administrativa y landing pública |
| **Bundler** | Vite + `@vitejs/plugin-react` | `^8.3.0` / `^6.1.1` | Servidor HMR en puerto `5173` con proxy `/api` y build optimizado |
| **Lenguaje** | TypeScript | `~6.0.2` | Tipado estricto sincronizado con los DTOs C# (prohibido `any`) |
| **Estado de Servidor** | TanStack Query (`@tanstack/react-query`) | `^5.104.0` | Cacheo reactivo, mutaciones e invalidación de queries |
| **Cliente HTTP** | Axios | `^1.20.0` | Instancia única en `src/lib/axios.ts` con Bearer en memoria y cola de silent refresh |
| **Enrutamiento** | React Router DOM | `^7.18.4` | Rutas públicas, rutas protegidas (`ProtectedRoute`) y pestañas por query params |
| **Estilos** | Tailwind CSS + tailwind-merge + clsx | `^3.4.19` / `^3.7.0` / `^2.1.1` | Diseño utilitario con tokens de marca (`brand.sport: #258653`) |
| **Gráficos** | Recharts | `^3.11.3` | Visualizaciones financieras y de demanda en el módulo de Estadísticas |
| **Animaciones e Iconos** | Framer Motion + Lucide React | `^13.4.4` / `^1.48.0` | Transiciones discretas e iconografía única en reemplazo total de emojis |
| **Notificaciones y Fechas** | Sonner + date-fns | `^2.0.8` / `^4.4.0` | Toasts consistentes y manipulación de fechas |
| **Linter** | Oxlint | `^1.81.0` | Análisis estático rápido ejecutado en CI |

---

## 5. División de Responsabilidades entre Capas

```mermaid
flowchart TB
    FE["Frontend (React + TanStack Query)\nValidacion UX inmediata, estados optimistas/cache, accesibilidad movil >= 44px"] --> API["Backend (.NET 8 Minimal API + FluentValidation)\nReglas de dominio, autorizacion por complex_id, calculo tarifario/fixture, transacciones"]
    API --> DB["PostgreSQL 16\nIntegridad referencial FK, exclusion GiST anti-solapamiento, unicidad e inmutabilidad"]
```
