# Ciclo de Petición y Patrones Transversales

Recorrido técnico estándar de cualquier operación desde la interfaz React hasta PostgreSQL y reglas de implementación transversales en todo el sistema.

---

## 1. Flujo Extremo a Extremo de una Petición

```mermaid
flowchart LR
    C["Componente / Página React"] -->|"useQuery / useMutation"| API["Cliente Feature (*Api.ts)"]
    API -->|"api.get/post/put/delete"| AX["Axios (src/lib/axios.ts)\nBearer JWT + Silent Refresh"]
    AX -->|"HTTP /api/v1/..."| MW1["CorrelationIdMiddleware\n+ SecurityHeadersMiddleware"]
    MW1 --> MW2["UseExceptionHandler\n+ SerilogRequestLogging"]
    MW2 --> MW3["UseCors + UseRateLimiter"]
    MW3 --> AUTH["UseAuthentication + UseAuthorization"]
    AUTH --> EP["Minimal API Endpoint\n(Extrae complex_id / sub del JWT)"]
    EP -->|"IValidator.ValidateAsync"| VAL{"Valido?"}
    VAL -->|"No"| VERR["400 ValidationProblem"]
    VAL -->|"Si"| SVC["IService (Lógica de negocio)"]
    SVC -->|"IRepository"| REP["Dapper CommandDefinition\n(SQL parametrizado)"]
    REP --> DB[("PostgreSQL 16")]
    DB -->|"PostgresException 23P01 / 23505"| EX["GlobalExceptionHandler\n(409 Conflict RFC 7807)"]
    SVC -->|"TypedResults"| EP
    EP --> AX
    AX -->|"onSuccess: invalidateQueries + toast"| C
```

---

## 2. Pipeline de Middlewares en `Program.cs`

El orden de registro del pipeline HTTP en `backend/MultiSport.Api/Program.cs` es estricto:
1. `CorrelationIdMiddleware`: lee o genera `X-Correlation-Id`, lo inyecta en respuesta y en `Serilog.LogContext`.
2. `SecurityHeadersMiddleware`: adjunta cabeceras OWASP antes de enviar encabezados al cliente.
3. `app.UseExceptionHandler()`: envuelve el resto del pipeline con `GlobalExceptionHandler`.
4. `app.UseSerilogRequestLogging()`: audita tiempo y status HTTP de cada solicitud.
5. `app.UseCors("FrontendPolicy")` → `app.UseRateLimiter()`.
6. `app.UseAuthentication()` → `app.UseAuthorization()`.
7. Swagger UI (solo `IsDevelopment()`), `/health` y `MapGroup("/api/v1")` con los 11 módulos Vertical Slice.

---

## 3. Patrones Obligatorios de Backend

- **Tipado de Resultados Minimal API:** Todos los endpoints devuelven uniones `Results<...>` explícitas (`Ok<T>`, `Created<T>`, `NoContent`, `ValidationProblem`, `ProblemHttpResult`, `Conflict<ProblemDetails>`, `NotFound`, `UnauthorizedHttpResult`).
- **Mapeo Dapper:** `DefaultTypeMap.MatchNamesWithUnderscores = true` convierte automáticamente columnas `snake_case` a propiedades `PascalCase`, complementado por `TimeOnlyTypeHandler`, `DateOnlyTypeHandler` y `TimeOnlyJsonConverter` (`HH:mm` / `HH:mm:ss`).
- **Cancelación Cooperativa:** Toda firma asíncrona desde endpoint hasta repositorio recibe y reenvía `CancellationToken`.
- **Manejo Centralizado de Excepciones (`GlobalExceptionHandler`):**

| Excepción / SqlState | HTTP Status | Uso Principal |
| :--- | :--- | :--- |
| `FluentValidation.ValidationException` | `400 Bad Request` | Reglas de negocio/contrato |
| `KeyNotFoundException` | `404 Not Found` | Recurso inexistente o de otro complejo |
| `PostgresException (23P01)` | `409 Conflict` | Violación de restricción GiST de horarios (`exc_bookings_no_overlap`) |
| `PostgresException (23505)` | `409 Conflict` | Violación de unicidad (`uq_*` / índices únicos) |
| `UnauthorizedAccessException` | `401 Unauthorized` | Credenciales o contexto de autorización inválido |
| Cualquier otra excepción | `500 Internal Server Error` | Detalle genérico en producción; `stackTrace` únicamente en `Development` |

- **Normalización Horaria (`ComplexTimeHelper`):** Todas las columnas temporales se guardan en UTC (`TIMESTAMPTZ`), mientras que la lógica de franjas de complejo, precios horarios, cortes de medianoche y estadísticas opera sobre la zona horaria fija `UTC-3` (Argentina).

---

## 4. Patrones Obligatorios de Frontend

- **Sin `useEffect` para fetching:** Toda lectura y escritura HTTP se encapsula en hooks de **TanStack Query** (`useQuery` / `useMutation`) dentro de `src/features/<modulo>/hooks/`.
- **Invalidación Reactiva:** Cada mutación invalida en `onSuccess` las query keys afectadas (por ejemplo, crear o cancelar un turno invalida la grilla operativa diaria, métricas de clientes y estadísticas si corresponde).
- **Zero-Popup Policy (`AGENTS.md` Regla 13):**
  - Formularios ágiles, detalles operativos y confirmaciones destructivas usan `Sheet` lateral (en móvil se transforma en drawer inferior).
  - Configuraciones densas (alta/edición de canchas, creación de torneos, creación/edición de eventos, detalles de clientes) residen en rutas dedicadas a pantalla completa.
- **Carga y Feedback:** Skeletons con dimensiones fijas (`<Skeleton />`) durante carga y notificaciones vía `toast.success()` / `toast.error()` de **Sonner**.
- **Ergonomía y Legibilidad:** Controles táctiles `>= 44x44px`, inputs `text-base sm:text-sm` para evitar auto-zoom en iOS, texto mínimo `text-sm` (`14px`) y ausencia absoluta de emojis.
