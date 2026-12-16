# Autenticación, Sesiones y Seguridad de Cuenta (`Auth`)

## 1. Propósito, Actores y Alcance

- **Objetivo funcional:** Gestionar el ciclo de vida completo de acceso al sistema para administradores de complejos: alta de cuenta, verificación por correo electrónico, inicio de sesión, renovación silenciosa de sesiones, cambio de contraseña, recuperación de clave y aceptación legal auditada.
- **Actores:** Administrador de complejo (`complex_admin`).
- **Aislamiento multi-tenant:** Cada usuario (`users`) está vinculado a un único complejo (`complex_id` único vía `uq_users_complex_id`) cuya identidad se emite en el claim `complex_id` del JWT.

---

## 2. Diagrama de Flujo y Actividad

```mermaid
flowchart TD
    REG["RegisterPage (/register)\nAcepta Términos + Política"] -->|"POST /api/v1/auth/register-complex"| VAL["FluentValidation\nAcceptedTerms == true"]
    VAL --> TRX["Transacción AuthRepository:\n1. INSERT complexes\n2. INSERT users (BCrypt 12 + audit legal)\n3. Seed complex_sports (base activos)"]
    TRX --> EMAIL["Token verificación SHA-256 (15 min)\nSendVerificationEmailAsync"]
    EMAIL -->|"POST /api/v1/auth/verify-email"| ACT["is_email_verified = true"]
    ACT --> LOGIN["LoginPage -> POST /api/v1/auth/login"]
    LOGIN --> TOK["JWT HS256 (en memoria)\n+ Cookie HttpOnly refreshToken"]
    TOK --> CHG["Configuración > Seguridad\nPOST /api/v1/auth/change-password"]
    CHG --> REV["Transacción atómica:\nUPDATE password_hash\n+ Revoca TODOS refresh_tokens\n+ Delete Cookie + broadcastLogout"]
    REV --> LOGIN
```

---

## 3. Flujo Frontend ↔ Backend

### Frontend (`frontend/src/features/auth/`)
- **Rutas públicas:** `/login` ([LoginPage.tsx](../../frontend/src/features/auth/components/LoginPage.tsx)), `/register` ([RegisterPage.tsx](../../frontend/src/features/auth/components/RegisterPage.tsx)), `/verify-email` (`VerifyEmailPage.tsx`).
- **Rutas protegidas:** `/admin/onboarding` (`OnboardingWizardPage.tsx`) y pestaña **Seguridad** dentro de `/admin/settings?tab=security` ([ChangePasswordTab.tsx](../../frontend/src/features/auth/components/ChangePasswordTab.tsx)).
- **Contexto y sincronización:**
  - [AuthContext.tsx](../../frontend/src/features/auth/context/AuthContext.tsx) mantiene el `user` y `accessToken` en memoria, ejecuta `refreshToken()` al montar, `useIdleTimeout` cada 15s (cierre tras 30 min sin actividad o refresco proactivo si restan `<= 2` min) y `authSync.ts` (`BroadcastChannel` + `localStorage`) para propagar `TOKEN_REFRESHED` y `LOGOUT` entre pestañas.
  - [axios.ts](../../frontend/src/lib/axios.ts) encola solicitudes concurrentes que reciben `401` mientras refresca una sola vez y evita bucles mediante `isTerminatingSession`.

### Endpoints API (`/api/v1/auth`)

| Método | Ruta | Auth / Rate Limit | Propósito |
| :--- | :--- | :--- | :--- |
| `POST` | `/api/v1/auth/register-complex` | Público + `auth-rate-limit` | Crea complejo, usuario admin (verificación pendiente), seed de deportes base y consentimiento legal |
| `POST` | `/api/v1/auth/verify-email` | Público | Marca correo verificado validando hash SHA-256 de token de 15 min |
| `POST` | `/api/v1/auth/resend-verification` | Público + `auth-rate-limit` | Invalida tokens previos y reenvía enlace de activación |
| `POST` | `/api/v1/auth/login` | Público + `auth-rate-limit` | Valida BCrypt, lockout, verificación email y emite JWT + cookie `refreshToken` |
| `POST` | `/api/v1/auth/refresh` | Cookie `refreshToken` | Rota refresh token, detecta reuso revocado y emite nuevo JWT |
| `POST` | `/api/v1/auth/logout` | Cookie `refreshToken` | Revoca refresh token actual y elimina cookie |
| `POST` | `/api/v1/auth/forgot-password` | Público + `auth-rate-limit` | Genera `password_reset_tokens` (sin enumeración de cuentas) |
| `POST` | `/api/v1/auth/reset-password` | Público + `auth-rate-limit` | Actualiza contraseña por token de un uso y revoca todos los `refresh_tokens` |
| `POST` | `/api/v1/auth/change-password` | JWT + `auth-rate-limit` | Cambia contraseña actual, revoca atómicamente todos los `refresh_tokens` y borra cookie |
| `PUT` | `/api/v1/auth/complex-profile` | JWT | Completa datos del complejo durante onboarding |

---

## 4. Persistencia, Tablas y Restricciones (PostgreSQL)

- **Tablas principales:** `users`, `complexes`, `refresh_tokens`, `password_reset_tokens`, `email_verification_tokens`, `complex_sports` (seed inicial).
- **Columnas legales recientes en `users` (`202612141930`):** `terms_accepted_at_utc`, `privacy_accepted_at_utc`, `terms_version` (`"2026.12"`).
- **Migraciones (`MultiSport.Database.Migrations/Features/Auth/`):**
  - `202610011603_CreateUsersTable.cs`
  - `202610011604_CreateRefreshTokensTable.cs`
  - `202610011605_CreatePasswordResetTokensTable.cs`
  - `202610161001_AlterUsersTableAddEmailVerificationColumns.cs`
  - `202610161002_CreateEmailVerificationTokensTable.cs`
  - `202610220940_AlterRefreshTokensTableAddAbsoluteExpiresAtColumn.cs`
  - `202612141930_AlterUsersTableAddLegalAcceptanceColumns.cs`

---

## 5. Reglas de Negocio e Invariantes Críticos

- **Política de contraseñas:** Entre 8 y 128 caracteres, al menos 1 mayúscula, 1 minúscula y 1 dígito. En cambio de contraseña se prohíbe reutilizar la clave actual (`NewPassword != CurrentPassword`).
- **Seguridad criptográfica:** BCrypt `workFactor: 12` (`EnhancedHashPassword`), tokens de refresco/verificación/reseteo persistidos únicamente como hash SHA-256.
- **Lockout y tolerancia de reloj:** 5 logins fallidos bloquean 15 minutos; JWT sin margen de expiración (`ClockSkew = TimeSpan.Zero`).
- **Términos obligatorios:** El registro rechaza `AcceptedTerms == false` tanto en UI como en backend (`RegisterComplexRequestValidator`).

---

## 6. Manejo de Errores y Cobertura de Pruebas

- `400 Bad Request`: errores de validación (`ValidationProblem`), contraseña actual incorrecta o reutilizada, token expirado.
- `401 Unauthorized`: credenciales inválidas o refresh token inválido/revocado/vencido.
- `403 Forbidden`: cuenta inactiva o correo no verificado.
- `409 Conflict`: correo duplicado en registro.
- `429 Too Many Requests`: bloqueo temporal por fuerza bruta o política `auth-rate-limit`.
- **Pruebas:** [ChangePasswordIntegrationTests.cs](../../backend/MultiSport.Tests/Auth/ChangePasswordIntegrationTests.cs), [RegisterLegalAcceptanceTests.cs](../../backend/MultiSport.Tests/Auth/RegisterLegalAcceptanceTests.cs).
