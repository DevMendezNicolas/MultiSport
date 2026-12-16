# Complejos y Panel Principal (`Complexes` y `Admin`)

## 1. Propósito, Actores y Alcance

- **Objetivo funcional:** Administrar los datos institucionales, bancarios (CBU/Alias para señas) y franjas horarias generales de atención de cada complejo deportivo, además de proveer el panel principal operativo (`DashboardOverview`) con el estado en vivo de sus canchas y accesos a módulos.
- **Actores:** Administrador del complejo (`complex_admin`).
- **Aislamiento multi-tenant:** Todas las consultas y actualizaciones utilizan exclusivamente el claim `complex_id` del token JWT.

---

## 2. Diagrama de Flujo y Actividad

```mermaid
flowchart LR
    DASH["DashboardOverview (/admin)\nGrid vivo de canchas + tarjetas de módulos"] -->|"Clic en Configurar predio"| SET["ComplexSettingsPage (/admin/settings?tab=...)"]
    SET -->|"GET /api/v1/complexes/profile"| SVC["ComplexService -> ComplexRepository"]
    SVC --> DB[("PostgreSQL\ncomplexes + complex_schedules")]
    SET -->|"tab=general: PUT /api/v1/complexes/profile"| SVC
    SET -->|"tab=banking: PUT /api/v1/complexes/profile"| SVC
    SET -->|"tab=hours: PUT /api/v1/complexes/schedules"| SVC
    SET -->|"tab=security"| AUTH["ChangePasswordTab (Feature Auth)"]
```

---

## 3. Flujo Frontend ↔ Backend

### Frontend (`frontend/src/features/complex/` y `frontend/src/features/admin/`)
- **Rutas:**
  - `/admin` → `DashboardOverview.tsx`: combina tarjetas operativas en vivo (`CourtOperationalCards`) y accesos directos a Canchas, Eventos, Torneos, Cupones, Estadísticas y Configuración.
  - `/admin/settings` → `ComplexSettingsPage.tsx`: pestañas sincronizadas por query string `?tab=general|banking|hours|security` (`GeneralInfoTab`, `BankingInfoTab`, `OperatingHoursTab`, `ChangePasswordTab`).
- **Hooks y API:** `complexApi.ts` y `useComplex.ts` (`useComplexProfile`, `useUpdateComplexProfile`, `useUpdateComplexSchedules`) invalidan el perfil del complejo tras guardar y disparan `toast.success`.

### Endpoints API (`/api/v1/complexes`)

| Método | Ruta | Auth | Propósito |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/v1/complexes/profile` | JWT | Devuelve datos del complejo (`complexes`) junto con sus franjas horarias (`complex_schedules`) |
| `PUT` | `/api/v1/complexes/profile` | JWT | Actualiza nombre, CUIT, CBU/Alias, dirección, teléfono, ciudad y URL de logo |
| `PUT` | `/api/v1/complexes/schedules` | JWT | Reemplaza transaccionalmente las franjas de apertura/cierre por día de semana |

---

## 4. Persistencia, Tablas y Restricciones (PostgreSQL)

- **Tablas principales:** `complexes`, `complex_schedules`.
- **Migraciones (`MultiSport.Database.Migrations/Features/Complexes/`):**
  - `202610011601_EnableExtensions.cs`
  - `202610011602_CreateComplexesTable.cs`
  - `202610011606_CreateComplexSchedulesTable.cs`
  - `202610161000_AlterComplexesTableMakeDetailsNullable.cs`

---

## 5. Reglas de Negocio e Invariantes Críticos

- **Horarios de referencia:** Las franjas de `complex_schedules` definen la jornada operativa semanal usada como guía en la configuración de canchas y grillas diarias.
- **Datos bancarios y tributarios:** `cbu_alias` y `tax_id` son opcionales al registrarse para permitir onboarding ágil y configurables luego desde **Cobros y Señas** / **Datos Generales**.
- **Pestaña de seguridad desacoplada:** En `ComplexSettingsPage`, `?tab=security` renderiza `ChangePasswordTab` de forma independiente al estado de carga del perfil.

---

## 6. Manejo de Errores y Cobertura de Pruebas

- `400 Bad Request`: errores de validación de formato (CUIT, horarios inválidos o longitudes máximas).
- `401 Unauthorized`: token ausente o `complex_id` inválido.
- `404 Not Found`: complejo inexistente o con `deleted_at IS NOT NULL`.
- `409 Conflict`: conflicto de unicidad en `tax_id` si aplica.
