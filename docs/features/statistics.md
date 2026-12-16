# Estadísticas, Mapa de Demanda y Conciliación Financiera (`Statistics`)

## 1. Propósito, Actores y Alcance

- **Objetivo funcional:** Brindar visibilidad ejecutiva y operativa del complejo mediante un **modelo financiero canónico** que consolida ingresos cobrados, montos contratados, descuentos/cupones, ocupación por cancha/deporte, mapa de calor horario y ranking de clientes y torneos/eventos.
- **Actores:** Administrador del complejo (`complex_admin`).
- **Aislamiento multi-tenant:** Todas las agregaciones SQL en `StatisticsRepository` filtran por `complex_id` y soportan segmentación por rango de fechas, cancha (`courtId`), disciplina (`sportId`) y tipo de actividad (`activityType`).

---

## 2. Diagrama de Flujo y Actividad

```mermaid
flowchart TD
    PAGE["StatisticsPage (/admin/statistics)\nStatisticsFilterBar + 4 Tabs"] -->|"GET /overview, /courts-sports,\n/tournaments-events, /customers-coupons"| VAL["StatisticsQueryValidator"]
    VAL --> SVC["StatisticsService (Normalización + Conciliación)"]
    SVC --> REPO["StatisticsRepository (Dapper CTEs sobre UTC-3)"]
    REPO --> SRC["Fuentes Canónicas:\n- bookings + payments\n- events + event_payments\n- tournaments + tournament_payments\n- coupon_redemptions"]
    SRC --> OUT["OverviewTab / CourtsSportsTab (DemandHeatmap)\nTournamentsEventsTab / CustomersCouponsTab"]
```

---

## 3. Flujo Frontend ↔ Backend

### Frontend (`frontend/src/features/statistics/`)
- **Ruta:** `/admin/statistics` (y redirección `/admin/finances → /admin/statistics` en `App.tsx`).
- **Componentes principales:**
  - `StatisticsPage.tsx` y `StatisticsFilterBar.tsx` (presets rápidos Hoy/Semana/Mes/Trimestre/Año o rango personalizado en hora local Argentina).
  - `OverviewTab.tsx`: KPIs canónicos, evolución temporal, distribución por actividad y medios de pago (`recharts`).
  - `CourtsSportsTab.tsx`: rendimiento y conciliación por cancha/deporte + `DemandHeatmap.tsx` (grilla día x hora con cabeceras `HH:mm`).
  - `TournamentsEventsTab.tsx`: ingresos de torneos (inscripciones y partidos) y eventos especiales.
  - `CustomersCouponsTab.tsx`: top clientes, tasa de recurrencia y efectividad de cupones/descuentos.
  - `StatisticsVisualPrimitives.tsx` y `statisticsFormatters.ts`.
- **Hooks y API:** `statisticsApi.ts`, `useStatistics.ts`.

### Endpoints API (`/api/v1/statistics`)

| Método | Ruta | Auth | Propósito |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/v1/statistics/overview` | JWT | Resumen financiero canónico por actividad, serie temporal y medios de pago |
| `GET` | `/api/v1/statistics/courts-sports` | JWT | Rendimiento por cancha, conciliación financiera, métricas por deporte y `DemandHeatmap` |
| `GET` | `/api/v1/statistics/tournaments-events` | JWT | Desempeño financiero y operativo de torneos y eventos especiales |
| `GET` | `/api/v1/statistics/customers-coupons` | JWT | Ranking de clientes, recurrencia e impacto de cupones y descuentos |

---

## 4. Persistencia, Tablas y Restricciones (PostgreSQL)

- **Fuentes leídas:** `bookings`, `payments`, `events`, `event_payments`, `tournaments`, `tournament_payments`, `courts`, `sports`, `customers`, `coupons`, `coupon_redemptions`.
- **Índices analíticos agregados (`202612142101`–`202612142105`):**
  - `payments(created_at)`
  - `event_payments(created_at)`
  - `tournament_payments(created_at)`
  - `coupon_redemptions(complex_id, redeemed_at)`
  - `customers(complex_id, created_at)`

---

## 5. Reglas de Negocio e Invariantes Críticos

- **Conciliación canónica (ADR-0003):** Los ingresos reales cobrados consideran asientos netos (incluyendo filas negativas `refund` de devoluciones) para evitar doble contabilización o discrepancias entre módulos.
- **Corte horario local:** Las agrupaciones por día de semana y hora (`DemandHeatmap`) convierten marcas UTC a hora local de Argentina (`UTC-3`).

---

## 6. Manejo de Errores y Cobertura de Pruebas

- `400 Bad Request`: rango de fechas invertido (`fromDate > toDate`) o filtros inválidos en `StatisticsQueryValidator`.
- `401 Unauthorized`: token ausente o sin `complex_id`.
- **Pruebas:** [StatisticsIntegrationTests.cs](../../backend/MultiSport.Tests/Statistics/StatisticsIntegrationTests.cs).
