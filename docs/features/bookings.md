# Agenda Operativa, Turnos, Tandas Semanales y Caja (`Bookings`)

## 1. Propósito, Actores y Alcance

- **Objetivo funcional:** Orquestar la operación diaria de reservas de canchas en intervalos de 30 minutos: creación de turnos eventuales y tandas semanales finitas, bloqueos operativos, cotización dinámica, descuentos rápidos (`5%`–`20%`) + cupones, prevención atómica de solapamientos, cobros, señas/reembolsos, reprogramación y cancelación.
- **Actores:** Administrador u operador del complejo (`complex_admin`).
- **Aislamiento multi-tenant:** Todas las consultas de grilla, turnos, reglas semanales y pagos filtran estrictamente por `complex_id`.

---

## 2. Diagrama de Flujo y Actividad

```mermaid
flowchart TD
    GRID["DailyOperationalCalendar / CourtWeeklyTimeline (/admin/bookings)"] -->|"GET /api/v1/bookings/grid?date="| LOAD["Proyecta bookings reales\n+ reglas recurrentes activas"]
    GRID -->|"Nueva Reserva / Bloqueo"| SHEET["NewBookingSheet"]
    SHEET -->|"POST /api/v1/bookings/quote"| QUOTE["Cotiza tarifa base según cancha/deporte/día/hora"]
    SHEET -->|"Descuento rápido (múltiplo $100)\n+ Cupón opcional + Seña"| CREATE["POST /api/v1/bookings"]
    CREATE --> TYPE{"Es tanda semanal?"}
    TYPE -->|"No (individual)"| INS1["INSERT booking + customer lookup/upsert\n+ payment opcional + redención cupón"]
    TYPE -->|"Si (N semanas)"| INS2["INSERT recurring_booking_rules\n+ N bookings materializados (o skipConflicts)"]
    INS1 & INS2 --> GIST{"PostgreSQL GiST\nexc_bookings_no_overlap"}
    GIST -->|"Solapamiento (23P01)"| ERR409["409 Conflict con detalle de fechas en conflicto"]
    GIST -->|"OK"| DONE["201 Created -> Invalida grilla"]
```

---

## 3. Flujo Frontend ↔ Backend

### Frontend (`frontend/src/features/bookings/`)
- **Ruta:** `/admin/bookings` → `BookingsManagementPage.tsx`.
- **Componentes principales:**
  - `DailyOperationalCalendar.tsx` y `CourtWeeklyTimeline/` (`CourtWeeklyTimeline.tsx`, `TimelineBookingCard.tsx`, `TimelineDayRow.tsx`, `TimelineHeaderAxis.tsx`, `FloatingTrashZone.tsx`) con soporte de vista por cancha o multi-cancha y drag-and-drop (`useBookingDragAndDrop.ts`).
  - `NewBookingSheet.tsx`: autocompletado de clientes, cotizador en vivo, validación de caracteres en nombre/teléfono/email, botones de descuento rápido (`5%`, `10%`, `15%`, `20%` redondeado a múltiplos de `$100` con recálculo proporcional de seña), selector de cupón elegible y configuración de tanda semanal (`RecurringWeeks`).
  - `BookingDetailSheet.tsx`: historial contable de pagos/reembolsos, cobro de saldo pendiente, aplicación posterior de cupón, reprogramación, extensión de tanda semanal al alcanzar el último turno (`extend`), cancelación individual o de turnos futuros de una tanda (`cancel-future`).
- **Hooks y API:** `bookingsApi.ts`, `useBookings.ts`, `useCourtWeeklyGrid.ts`.

### Endpoints API (`/api/v1/bookings`)

| Método | Ruta | Auth | Propósito |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/v1/bookings/grid` | JWT | Grilla operativa diaria (reservas reales + proyección recurrente sin solapar) |
| `GET` | `/api/v1/bookings/{id:guid}` | JWT | Detalle de reserva, historial de `payments`, info de serie semanal y cupón aplicado |
| `POST` | `/api/v1/bookings` | JWT | Crea turno individual o tanda semanal finita con pago inicial/seña y cupón opcional |
| `POST` | `/api/v1/bookings/block` | JWT | Crea bloqueo operativo de mantenimiento/clima sobre una cancha |
| `PUT` | `/api/v1/bookings/{id:guid}/block` | JWT | Modifica horario o notas de un bloqueo existente |
| `POST` | `/api/v1/bookings/{id:guid}/payments` | JWT | Registra cobro adicional o total sobre una reserva |
| `POST` | `/api/v1/bookings/{id:guid}/cancel` | JWT | Cancela turno (con retención o asiento negativo `refund`) y restaura uso de cupón si aplica |
| `POST` | `/api/v1/bookings/{id:guid}/reschedule` | JWT | Reprograma fecha/hora o cancha validando GiST |
| `POST` | `/api/v1/bookings/{id:guid}/coupon` | JWT | Aplica cupón de descuento sobre un turno individual vigente |
| `POST` | `/api/v1/bookings/recurring/{groupId:guid}/extend` | JWT | Genera `X` ocurrencias semanales adicionales al final de una tanda |
| `POST` | `/api/v1/bookings/recurring/{groupId:guid}/cancel-future` | JWT | Cancela únicamente ocurrencias futuras de la tanda desde una fecha |
| `POST` | `/api/v1/bookings/quote` | JWT | Cotiza tarifa vigente para cancha, deporte, día y hora |
| `GET` | `/api/v1/bookings/customers` | JWT | Autocompletado rápido de clientes frecuentes |

---

## 4. Persistencia, Tablas y Restricciones (PostgreSQL)

- **Tablas principales:** `bookings`, `recurring_booking_rules`, `payments`, vinculadas opcionalmente con `customers`, `events` (`event_id`), `tournament_matches` (`tournament_match_id`) y `coupon_redemptions`.
- **Restricciones críticas:**
  - `exc_bookings_no_overlap` (`EXCLUDE USING GIST` sobre `court_id` y `tstzrange(start_time_utc, end_time_utc)`).
  - `ck_bookings_status` (`pending`, `confirmed`, `completed`, `cancelled`, `expired`, `blocked`).
  - `ck_payments_valid_amount`: montos positivos para cobros/señas y negativos exclusivamente para filas `refund`.
- **Migraciones (`MultiSport.Database.Migrations/Features/Bookings/`):**
  - `202610011612_CreateBookingsTable.cs`
  - `202610011613_CreatePaymentsTable.cs`
  - `202610171001_AlterBookingsTableAddComplexAndCustomerAndStatusCheck.cs`
  - `202610171002_CreateRecurringBookingRulesTable.cs`
  - `202610171003_AlterPaymentsAllowRefunds.cs`
  - `202610311800_AlterRecurringBookingRulesAllowOvernightTimerange.cs`
  - `202612141005_AlterBookingsTableAddCouponPricingColumns.cs`
  - `202612121401_AlterRecurringBookingRulesForFiniteSeries.cs`
  - `202612121402_AddRecurringGroupIndexOnBookings.cs`
  - `202612142101_AddCreatedAtIndexOnPayments.cs`

---

## 5. Reglas de Negocio e Invariantes Críticos

- **Tandas semanales finitas (`finite_materialized`):** Se materializan `N` turnos individuales agrupados por `recurring_group_id`, permitiendo editar, reprogramar, aplicar cupones o cancelar un turno puntual sin romper el resto de la tanda, detectar el último turno y extenderlo con nuevas semanas.
- **Inmutabilidad financiera:** Nunca se borran filas en `payments`; las devoluciones insertan un registro `refund` negativo con trazabilidad (`created_by`).
- **Prevención de solapamientos transversal:** Turnos regulares, bloqueos, eventos (`event_id`) y partidos de torneo (`tournament_match_id`) compiten en la misma tabla `bookings` bajo `exc_bookings_no_overlap`.

---

## 6. Manejo de Errores y Cobertura de Pruebas

- `400 Bad Request`: seña superior al total neto, cupón inválido/no elegible o rango horario inválido.
- `404 Not Found`: reserva o regla recurrente inexistente en el complejo.
- `409 Conflict`: solapamiento horario GiST (`23P01`) o conflictos en fechas de tanda semanal (devolviendo el listado de fechas en `ProblemDetails.Extensions["conflicts"]`).
- **Pruebas:** [RecurringSeriesIntegrationTests.cs](../../backend/MultiSport.Tests/Bookings/RecurringSeriesIntegrationTests.cs), [CouponIntegrationTests.cs](../../backend/MultiSport.Tests/Coupons/CouponIntegrationTests.cs).
