# [Nombre del Módulo]

> Plantilla estándar para documentar módulos funcionales dentro de `docs/features/`.

## 1. Propósito, Actores y Alcance

- **Objetivo funcional:** Descripción breve de qué problema operativo resuelve.
- **Actores:** Quién interactúa con el módulo (`complex_admin`, operador de complejo, usuario público).
- **Aislamiento multi-tenant:** Cómo se filtra por `complex_id` (desde claim JWT o recurso público).

---

## 2. Diagrama de Flujo y Actividad

```mermaid
flowchart TD
    A["Acción en Frontend"] --> B["Hook TanStack Query / Axios"]
    B --> C["Endpoint Minimal API (/api/v1/...)"]
    C --> D["FluentValidation + Service"]
    D --> E["Repository (Dapper) -> PostgreSQL"]
```

---

## 3. Flujo Frontend ↔ Backend

### Rutas y Componentes Frontend (`frontend/src/features/<modulo>/`)
- **Rutas:** `/admin/...` o rutas públicas.
- **Hooks y API:** `use*.ts`, `*Api.ts` y query keys invalidadas.
- **Componentes clave:** Páginas dedicadas vs `Sheet` laterales.

### Endpoints API (`/api/v1/<recurso>`)

| Método | Ruta | Auth | Propósito |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/v1/...` | JWT | ... |

---

## 4. Persistencia, Tablas y Restricciones (PostgreSQL)

- **Tablas principales:** lista de tablas y relación con `complex_id`.
- **Restricciones e índices clave:** `pk_*`, `fk_*`, `uq_*`, `ck_*`, `exc_*`, `idx_*`.
- **Migraciones asociadas:** en `backend/MultiSport.Database.Migrations/Features/<Modulo>/`.

---

## 5. Reglas de Negocio e Invariantes Críticos

- Lista de invariantes, validaciones de estado, cálculos monetarios o reglas de concurrencia.

---

## 6. Manejo de Errores y Cobertura de Pruebas

- Códigos HTTP esperados (`400`, `401`, `404`, `409`, `429`).
- Archivos de prueba en `backend/MultiSport.Tests/<Modulo>/`.
