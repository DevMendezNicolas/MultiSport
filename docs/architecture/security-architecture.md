# Arquitectura de Seguridad y Multi-Tenancy

Descripción técnica de los controles criptográficos, gestión de sesiones, defensa HTTP y aislamiento de datos implementados en el código de **MultiSport** (complementa las reglas normativas de [SECURITY_POLICIES.md](../SECURITY_POLICIES.md)).

---

## 1. Modelo de Autenticación y Rotación de Tokens

La plataforma implementa una arquitectura híbrida **Access Token en memoria SPA + Refresh Token en cookie segura** para mitigar ataques XSS y CSRF simultáneamente:

- **Access Token (JWT HS256):**
  - Generado por `AuthService.GenerateJwtToken` con duración configurable (`Jwt:AccessTokenExpirationMinutes`, `15` min por defecto en `appsettings.json`).
  - Claims mínimos: `sub` (ID de usuario), `email`, `role` (`complex_admin`), `complex_id` y `jti`.
  - Validación estricta en `JwtBearer`: firma simétrica >= 256 bits, emisor, audiencia, expiración y **`ClockSkew = TimeSpan.Zero`**.
  - En el navegador vive **únicamente en memoria** dentro de `frontend/src/lib/axios.ts` (`inMemoryToken`), jamás en `localStorage` ni `sessionStorage`.
- **Refresh Token (Opaco + Hash SHA-256):**
  - Token aleatorio de 32 bytes (`RandomNumberGenerator.GetBytes`), almacenado en `refresh_tokens.token_hash` mediante SHA-256 hex.
  - Enviado al cliente en cookie `refreshToken` con banderas **`HttpOnly = true`**, **`Secure = true`** y **`SameSite = SameSiteMode.Strict`**.
  - Doble vencimiento: **Idle timeout** deslizante (`30` min por defecto) acotado por un **límite absoluto de sesión** (`24` horas desde el login inicial).

```mermaid
sequenceDiagram
    participant UI as "SPA React (Axios + AuthContext)"
    participant API as "AuthEndpoints / AuthService"
    participant DB as "PostgreSQL (users, refresh_tokens)"

    UI->>API: "POST /api/v1/auth/login (credenciales)"
    API->>DB: "Verifica BCrypt cost 12 y lockout"
    API->>DB: "Inserta refresh_token (SHA-256 hash)"
    API-->>UI: "200 OK { accessToken } + Set-Cookie refreshToken (HttpOnly, Secure, SameSite=Strict)"

    Note over UI,API: "Al vencer el Access Token (401) o quedar <= 2 min"
    UI->>API: "POST /api/v1/auth/refresh (cookie automatica)"
    API->>DB: "Verifica token no revocado, no expirado y < 24h absolutas"
    alt "Token ya revocado (posible robo/reuso)"
        API->>DB: "Revoca TODOS los refresh_tokens del usuario"
        API-->>UI: "401 Unauthorized + borra cookie"
    else "Token valido"
        API->>DB: "Marca token actual como reemplazado y crea nuevo token"
        API-->>UI: "200 OK { nuevo accessToken } + nueva cookie"
    end
```

---

## 2. Sincronización Multi-Pestaña e Inactividad

Implementado entre `frontend/src/features/auth/hooks/useIdleTimeout.ts`, `services/authSync.ts` y `lib/axios.ts`:
- **Monitoreo de inactividad (`30 minutos`):** Captura eventos de usuario (`mousedown`, `keydown`, `scroll`, `touchstart`, `click`) y sincroniza la marca de última actividad entre pestañas mediante `BroadcastChannel ('multisport_auth_sync')` y fallback por `localStorage`.
- **Refresco proactivo silencioso:** Cada 15 segundos verifica si el JWT expira en `<= 120` segundos y ejecuta `refreshSession()` en segundo plano si el usuario sigue activo.
- **Cola única de refresh en Axios (`failedQueue`):** Si varias peticiones concurrentes reciben `401`, solo la primera llama a `/api/v1/auth/refresh`; las demás esperan en cola y se reintentan con el nuevo token.
- **Cierre seguro (`isTerminatingSession`):** Al cerrar sesión o cambiar contraseña se activa `startSessionTermination()`, evitando que peticiones en vuelo disparen refreshes fantasma tras revocar la sesión.

---

## 3. Protección de Credenciales y Fuerza Bruta

| Control | Implementación Real | Ubicación |
| :--- | :--- | :--- |
| **Hashing de contraseñas** | `BCrypt.Net.BCrypt.EnhancedHashPassword(..., workFactor: 12)` | `AuthService.cs` |
| **Bloqueo por fuerza bruta** | 5 intentos fallidos consecutivos bloquean la cuenta 15 minutos (`lockout_end_utc`, respuesta `429`) | `AuthService.LoginAsync` |
| **Rate Limiting HTTP** | Política `"auth-rate-limit"` (`SlidingWindowRateLimiter`: 5 req / 1 min por IP / `X-Forwarded-For`) aplicada a `register-complex`, `login`, `forgot-password`, `reset-password`, `change-password` y `resend-verification` | `Program.cs`, `AuthEndpoints.cs` |
| **Revocación al cambiar clave** | Actualización de `password_hash` y revocación de todos los `refresh_tokens` activos dentro de una transacción + borrado de cookie | `AuthRepository.UpdatePasswordHashAndRevokeTokensAsync` |
| **Auditoría de aceptación legal** | Registro de `terms_accepted_at_utc`, `privacy_accepted_at_utc` y `terms_version` al dar de alta el complejo | `202612141930_AlterUsersTableAddLegalAcceptanceColumns.cs` |

---

## 4. Endurecimiento HTTP y Aislamiento Multi-Tenant

1. **Cabeceras de Seguridad (`SecurityHeadersMiddleware`):** Inyecta en toda respuesta `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: strict-origin-when-cross-origin` y `Content-Security-Policy: default-src 'self'; frame-ancestors 'none';`.
2. **CORS Restrictivo (`FrontendPolicy`):** Solo permite orígenes declarados en `Cors:AllowedOrigins` con `.AllowCredentials()` habilitado para cookies HttpOnly.
3. **Aislamiento Multi-Tenant (`complex_id`):** Todos los endpoints autenticados extraen `complex_id` directamente de los claims del JWT verificado (nunca de un parámetro editable de URL o body sin validar pertenencia). Todas las consultas SQL en repositorios filtran explícitamente por `WHERE complex_id = @ComplexId` y `deleted_at IS NULL`.
4. **Sanitización de errores y logs:** `GlobalExceptionHandler` captura excepciones no controladas devolviendo RFC 7807 sin detalles internos en producción (`stackTrace` solo en `Development`), propagando `X-Correlation-Id` en `Serilog.LogContext`. Nunca se interpolan contraseñas, hashes ni parámetros SQL.
