# Catálogo Híbrido de Deportes por Complejo (`Sports`)

## 1. Propósito, Actores y Alcance

- **Objetivo funcional:** Permitir que cada complejo administre qué disciplinas deportivas ofrece sin afectar a los demás complejos, combinando un catálogo base global de disciplinas con deportes personalizados propios del complejo.
- **Actores:** Administrador del complejo (`complex_admin`).
- **Aislamiento multi-tenant:** Los deportes base tienen `complex_id IS NULL`; los deportes custom pertenecen exclusivamente a un `complex_id`. La visibilidad y activación de deportes base se controla por complejo en `complex_sports`.

---

## 2. Diagrama de Flujo y Actividad

```mermaid
flowchart TD
    PAGE["SportsManagementPage (/admin/sports)"] -->|"GET /api/v1/sports"| CAT["ComplexSportsCatalogResponse\n(enabled[] + disabledBase[])"]
    CAT -->|"Habilitar / Deshabilitar base"| TOGGLE["POST /api/v1/sports/base/{id}/enable|disable"]
    CAT -->|"Crear / Editar custom"| FORM["CustomSportFormSheet -> POST/PUT /api/v1/sports/custom"]
    CAT -->|"Eliminar custom"| DEL["DeleteCustomSportSheet -> DELETE /api/v1/sports/custom/{id}"]
    TOGGLE & DEL --> CHK{"Tiene canchas, torneos,\nturnos futuros o reglas activas?"}
    CHK -->|"Si"| ERR["409 Conflict (bloqueado por uso activo)"]
    CHK -->|"No"| DB[("PostgreSQL\nsports + complex_sports")]
```

---

## 3. Flujo Frontend ↔ Backend

### Frontend (`frontend/src/features/sports/`)
- **Ruta:** `/admin/sports` → `SportsManagementPage.tsx`.
- **Componentes laterales (Zero-Popup):** `CustomSportFormSheet.tsx` (alta/edición) y `DeleteCustomSportSheet.tsx` (confirmación de baja en `Sheet` lateral).
- **Hooks y API:** `sportsApi.ts` y `useSportsCatalog.ts`; al mutar invalida tanto el catálogo de deportes como `/api/v1/courts/sports` para reflejar los cambios en canchas y torneos.

### Endpoints API (`/api/v1/sports`)

| Método | Ruta | Auth | Propósito |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/v1/sports` | JWT | Devuelve deportes habilitados del complejo (con contadores de uso activo) y deportes base disponibles para reactivar |
| `POST` | `/api/v1/sports/custom` | JWT | Crea un deporte propio del complejo y lo habilita en `complex_sports` |
| `PUT` | `/api/v1/sports/custom/{id:guid}` | JWT | Modifica nombre, jugadores máximos o ícono de un deporte propio |
| `DELETE` | `/api/v1/sports/custom/{id:guid}` | JWT | Da de baja lógica un deporte propio si no tiene uso activo |
| `POST` | `/api/v1/sports/base/{id:guid}/enable` | JWT | Habilita un deporte base en `complex_sports` |
| `POST` | `/api/v1/sports/base/{id:guid}/disable` | JWT | Oculta un deporte base en `complex_sports` si no tiene uso activo |

---

## 4. Persistencia, Tablas y Restricciones (PostgreSQL)

- **Tablas principales:** `sports`, `complex_sports`.
- **Deportes base consolidados (`202612141101`, `202612141102`):** Fútbol 5, Fútbol 6, Fútbol 7, Fútbol 9, Fútbol 11, Pádel, Tenis, Básquet, Vóley, Handball, Futsal, Natación y Hockey (`13` disciplinas base habilitadas por defecto al registrar un complejo).
- **Unicidad insensible a tildes:** Función `public.immutable_unaccent` + índices únicos parciales sobre `LOWER(BTRIM(public.immutable_unaccent(name)))` tanto para deportes globales (`complex_id IS NULL`) como por complejo, evitando duplicados como `Fútbol 5` y `Futbol 5`.
- **Migraciones (`MultiSport.Database.Migrations/Features/Sports/` y `Courts/`):**
  - `202610011607_CreateSportsTable.cs`
  - `202610082050_SeedSportsTable.cs`
  - `202612121301_AlterSportsTableAddComplexOwnership.cs`
  - `202612121302_CreateComplexSportsTable.cs`
  - `202612141101_NormalizeSportsAccentUniquenessAndDeduplicate.cs`
  - `202612141102_SeedAdditionalBaseSportsAndBackfill.cs`

---

## 5. Reglas de Negocio e Invariantes Críticos

- **Integridad por uso activo:** Antes de deshabilitar un deporte base o eliminar un deporte custom se verifican 4 fuentes: canchas configuradas (`ActiveCourtsCount`), torneos activos (`ActiveTournamentsCount`), reservas futuras (`FutureBookingsCount`) y reglas semanales activas (`ActiveRecurringRulesCount`). Si alguna es `> 0`, se rechaza con `409 Conflict`.
- **Inmutabilidad de base:** Ningún complejo puede editar o eliminar un registro global (`complex_id IS NULL`), solo habilitarlo o deshabilitarlo para sí mismo.

---

## 6. Manejo de Errores y Cobertura de Pruebas

- `404 Not Found`: deporte inexistente o propio de otro complejo.
- `409 Conflict`: nombre duplicado (insensible a tildes/mayúsculas) o intento de baja/deshabilitación con uso activo.
- **Pruebas:** [ComplexSportsIntegrationTests.cs](../../backend/MultiSport.Tests/Sports/ComplexSportsIntegrationTests.cs).
